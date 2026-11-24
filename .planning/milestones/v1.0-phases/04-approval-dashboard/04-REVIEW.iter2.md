---
phase: 04-approval-dashboard
reviewed: 2026-11-24T00:00:00Z
depth: standard
files_reviewed: 15
files_reviewed_list:
  - backend/src/Stockr.Domain/Trading/TradeRecommendation.cs
  - backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs
  - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs
  - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationRepository.cs
  - backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs
  - backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs
  - backend/src/Stockr.Api/Controllers/RecommendationsController.cs
  - backend/tests/Stockr.Tests/Infrastructure/RecommendationRepositoryPhase4Tests.cs
  - backend/tests/Stockr.Tests/Api/RecommendationsControllerPhase4Tests.cs
  - frontend/src/app/core/recommendations/recommendations.service.ts
  - frontend/src/app/pages/approvals/approvals.component.ts
  - frontend/src/app/pages/approvals/approvals.component.html
  - frontend/src/app/pages/approvals/approvals.component.scss
  - frontend/src/app/app.routes.ts
  - frontend/src/app/app.component.ts
findings:
  critical: 0
  warning: 4
  info: 3
  total: 7
status: issues_found
---

# Phase 04: Code Review Report

**Reviewed:** 2026-11-24T00:00:00Z
**Depth:** standard
**Files Reviewed:** 15
**Status:** issues_found

## Summary

Reviewed the full approval dashboard feature: domain model, repository, service, controller, Angular service, and the approvals component. The overall architecture is solid — `[Authorize]` is applied to all endpoints, `GetByIdAndUserAsync` scopes every approve/reject to the authenticated user preventing IDOR, enum validation on Gemini output is thorough, and `RecommendationResponse.FromEntity` already handles malformed `IndicatorsJson` with a graceful try/catch. No critical issues were found.

The prior review flagged status filtering and JSON deserialization as critical — both are already correctly implemented in the code. This re-review supersedes those findings.

Four warnings are worth fixing before shipping: a timeout-based double-submit race in the frontend, the ability to re-activate an already-actioned recommendation through the service layer, missing subscription teardown in `ApprovalsComponent`, and an implicit per-entity `SaveChangesAsync` inside `AddAsync` that makes batch operations non-atomic. Three informational items round out the report.

---

## Warnings

### WR-01: `debounceTimer` can allow concurrent analysis calls after 5 seconds

**File:** `frontend/src/app/pages/approvals/approvals.component.ts:59-62`

**Issue:** `triggerAnalysis()` guards concurrent calls with `if (this.analyzing()) return` (line 54). However, it immediately schedules a `setTimeout` that resets `analyzing` to `false` after 5000 ms unconditionally — before the HTTP request to the backend completes. A Gemini analysis over a full 50-symbol watchlist can take significantly more than 5 seconds. When the timer fires first, the button re-enables and a second `triggerAnalysis()` call can be dispatched while the first is still in-flight. This can produce duplicate recommendation records for each symbol.

**Fix:** Remove the `debounceTimer` pattern entirely. The `analyzing` flag is already correctly reset in both the `next:` and `error:` callbacks, which is the right place for it. The 5-second safety net actively undermines the guard rather than helping it.

```typescript
triggerAnalysis(): void {
  if (this.analyzing()) return;
  this.analyzing.set(true);
  this.analyzeError.set(null);

  this.recommendationsService.triggerAnalysis().subscribe({
    next: () => {
      this.analyzing.set(false);
      this.lastRunAt.set(new Date());
      this.loadRecommendations();
    },
    error: (err) => {
      console.error('Analysis failed:', err);
      this.analyzeError.set('Analysis failed. Please try again.');
      this.analyzing.set(false);
    }
  });
}
```

---

### WR-02: `SetStatusAsync` permits re-activating already-actioned recommendations

**File:** `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs:143-153`

**Issue:** `SetStatusAsync` accepts `"Active"` as a valid target status (line 145's `allowed` array). Any caller with access to the service interface can flip an `Approved` or `Rejected` recommendation back to `Active`, making it re-appear in the approvals queue. The current controller does not use this path, but the service abstraction `IRecommendationService` has no contract preventing it. Additionally, there is no guard against transitioning from a terminal state — an `Approved` recommendation can be `Rejected` and vice versa.

**Fix:** Restrict allowed target statuses to the two terminal values, and add a guard that only allows transitioning from `"Active"`:

```csharp
public async Task<bool> SetStatusAsync(int id, int userId, string status, CancellationToken ct)
{
    var allowed = new[] { "Approved", "Rejected" };
    if (!allowed.Contains(status))
        throw new ArgumentException($"Invalid status: '{status}'", nameof(status));

    var rec = await _repository.GetByIdAndUserAsync(id, userId, ct);
    if (rec == null) return false;

    // Only transition from Active; ignore re-submissions on already-actioned cards.
    if (rec.Status != "Active") return false;

    rec.Status = status;
    await _repository.SaveChangesAsync(ct);
    return true;
}
```

---

### WR-03: HTTP subscriptions in `ApprovalsComponent` are not unsubscribed on destroy

**File:** `frontend/src/app/pages/approvals/approvals.component.ts:35,64,116`

**Issue:** `loadRecommendations()`, `triggerAnalysis()`, and `confirmAction()` each call `.subscribe(...)` without storing the returned `Subscription` and without `OnDestroy` teardown. If the user navigates away while an HTTP call is in-flight, the response callback executes after the component is destroyed and attempts to call `.set(...)` on signals belonging to a destroyed view context. With `ChangeDetectionStrategy.OnPush` this produces Angular runtime errors ("NG0953: Unexpected write to `signal`") and leaks the pending HTTP connection.

**Fix:** Implement `OnDestroy` with a `Subject` and pipe all subscriptions through `takeUntil`:

```typescript
import { Component, inject, OnInit, OnDestroy, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';

export class ApprovalsComponent implements OnInit, OnDestroy {
  private readonly destroy$ = new Subject<void>();

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadRecommendations(): void {
    this.loading.set(true);
    this.recommendationsService.getRecommendations()
      .pipe(takeUntil(this.destroy$))
      .subscribe({ ... });
  }
  // Apply .pipe(takeUntil(this.destroy$)) to triggerAnalysis() and confirmAction() as well.
}
```

---

### WR-04: `RecommendationRepository.AddAsync` calls `SaveChangesAsync` internally, making bulk operations non-atomic

**File:** `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs:27-31`

**Issue:** `AddAsync` calls `_dbContext.SaveChangesAsync` before returning (line 30). `RecommendationService.AnalyzeAsync` calls `AddAsync` once per symbol in a loop (line 130 of the service), so each symbol is committed in its own independent transaction. If the process is interrupted mid-loop (OOM, timeout, cancellation), partial results are persisted for some symbols but not others, with no rollback. Separately, the repository also exposes `SaveChangesAsync` as a public method, implying callers own the flush — but `AddAsync` has already flushed, creating a confusing two-contract API.

**Fix:** Remove the `SaveChangesAsync` call from inside `AddAsync`, and let the service control when to flush:

```csharp
// Repository — only stages the entity, does not flush
public Task AddAsync(TradeRecommendation recommendation, CancellationToken ct = default)
{
    _dbContext.TradeRecommendations.Add(recommendation);
    return Task.CompletedTask;
}

// Service — flush once after the full loop completes
foreach (var signal in validSignals)
{
    // ... build rec, add to list ...
    await _repository.AddAsync(rec, ct);
}
await _repository.SaveChangesAsync(ct); // single atomic commit
return recommendations;
```

---

## Info

### IN-01: `console.log` left in production navigation component

**File:** `frontend/src/app/app.component.ts:83`

**Issue:** `console.log('Selected stock:', symbol)` is in `selectStock()`, which runs on every stock selection from the search dropdown. This is a debug artifact that emits to the browser console for all users in production.

**Fix:** Remove the `console.log` call. The method has no other side effects that require replacement.

---

### IN-02: `GetUserId()` uses `0` as a sentinel for "no authenticated user"

**File:** `backend/src/Stockr.Api/Controllers/RecommendationsController.cs:25-26`

**Issue:** `int.TryParse(...)` returns `0` on failure, and callers guard with `if (userId == 0) return Unauthorized()`. This is functionally safe as long as no user has database ID `0` (auto-increment PKs start at 1 by convention). The pattern is fragile: future callers of `GetUserId()` could forget the `== 0` guard and silently operate as a ghost user. Using `0` as a semantic sentinel also makes intent unclear at the call sites.

**Fix:** Return `int?` and use `null` as the sentinel, which the compiler enforces:

```csharp
private int? GetUserId() =>
    int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

// caller:
var userId = GetUserId();
if (userId is null) return Unauthorized();
```

---

### IN-03: `analyzeError` signal is reused for two semantically distinct error classes

**File:** `frontend/src/app/pages/approvals/approvals.component.ts:72,128`

**Issue:** `analyzeError` is set both for analysis failures (line 76: `'Analysis failed. Please try again.'`) and for approve/reject failures (line 128: `'Approval unavailable — order execution is not yet configured.'`). These are different error categories with different recovery actions, but they surface in the same `<div class="analyze-error">` positioned below the analyze bar — not near the card that failed. If a user clicks "Reject" and sees an error, then successfully triggers analysis, the `analyzeError.set(null)` on line 57 silently clears the rejection error they may not have read yet.

**Fix:** Introduce a separate `actionError` signal for card-level action failures and display it near the confirmation row in the template, leaving `analyzeError` exclusively for analysis-triggered errors.

---

_Reviewed: 2026-11-24T00:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
