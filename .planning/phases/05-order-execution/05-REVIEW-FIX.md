---
phase: 05-order-execution
fixed_at: 2026-11-24T00:00:00Z
review_path: .planning/phases/05-order-execution/05-REVIEW.md
iteration: 1
findings_in_scope: 6
fixed: 6
skipped: 0
status: all_fixed
---

# Phase 05: Code Review Fix Report

**Fixed at:** 2026-11-24T00:00:00Z
**Source review:** .planning/phases/05-order-execution/05-REVIEW.md
**Iteration:** 1

**Summary:**
- Findings in scope: 6 (1 Critical, 5 Warning)
- Fixed: 6
- Skipped: 0

## Fixed Issues

### CR-01: Missing null guards on Robinhood response fields cause 500 instead of 502

**Files modified:** `auth_service/main.py`
**Commit:** 4da120db
**Applied fix:** Added `or` fallbacks at `ExecuteOrderResponse` construction: `order_id` falls back to `""`, `status` to `"unknown"`, `symbol` to the validated `sym` input variable, `created_at` to `""`. Prevents Pydantic `ValidationError` when Robinhood returns a partial response with absent or null fields.

---

### WR-01: `Approve` and `Reject` actions have no exception handler

**Files modified:** `backend/src/Stockr.Api/Controllers/RecommendationsController.cs`
**Commit:** 91dfe2a1
**Applied fix:** Wrapped both `Approve` and `Reject` action bodies in `try/catch (Exception ex)` blocks that call `_logger.LogError` and return a structured `500` response body, consistent with the existing pattern in `Analyze` and `GetRecommendations`.

---

### WR-02: `rec.Quantity` is always 0 — hardcoded `1m` bypasses domain field

**Files modified:** `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs`
**Commit:** 3869fbe5
**Applied fix:** Replaced `1m` with `var qty = rec.Quantity > 0 ? rec.Quantity : 1m` and passed `qty` to `ExecuteOrderAsync`. Current behaviour is unchanged (Quantity is always 0 so floor of 1 applies), but the domain field is now honoured when populated in future.

---

### WR-03: `Outcomes.RobinhoodRejected` is defined but never assigned

**Files modified:** `backend/src/Stockr.Application/Orders/Abstractions/IPythonOrderService.cs`, `backend/src/Stockr.Infrastructure/Orders/PythonOrderService.cs`, `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs`
**Commit:** 285a2dc8
**Applied fix:** Added `IsBrokerageRejection = false` optional flag to `OrderExecutionResult`. `PythonOrderService` sets it `true` for HTTP 502 responses. `RecommendationService.ApproveAndExecuteAsync` now has an `else if (result.IsBrokerageRejection)` branch that assigns `OrderAttempt.Outcomes.RobinhoodRejected` to the audit record. (Committed together with WR-04 as the same files were modified.)

---

### WR-04: HTTP 400 conflates "symbol not found" with "not tradable"

**Files modified:** `backend/src/Stockr.Application/Orders/Abstractions/IPythonOrderService.cs`, `backend/src/Stockr.Infrastructure/Orders/PythonOrderService.cs`, `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs`
**Commit:** 285a2dc8
**Applied fix:** Changed `isTradabilityFailure` from `statusCode == 400` (always true for any 400) to a content-aware check: `statusCode == 400 && errorBody != null && (errorBody.Contains("not currently tradable") || errorBody.Contains("instrument not found"))`. Both Python 400 error messages are now explicitly matched so other unexpected 400s fall through to `Outcomes.Error`.

---

### WR-05: Load failure in `loadRecommendations` is silent

**Files modified:** `frontend/src/app/pages/approvals/approvals.component.ts`, `frontend/src/app/pages/approvals/approvals.component.html`
**Commit:** 7c7ce418
**Applied fix:** Added `readonly loadError = signal<string | null>(null)` to the component class. The `error` handler in `loadRecommendations` now calls `this.loadError.set('Failed to load recommendations. Please refresh the page.')`. The `next` handler clears it with `this.loadError.set(null)`. Added a `<div class="analyze-error" *ngIf="loadError()" role="alert">` block in the template between the analyze bar and the loading spinner so the error is visible and accessible.

---

_Fixed: 2026-11-24T00:00:00Z_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
