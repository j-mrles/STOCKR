---
phase: 04-approval-dashboard
fixed_at: 2026-11-24T18:03:04Z
review_path: .planning/phases/04-approval-dashboard/04-REVIEW.md
iteration: 2
findings_in_scope: 4
fixed: 4
skipped: 0
status: all_fixed
---

# Phase 04: Code Review Fix Report

**Fixed at:** 2026-11-24T18:03:04Z
**Source review:** .planning/phases/04-approval-dashboard/04-REVIEW.md
**Iteration:** 2

**Summary:**
- Findings in scope: 4
- Fixed: 4
- Skipped: 0

## Fixed Issues

### WR-01: `debounceTimer` can allow concurrent analysis calls after 5 seconds

**Files modified:** `frontend/src/app/pages/approvals/approvals.component.ts`
**Commit:** 4dc7ba3e
**Applied fix:** Removed the `debounceTimer` field, the `setTimeout` call, and all `clearTimeout` guards from `triggerAnalysis()`. The `analyzing` signal is now reset exclusively in the `next:` and `error:` callbacks of the HTTP subscription. No 5-second race window remains where a second concurrent analysis call could be dispatched.

### WR-02: `SetStatusAsync` permits re-activating already-actioned recommendations

**Files modified:** `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs`
**Commit:** 01fc892a
**Applied fix:** Restricted the `allowed` array to `["Approved", "Rejected"]` (removed `"Active"`), and added an early-return guard `if (rec.Status != "Active") return false` so that already-actioned recommendations cannot be transitioned to any other status, preventing re-activation of Approved or Rejected records.

### WR-03: HTTP subscriptions in `ApprovalsComponent` are not unsubscribed on destroy

**Files modified:** `frontend/src/app/pages/approvals/approvals.component.ts`
**Commit:** 98776a65
**Applied fix:** Added `OnDestroy` to the class declaration alongside `OnInit`. Added imports for `Subject` from `rxjs` and `takeUntil` from `rxjs/operators`. Added `private readonly destroy$` subject. Implemented `ngOnDestroy()` to emit and complete it. Piped all three subscriptions (`loadRecommendations`, `triggerAnalysis`, `confirmAction`) through `.pipe(takeUntil(this.destroy$))` before `.subscribe(...)`.

### WR-04: `RecommendationRepository.AddAsync` calls `SaveChangesAsync` internally, making bulk operations non-atomic

**Files modified:** `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs`, `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs`
**Commit:** 28dfece0
**Applied fix:** Changed `AddAsync` in the repository from `async Task` to synchronous `Task`, removing the internal `await _dbContext.SaveChangesAsync(ct)` call — it now only stages the entity and returns `Task.CompletedTask`. Added a single `await _repository.SaveChangesAsync(ct)` call in `AnalyzeAsync` after the full loop completes, making the entire batch a single atomic transaction.

---

_Fixed: 2026-11-24T18:03:04Z_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 2_
