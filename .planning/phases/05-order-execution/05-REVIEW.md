---
phase: 05-order-execution
reviewed: 2026-11-24T00:00:00Z
depth: standard
files_reviewed: 19
files_reviewed_list:
  - auth_service/main.py
  - auth_service/tests/test_orders.py
  - backend/src/Stockr.Api/Controllers/RecommendationsController.cs
  - backend/src/Stockr.Application/Orders/Abstractions/IPythonOrderService.cs
  - backend/src/Stockr.Application/Recommendations/Abstractions/IOrderAttemptRepository.cs
  - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs
  - backend/src/Stockr.Application/Recommendations/Dtos/ApproveResult.cs
  - backend/src/Stockr.Domain/Trading/OrderAttempt.cs
  - backend/src/Stockr.Domain/Trading/TradeRecommendation.cs
  - backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs
  - backend/src/Stockr.Infrastructure/DependencyInjection.cs
  - backend/src/Stockr.Infrastructure/Orders/PythonOrderService.cs
  - backend/src/Stockr.Infrastructure/Persistence/OrderAttemptRepository.cs
  - backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs
  - backend/tests/Stockr.Tests/Api/RecommendationsApproveOrderTests.cs
  - backend/tests/Stockr.Tests/Infrastructure/OrderAttemptRepositoryTests.cs
  - frontend/src/app/core/recommendations/recommendations.service.ts
  - frontend/src/app/pages/approvals/approvals.component.html
  - frontend/src/app/pages/approvals/approvals.component.ts
findings:
  critical: 1
  warning: 5
  info: 3
  total: 9
status: issues_found
---

# Phase 05: Code Review Report

**Reviewed:** 2026-11-24T00:00:00Z
**Depth:** standard
**Files Reviewed:** 19
**Status:** issues_found

## Summary

This phase introduces the full order-execution pipeline: a Python `/orders/execute` endpoint, a C# typed HTTP client (`PythonOrderService`), an audit-log repository (`OrderAttemptRepository`), an `ApproveAndExecuteAsync` orchestration method, and an Angular approval UI with confirmation flow.

Overall the architecture is solid. The idempotency guard using `IsConcurrencyToken()` on `OrderId` is a good pattern. Symbol validation in Python is correctly placed before any external call. The two-step confirm UI prevents accidental order placement.

One critical issue: missing Robinhood response field guards in `execute_order` can produce an unhandled Pydantic `ValidationError` (500) instead of the intended 502. Five warnings cover an unguarded controller action method, a hardcoded order quantity that ignores the domain field, dead audit-outcome code, an error 400 conflation in the HTTP client, and a silent load-failure in the frontend. Three info items cover code order, dead code, and a UX routing mismatch.

---

## Critical Issues

### CR-01: Missing null guards on Robinhood response fields cause 500 instead of 502

**File:** `auth_service/main.py:173-178`

**Issue:** `result.get("id")`, `result.get("state")`, `result.get("symbol")`, and `result.get("created_at")` are passed directly to `ExecuteOrderResponse` fields that are typed as `str` (non-optional in the Pydantic model). If Robinhood returns a partial response (e.g., a queued order where `symbol` is absent or `created_at` is `null`), `result.get(...)` returns `None` and Pydantic raises a `ValidationError`, producing an unhandled 500. Only `quantity` has a fallback (`or request.quantity`). The fix is to either make all response fields optional in `ExecuteOrderResponse`, or add per-field fallbacks before constructing the response object.

**Fix:**
```python
# Option A — add fallbacks at construction time
return ExecuteOrderResponse(
    order_id=result.get("id") or "",
    status=result.get("state") or "unknown",
    symbol=result.get("symbol") or sym,     # fall back to validated input
    quantity=float(result.get("quantity") or request.quantity),
    created_at=result.get("created_at") or "",
)

# Option B — make fields optional in the response model
class ExecuteOrderResponse(BaseModel):
    order_id: str | None = None
    status: str | None = None
    symbol: str | None = None
    quantity: float
    created_at: str | None = None
```

---

## Warnings

### WR-01: `Approve` action has no exception handler — unhandled exceptions bypass controller logger

**File:** `backend/src/Stockr.Api/Controllers/RecommendationsController.cs:97`

**Issue:** `ApproveAndExecuteAsync` is called without a surrounding `try/catch`. If the method throws (e.g., a `DbUpdateException` during audit log write, or an `HttpRequestException` from `PythonOrderService`), the exception propagates to the ASP.NET middleware and returns a generic 500. The other two mutating actions (`Analyze`, `GetRecommendations`) both have try/catch blocks that log via `_logger` and return a structured error body. `Approve` and `Reject` are inconsistent with this pattern and their failures will appear in middleware logs only.

**Fix:**
```csharp
[HttpPost("{id}/approve")]
public async Task<IActionResult> Approve(int id, CancellationToken ct)
{
    var userId = GetUserId();
    if (userId == 0) return Unauthorized();

    try
    {
        var result = await _recommendationService.ApproveAndExecuteAsync(id, userId, ct);
        if (result.NotFound) return NotFound();
        if (result.AlreadyExecuted) return Ok(new { orderId = result.OrderId, idempotent = true });
        if (result.Success) return Accepted(new { orderId = result.OrderId });
        return UnprocessableEntity(new { error = result.ErrorMessage });
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Unhandled error approving recommendation {Id} for user {UserId}", id, userId);
        return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Order approval failed. Please try again." });
    }
}
```

### WR-02: `rec.Quantity` is always 0 — hardcoded `1m` bypasses the domain field

**File:** `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs:188`

**Issue:** `ApproveAndExecuteAsync` calls `_orderService.ExecuteOrderAsync(rec.Symbol, 1m, userId, ct)` with quantity hardcoded to `1m`. The `TradeRecommendation.Quantity` property exists and is populated during `AnalyzeAsync` (always set to `0`). This means the DB column stores `0` for all recommendations, and the `Quantity` field on the domain entity is dead. While the current intent may be "always buy 1 share", the inconsistency means: (a) the DB record does not reflect what was ordered, and (b) any future change that sets a non-zero quantity in `AnalyzeAsync` will be silently ignored at execution time.

**Fix:**
Either remove `Quantity` from the domain entity and DB schema, or populate it in `AnalyzeAsync` and read it in `ApproveAndExecuteAsync`:
```csharp
// In ApproveAndExecuteAsync — use the recommendation's quantity, with a floor of 1
var qty = rec.Quantity > 0 ? rec.Quantity : 1m;
var result = await _orderService.ExecuteOrderAsync(rec.Symbol, qty, userId, ct);
```

### WR-03: `Outcomes.RobinhoodRejected` is defined but never assigned — dead audit outcome

**File:** `backend/src/Stockr.Domain/Trading/OrderAttempt.cs:24`

**Issue:** `OrderAttempt.Outcomes.RobinhoodRejected = "RobinhoodRejected"` is a named constant but no code path in `RecommendationService.ApproveAndExecuteAsync` ever assigns it. The outcome classification in the service only produces `Placed`, `PreflightFailed`, or `Error`. If Robinhood explicitly rejects an order at the brokerage level (HTTP 502 from Python), it is recorded as `Error` rather than `RobinhoodRejected`, making the audit log less informative. If the constant is not intended to be used yet, it should be removed to avoid false expectations.

**Fix:**
Add a distinct branch in `ApproveAndExecuteAsync` to distinguish Robinhood-level rejections. Alternatively, if not needed, delete the constant:
```csharp
// In RecommendationService.cs — distinguish brokerage rejection (HTTP 502) from generic error
else if (result.IsTradabilityFailure)
{
    attempt.Outcome = OrderAttempt.Outcomes.PreflightFailed;
    attempt.RejectionReason = result.ErrorMessage;
}
else if (/* result signals brokerage rejection, e.g. a new flag IsBrokerageRejection */)
{
    attempt.Outcome = OrderAttempt.Outcomes.RobinhoodRejected;
    attempt.RejectionReason = result.ErrorMessage;
}
else
{
    attempt.Outcome = OrderAttempt.Outcomes.Error;
    attempt.RejectionReason = result.ErrorMessage;
}
```

### WR-04: HTTP 400 from Python conflates "symbol not found" with "not tradable" — both become `IsTradabilityFailure = true`

**File:** `backend/src/Stockr.Infrastructure/Orders/PythonOrderService.cs:42`

**Issue:** `IsTradabilityFailure` is set to `true` for any HTTP 400. The Python service returns 400 for two distinct situations: an unknown instrument (`"instrument not found for {sym}"`) and a known but non-tradable instrument (`"{sym} is not currently tradable"`). An unknown instrument is more likely an internal data or configuration error, whereas a non-tradable instrument is a valid business rejection. Both map to `PreflightFailed` in the audit log, which reduces diagnostic value. The controller returns `422 UnprocessableEntity` for both, which is correct for tradability failures but misleading for unknown instruments.

**Fix:**
Inspect the error body in `TryReadErrorBodyAsync` to distinguish the cases:
```csharp
var isTradabilityFailure = (int)response.StatusCode == 400
    && errorBody != null
    && (errorBody.Contains("not currently tradable", StringComparison.OrdinalIgnoreCase)
        || errorBody.Contains("instrument not found", StringComparison.OrdinalIgnoreCase));
```
Or introduce a separate `IsInstrumentNotFound` flag in `OrderExecutionResult` and handle it upstream.

### WR-05: Load failure in `loadRecommendations` is silent — user sees empty state with no error

**File:** `frontend/src/app/pages/approvals/approvals.component.ts:53-56`

**Issue:** The `error` handler in `loadRecommendations` calls `console.error` and sets `loading` to `false`, but does not set any user-visible error signal. The template shows the empty-state message ("No pending recommendations") when `recommendations().length === 0`, so a network or auth error is indistinguishable from a legitimately empty list. The user has no indication that loading failed.

**Fix:**
Add an error signal for load failures and show it in the template:
```typescript
// In component class — add signal
readonly loadError = signal<string | null>(null);

// In error handler
error: (err) => {
  console.error('Failed to load recommendations:', err);
  this.loading.set(false);
  this.loadError.set('Failed to load recommendations. Please refresh the page.');
}
```
```html
<!-- In template, below analyze-bar -->
<div class="analyze-error" *ngIf="loadError()" role="alert">
  {{ loadError() }}
</div>
```

---

## Info

### IN-01: `SYMBOL_PATTERN` is defined after the route that uses it

**File:** `auth_service/main.py:335`

**Issue:** `SYMBOL_PATTERN = re.compile(r"^[A-Z]{1,10}$")` appears at line 335, after the `execute_order` route function at line 119 that references it. Python resolves the name at call time (not at function definition time), so this works correctly at runtime. However, the ordering is confusing and fragile — a reader scanning top-to-bottom encounters the usage before the definition. For the existing `/signals/compute` endpoint (line 338) the pattern is defined just above it, which is the expected convention.

**Fix:** Move the `SYMBOL_PATTERN` definition to just after the model classes (after line 116, before `execute_order`).

### IN-02: `console.error` calls remain in production frontend code

**File:** `frontend/src/app/pages/approvals/approvals.component.ts:54,72,125,149`

**Issue:** Four `console.error(...)` calls will appear in browser developer tools in production. The project does not appear to have a structured frontend logger, so these are debug artifacts.

**Fix:** Either remove them or replace with a structured logging service if one exists in the project.

### IN-03: Reject error is surfaced in `analyzeError` instead of a card-level error

**File:** `frontend/src/app/pages/approvals/approvals.component.ts:150`

**Issue:** When a rejection API call fails, the error is set on `this.analyzeError` (the banner intended for analysis-trigger failures), rather than on the card's `errorMessage` field. This means a reject failure shows the error at the top of the page rather than inline on the card that failed, and the banner text ("Rejection failed. Please try again.") appears in the analysis section rather than near the action that caused it.

**Fix:**
```typescript
error: (err) => {
  console.error('Reject failed:', err);
  const m = new Map(this.cardState());
  m.set(id, {
    ...this.getCardState(id),
    pendingConfirm: null,
    errorMessage: 'Rejection failed. Please try again.'
  });
  this.cardState.set(m);
}
```

---

_Reviewed: 2026-11-24T00:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
