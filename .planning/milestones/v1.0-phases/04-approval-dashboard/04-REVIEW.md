---
phase: 04-approval-dashboard
reviewed: 2026-11-24T17:55:40Z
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
  critical: 2
  warning: 4
  info: 3
  total: 9
status: issues_found
---

# Phase 4: Code Review Report

**Reviewed:** 2026-11-24T17:55:40Z
**Depth:** standard
**Files Reviewed:** 15
**Status:** issues_found

## Summary

This phase delivers the approval dashboard: a backend recommendation pipeline (domain entity, repository, service, controller) and an Angular approvals page. The overall architecture is clean — clean layer separation, IDOR-safe approve/reject with userId scoping, and a solid two-step confirmation UI.

Two critical issues stand out. First, `GetActiveAsync` never filters by `Status`, so already-approved or already-rejected recommendations remain visible in the UI until they expire. Second, `RecommendationResponse.FromEntity` deserializes `IndicatorsJson` without error handling, which will crash the GET endpoint on any malformed row.

Four warnings cover a missing status validation guard in the service, a debounce timer leak on analysis success, an always-true `*ngIf` condition in the template, and a test that claims to validate service behavior but bypasses the service entirely. Three info items cover a `console.log`, the fragility of returning `0` from `GetUserId()`, and dead/commented code in test logic.

---

## Critical Issues

### CR-01: `GetActiveAsync` Does Not Filter by Status — Approved/Rejected Cards Stay Visible

**File:** `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs:19-22`

**Issue:** The query filters only on `ExpiresAt > DateTime.UtcNow` and `UserId`. The `Status` column (`"Active"`, `"Approved"`, `"Rejected"`) is never used as a filter. As a result, every recommendation the user approves or rejects will continue appearing in the GET `/api/recommendations` response — and in the approvals UI — until it expires (up to 4 hours). This breaks the core UX contract: approved/rejected cards should be dismissed from the queue.

**Fix:**
```csharp
public async Task<IReadOnlyList<TradeRecommendation>> GetActiveAsync(int userId, CancellationToken ct = default)
{
    return await _dbContext.TradeRecommendations
        .Where(r => r.UserId == userId
                 && r.ExpiresAt > DateTime.UtcNow
                 && r.Status == "Active")          // <-- add this
        .OrderByDescending(r => r.CompositeScore)
        .ToListAsync(ct);
}
```

---

### CR-02: Unhandled `JsonException` in `RecommendationResponse.FromEntity` Can Crash the GET Endpoint

**File:** `backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs:32-34`

**Issue:** `JsonSerializer.Deserialize<IndicatorDataDto>(rec.IndicatorsJson)` is called with no try/catch. If any row in the database has malformed JSON in `IndicatorsJson` (e.g., from a migration, a partial write, or manual data fix), the entire `GET /api/recommendations` call throws an unhandled exception. The controller's outer try/catch will convert it to a 500, but every user's recommendations list will fail to load until the bad row is cleaned up — a potential production outage.

**Fix:**
```csharp
public static RecommendationResponse FromEntity(TradeRecommendation rec)
{
    IndicatorDataDto? indicatorData = null;
    if (rec.IndicatorsJson != null)
    {
        try
        {
            indicatorData = JsonSerializer.Deserialize<IndicatorDataDto>(rec.IndicatorsJson);
        }
        catch (JsonException)
        {
            // Malformed JSON: degrade gracefully, return null indicators
            indicatorData = null;
        }
    }
    return new(
        rec.Id, rec.Symbol, rec.Action, rec.Strength, rec.Evidence,
        rec.Reasoning, rec.RiskLevel, rec.CompositeScore,
        rec.GeneratedAt, rec.ExpiresAt, indicatorData);
}
```

---

## Warnings

### WR-01: `SetStatusAsync` Accepts Arbitrary Status Strings — No Validation at Service Layer

**File:** `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs:143-150`

**Issue:** The service writes `rec.Status = status` directly with no validation that `status` is one of the allowed values (`"Active"`, `"Approved"`, `"Rejected"`). The controller currently only passes `"Approved"` or `"Rejected"`, but the service abstraction `IRecommendationService.SetStatusAsync(int id, int userId, string status, ...)` has no contract enforcement. Any future caller — or a test — can inject an arbitrary string and corrupt the status column silently.

**Fix:**
```csharp
public async Task<bool> SetStatusAsync(int id, int userId, string status, CancellationToken ct)
{
    var allowed = new[] { "Active", "Approved", "Rejected" };
    if (!allowed.Contains(status))
        throw new ArgumentException($"Invalid status: '{status}'", nameof(status));

    var rec = await _repository.GetByIdAndUserAsync(id, userId, ct);
    if (rec == null) return false;
    rec.Status = status;
    await _repository.SaveChangesAsync(ct);
    return true;
}
```

---

### WR-02: `triggerAnalysis()` Debounce Timer Is Not Cleared on Success Path

**File:** `frontend/src/app/pages/approvals/approvals.component.ts:59-78`

**Issue:** A 5-second `setTimeout` is created before the API call (line 59-62) to reset `analyzing` after a timeout. The error path correctly clears the timer (lines 72-75). However the success path (lines 65-68) never calls `clearTimeout(this.debounceTimer)`. After a successful analysis, the timer still fires 5 seconds later and redundantly sets `analyzing(false)` a second time. If `triggerAnalysis()` is called again within that 5-second window, the stale timer could fire mid-flight and prematurely clear `analyzing`.

**Fix:**
```typescript
next: () => {
  if (this.debounceTimer !== null) {
    clearTimeout(this.debounceTimer);
    this.debounceTimer = null;
  }
  this.analyzing.set(false);
  this.lastRunAt.set(new Date());
  this.loadRecommendations();
},
```

---

### WR-03: `*ngIf="lastRunAt() || true"` Always Renders — Dead Conditional

**File:** `frontend/src/app/pages/approvals/approvals.component.html:21`

**Issue:** The expression `lastRunAt() || true` is always truthy. The `*ngIf` directive is never `false`, so it provides no conditional behavior. The intent was likely to show the label only when `lastRunAt()` is set, or to always show it (in which case `*ngIf` should be removed entirely). As written, it is misleading dead logic.

**Fix (always show the label — remove the directive):**
```html
<span class="last-run-label">{{ getLastRunLabel() }}</span>
```

**Fix (show only after first analysis run):**
```html
<span class="last-run-label" *ngIf="lastRunAt()">{{ getLastRunLabel() }}</span>
```

---

### WR-04: `RecommendationRepositoryPhase4Tests` Third Test Does Not Exercise the Service

**File:** `backend/tests/Stockr.Tests/Infrastructure/RecommendationRepositoryPhase4Tests.cs:143-208`

**Issue:** The test `RecommendationService_AnalyzeAsync_PersistsIndicatorsJson_OnTradeRecommendation` is titled as a service-level integration test, but it never instantiates `RecommendationService`. It manually builds a `TradeRecommendation`, calls `mockRepository.Object.AddAsync(rec, ...)` directly, and then asserts the captured entity. This validates only the Moq callback mechanism, not the actual service logic. If `RecommendationService.AnalyzeAsync` were changed to omit setting `IndicatorsJson`, this test would still pass. The test provides false confidence.

**Fix:** Either refactor the test to instantiate and invoke `RecommendationService` with appropriate mocks for all its dependencies (including `ISignalServiceClient`, `IWatchlistRepository`, `IConfiguration`, and `ILogger`), or rename and document it as a "mock infrastructure smoke test" to signal it is not testing service behavior.

---

## Info

### IN-01: `console.log` Debug Statement in Production Component

**File:** `frontend/src/app/app.component.ts:83`

**Issue:** `console.log('Selected stock:', symbol)` is left inside `selectStock()`. This is a debug artifact in a shipped component that runs on every stock selection from the search dropdown.

**Fix:** Remove the `console.log` call entirely. The method has no other side effects (search results are cleared, `isSearchOpen` is set) so no replacement is needed.

---

### IN-02: `GetUserId()` Returns `0` on Parse Failure — Fragile Sentinel Value

**File:** `backend/src/Stockr.Api/Controllers/RecommendationsController.cs:25-26`

**Issue:** `GetUserId()` returns `0` when the `NameIdentifier` claim is missing or non-numeric. The callers guard against this with `if (userId == 0) return Unauthorized()`. This is functionally safe as long as no user ever has database ID `0` (auto-increment integer PKs typically start at 1). The pattern is fragile, though: `0` is not a semantically meaningful "no user" sentinel in a typed system, and future callers of `GetUserId()` might forget the guard.

**Fix (preferred):** Return `int?` and use null as the sentinel:
```csharp
private int? GetUserId() =>
    int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

// caller:
var userId = GetUserId();
if (userId is null) return Unauthorized();
```

---

### IN-03: `analyzeError` Signal Is Reused for Two Unrelated Error Classes

**File:** `frontend/src/app/pages/approvals/approvals.component.ts:72` and `123`

**Issue:** `analyzeError` is set both for analysis failures (`'Analysis failed. Please try again.'`) and for approval/rejection failures (`'Approval unavailable — order execution is not yet configured.'`). These are semantically different errors displayed in the same `<div class="analyze-error">` element in the template. If a user triggers analysis after seeing an approval error, the stale message is cleared in `triggerAnalysis()` before the API call — which is fine. But if analysis succeeds and an approval error then appears, the error message sits below the analyze bar rather than near the card, creating confusing placement for the user.

**Fix:** Introduce a separate `actionError` signal for card-level action failures, and display it near the confirmation row in the template rather than the global analyze-bar error zone.

---

_Reviewed: 2026-11-24T17:55:40Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
