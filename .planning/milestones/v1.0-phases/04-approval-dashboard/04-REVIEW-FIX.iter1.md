---
phase: 04-approval-dashboard
fixed_at: 2026-11-24T18:10:00Z
review_path: .planning/phases/04-approval-dashboard/04-REVIEW.md
iteration: 1
findings_in_scope: 6
fixed: 6
skipped: 0
status: all_fixed
---

# Phase 4: Code Review Fix Report

**Fixed at:** 2026-11-24T18:10:00Z
**Source review:** .planning/phases/04-approval-dashboard/04-REVIEW.md
**Iteration:** 1

**Summary:**
- Findings in scope: 6
- Fixed: 6
- Skipped: 0

## Fixed Issues

### CR-01: `GetActiveAsync` Does Not Filter by Status — Approved/Rejected Cards Stay Visible

**Files modified:** `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs`
**Commit:** 38d52b76
**Applied fix:** Added `&& r.Status == "Active"` to the LINQ `Where` predicate in `GetActiveAsync`, so approved and rejected recommendations are excluded from the GET response immediately after the user acts on them.

---

### CR-02: Unhandled `JsonException` in `RecommendationResponse.FromEntity` Can Crash the GET Endpoint

**Files modified:** `backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs`
**Commit:** ac49082f
**Applied fix:** Converted `FromEntity` from an expression-bodied member to a block-bodied method. `JsonSerializer.Deserialize<IndicatorDataDto>` is now wrapped in a `try/catch (JsonException)` block that degrades gracefully by returning `null` for `IndicatorData` instead of propagating the exception and causing a 500 for all users.

---

### WR-01: `SetStatusAsync` Accepts Arbitrary Status Strings — No Validation at Service Layer

**Files modified:** `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs`
**Commit:** ebf9cf79
**Applied fix:** Added an `allowed` array guard at the top of `SetStatusAsync`. Any caller passing a value outside `{ "Active", "Approved", "Rejected" }` now receives an `ArgumentException` immediately, preventing silent corruption of the status column.

---

### WR-02: `triggerAnalysis()` Debounce Timer Is Not Cleared on Success Path

**Files modified:** `frontend/src/app/pages/approvals/approvals.component.ts`
**Commit:** 12a8e871
**Applied fix:** Added `clearTimeout(this.debounceTimer)` / `this.debounceTimer = null` at the top of the `next:` callback in `triggerAnalysis()`, matching the pattern already used in the `error:` callback. Also added an explicit `this.analyzing.set(false)` in the success path so the loading state is cleared without relying on the stale timer.

---

### WR-03: `*ngIf="lastRunAt() || true"` Always Renders — Dead Conditional

**Files modified:** `frontend/src/app/pages/approvals/approvals.component.html`
**Commit:** ba522faa
**Applied fix:** Removed the `*ngIf` directive entirely from the `last-run-label` span. Since `getLastRunLabel()` already returns `'No analysis run yet'` when `lastRunAt()` is null, always rendering the span is correct and removes the misleading dead conditional.

---

### WR-04: `RecommendationRepositoryPhase4Tests` Third Test Does Not Exercise the Service

**Files modified:** `backend/tests/Stockr.Tests/Infrastructure/RecommendationRepositoryPhase4Tests.cs`
**Commit:** 3c665dd6
**Applied fix:** Renamed the test method from `RecommendationService_AnalyzeAsync_PersistsIndicatorsJson_OnTradeRecommendation` to `MockInfrastructureSmoke_IndicatorsJson_IsSetOnEntityBeforeAddAsync` and added a prominent comment block explaining it is a mock infrastructure smoke test, that it does not exercise `RecommendationService`, and that a real service-layer integration test should be added separately. This eliminates the false confidence without requiring a full service mock scaffold in this phase.

---

_Fixed: 2026-11-24T18:10:00Z_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
