---
phase: 05-order-execution
verified: 2026-11-24T22:00:00Z
status: human_needed
score: 4/4
overrides_applied: 0
human_verification:
  - test: "Approve a Buy recommendation end-to-end against the running stack"
    expected: "Card shows Robinhood order ID (UUID string) in the success zone; order appears in the Robinhood account"
    why_human: "Requires a live Robinhood session via robin_stocks — cannot verify rh.orders.order_buy_market produces a real order without calling the actual API"
  - test: "Approve a recommendation for a non-tradable symbol (e.g., one on position_closing_only)"
    expected: "Card shows inline error message with the rejection reason; no order is placed; OrderAttempt row with Outcome=PreflightFailed written to DB"
    why_human: "Requires a live symbol that is actually non-tradable in the Robinhood account"
  - test: "Click Approve twice in rapid succession on the same recommendation"
    expected: "Second click is a no-op — Approve button is disabled while first request is in-flight (submitting=true); if two requests somehow reach the server, the second returns idempotent=true with the same orderId"
    why_human: "Race condition behavior and UI disable-during-flight require browser testing"
  - test: "Inspect the OrderAttempts table after a successful approval and after a preflight failure"
    expected: "Placed row has OrderId set, Symbol/UserId/AttemptedAt populated; PreflightFailed row has RejectionReason set, OrderId null"
    why_human: "Requires querying the live SQLite DB after real operations — not testable with static code analysis"
audit_acknowledged:
  milestone: v1.1
  at: 2026-12-08
  status: human_needed
---

# Phase 5: Order Execution — Verification Report

**Phase Goal:** Approving a recommendation actually places a market order via robin_stocks through the Python auth service, with idempotency guards and a full audit trail on every attempt.
**Verified:** 2026-11-24T22:00:00Z
**Status:** human_needed
**Re-verification:** No — initial verification

## Goal Achievement

### Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | Approving a Buy recommendation results in a market buy order via Robinhood; the returned order ID is stored on the recommendation and displayed to the user | VERIFIED | `execute_order` in `auth_service/main.py` calls `rh.orders.order_buy_market`; `PythonOrderService.ExecuteOrderAsync` deserializes `order_id`; `RecommendationService.ApproveAndExecuteAsync` sets `rec.OrderId = result.OrderId`; controller returns `Accepted(new { orderId })`; Angular template success zone renders `getCardState(rec.id).orderId` |
| 2 | Before any order is submitted, tradability is checked; non-tradable symbols abort with a clear error message visible in the UI | VERIFIED | Python `execute_order` calls `rh.stocks.get_instruments_by_symbols` and raises HTTP 400 with `"{sym} is not currently tradable: {reason}"` if `tradability != "tradable"`; `PythonOrderService` maps HTTP 400 body to `IsTradabilityFailure=true`; controller returns 422 `{ error }`; Angular `confirmAction()` extracts `err.error?.error` and sets `errorMessage` on card; template error zone renders per-card `errorMessage` with `role="alert"` |
| 3 | Clicking Approve twice results in exactly one order placed; the second attempt is a no-op returning the existing order ID | VERIFIED | `RecommendationService.ApproveAndExecuteAsync` checks `rec.OrderId != null` before calling Python and returns `AlreadyExecuted=true` (soft idempotency); `TradeRecommendation.OrderId` configured as `IsConcurrencyToken()` in `StockrDbContext` (line 105); `DbUpdateConcurrencyException` caught in `ApproveAndExecuteAsync` with `Entry(rec).ReloadAsync` returning idempotent response (hard idempotency); Angular sets `submitting=true` to disable button during flight |
| 4 | Every execution attempt — success, preflight failure, Robinhood rejection, or error — is written to the audit log with outcome, symbol, user ID, and timestamp | VERIFIED | `OrderAttempt` entity has `Outcome`, `Symbol`, `UserId`, `AttemptedAt`, `RecommendationId`, `RejectionReason`; `ApproveAndExecuteAsync` builds and writes `OrderAttempt` for all branches (Placed / PreflightFailed / RobinhoodRejected / Error) before `_repository.SaveChangesAsync` on the recommendation; audit is committed first so it survives concurrency exceptions (T-05-07); `OrderAttempts` table created by migration `AddOrderExecutionSchema` |

**Score:** 4/4 truths verified

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `auth_service/main.py` | POST /orders/execute FastAPI route | VERIFIED | Route registered at `/orders/execute`; `ExecuteOrderRequest`, `ExecuteOrderResponse` Pydantic models; `execute_order` function with preflight + order placement (lines 119–179) |
| `auth_service/tests/test_orders.py` | pytest tests for order endpoint | VERIFIED | 10 tests covering success, not-tradable, None response, instrument-not-found (empty/None element), invalid symbol (lowercase/too-long/spaces), session expired, preflight exception |
| `backend/src/Stockr.Domain/Trading/OrderAttempt.cs` | OrderAttempt domain entity with Outcome | VERIFIED | All required fields present; `Outcomes` static class defines "Placed", "PreflightFailed", "RobinhoodRejected", "Error" |
| `backend/src/Stockr.Application/Orders/Abstractions/IPythonOrderService.cs` | typed client interface with OrderExecutionResult | VERIFIED | `IPythonOrderService.ExecuteOrderAsync` returns `OrderExecutionResult(bool Success, string? OrderId, string? ErrorMessage, bool IsTradabilityFailure, bool IsBrokerageRejection)` |
| `backend/src/Stockr.Infrastructure/Persistence/OrderAttemptRepository.cs` | IOrderAttemptRepository implementation | VERIFIED | `AddAsync` delegates to `_context.OrderAttempts.AddAsync`; `SaveChangesAsync` delegates to `_context.SaveChangesAsync` |
| `backend/tests/Stockr.Tests/Api/RecommendationsApproveOrderTests.cs` | xUnit tests for ORD-01, ORD-02, ORD-03 | VERIFIED | 4 tests with `[Trait("Category", "Phase5")]`: success (202 + orderId), idempotent (200 + idempotent=true), tradability failure (422 + error), not found (404) |
| `backend/tests/Stockr.Tests/Infrastructure/OrderAttemptRepositoryTests.cs` | xUnit tests for ORD-04 | VERIFIED | 2 tests: Placed outcome with OrderId, PreflightFailed outcome with RejectionReason; uses in-memory SQLite |
| `frontend/src/app/core/recommendations/recommendations.service.ts` | approve() returns Observable with orderId | VERIFIED | `ApproveResponse` interface exported; `approve()` returns `Observable<ApproveResponse>`; `CardUiState` extended with `orderId`, `errorMessage`, `submitting` |
| `frontend/src/app/pages/approvals/approvals.component.ts` | component handling orderId and errorMessage on card state | VERIFIED | `confirmAction()` sets `submitting=true` before call; `next` path sets `orderId` and `outcome='approved'`; `error` path extracts `err.error?.error` and sets `errorMessage` without setting outcome |
| `frontend/src/app/pages/approvals/approvals.component.html` | success zone (order ID) and error zone (rejection reason) | VERIFIED | Success zone at lines 206–209 (`*ngIf="outcome === 'approved' && orderId"`); error zone at lines 212–214 (`*ngIf="errorMessage"` with `role="alert"`); Confirm button has `[disabled]="submitting || outcome !== null || isExpired"` |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| `execute_order()` | `rh.stocks.get_instruments_by_symbols` | preflight before order | VERIFIED | `instruments = rh.stocks.get_instruments_by_symbols(sym)` at `main.py:144` |
| `execute_order()` | `rh.orders.order_buy_market` | order placement after preflight passes | VERIFIED | `result = rh.orders.order_buy_market(sym, request.quantity)` at `main.py:162` |
| `RecommendationsController.Approve()` | `RecommendationService.ApproveAndExecuteAsync()` | IRecommendationService interface | VERIFIED | `var result = await _recommendationService.ApproveAndExecuteAsync(id, userId, ct)` at controller line 99 |
| `RecommendationService.ApproveAndExecuteAsync()` | `IPythonOrderService.ExecuteOrderAsync()` | injected dependency | VERIFIED | `var result = await _orderService.ExecuteOrderAsync(rec.Symbol, qty, userId, ct)` at service line 189 |
| `RecommendationService.ApproveAndExecuteAsync()` | `IOrderAttemptRepository.AddAsync()` | audit log write regardless of outcome | VERIFIED | `await _orderAttemptRepository.AddAsync(attempt, ct)` at service line 222 — called after all outcome branches are set |
| `StockrDbContext` | `OrderAttempts` table | EF migration AddOrderExecutionSchema | VERIFIED | `public DbSet<OrderAttempt> OrderAttempts { get; set; }` in `StockrDbContext.cs:24`; migration `20261124201655_AddOrderExecutionSchema.cs` creates the table |
| `approvals.component.ts confirmAction()` | `RecommendationsService.approve()` | Observable subscription | VERIFIED | `this.recommendationsService.approve(id).pipe(takeUntil(this.destroy$)).subscribe(...)` at component line 114 |
| `CardUiState.orderId` | `approvals.component.html` success zone | signal-based binding | VERIFIED | `getCardState(rec.id).orderId` rendered in success zone at template line 208 |

### Data-Flow Trace (Level 4)

| Artifact | Data Variable | Source | Produces Real Data | Status |
|----------|---------------|--------|-------------------|--------|
| `approvals.component.html` success zone | `orderId` | `PythonOrderService` deserializes `order_id` from Python HTTP response body → stored in `rec.OrderId` → returned in controller `Accepted(new { orderId })` → `ApproveResponse.orderId` → `cardState.orderId` | Python calls `rh.orders.order_buy_market` which returns a real Robinhood order dict with `"id"` field | FLOWING |
| `approvals.component.html` error zone | `errorMessage` | Python 400 response `{"detail": "..."}` → `PythonOrderService.TryReadErrorBodyAsync` extracts `detail` → `result.ErrorMessage` → `UnprocessableEntity(new { error })` → `err.error?.error` in Angular → `cardState.errorMessage` | Error detail propagated from robin_stocks through all layers | FLOWING |
| `OrderAttempts` table | `Outcome`, `Symbol`, `UserId`, `AttemptedAt` | `ApproveAndExecuteAsync` builds `OrderAttempt` from live execution result + `rec.Symbol` + `userId` parameter | Built from actual execution outcome before DB commit | FLOWING |

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| `/orders/execute` route registered in auth_service | `python3 -c "from main import app; print([r.path for r in app.routes if hasattr(r,'path')])"` | `[..., '/orders/execute', ...]` | PASS |
| Python module imports without error | `python3 -c "from main import app; print('OK')"` | Implicit from route check | PASS |
| EF migration file exists for schema changes | `ls /Users/jmrles/DEV/STOCKR/backend/src/Stockr.Infrastructure/Migrations/ \| grep AddOrderExecution` | `20261124201655_AddOrderExecutionSchema.cs` | PASS |
| All Phase 5 TDD commits exist | `git log --oneline` | `8f39e722` (RED 05-01), `3c78c17a` (GREEN 05-01), `a3771ffd` (RED 05-02), `d20e714e` (GREEN 05-02) confirmed | PASS |
| DependencyInjection registers both new services | `grep -n "PythonOrderService\|OrderAttemptRepository" DependencyInjection.cs` | Lines 48–49 confirmed | PASS |

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|-------------|-------------|-------------|--------|---------|
| ORD-01 | 05-01, 05-02, 05-03 | Market buy order placed via Python auth service | SATISFIED | Full chain: `execute_order` → `rh.orders.order_buy_market` → `PythonOrderService` → `ApproveAndExecuteAsync` → `rec.OrderId` stored → Angular displays orderId |
| ORD-02 | 05-01, 05-02, 05-03 | Tradability preflight with user-visible rejection | SATISFIED | Python 400 → 422 → Angular inline error zone |
| ORD-03 | 05-02, 05-03 | Idempotency guard prevents duplicate orders | SATISFIED | Soft guard (`rec.OrderId != null`), hard guard (`IsConcurrencyToken` + `DbUpdateConcurrencyException`), UI guard (`submitting=true`) |
| ORD-04 | 05-02 | Audit log on every attempt | SATISFIED | `OrderAttempt` written for all 4 outcomes before recommendation save; `OrderAttempts` table in DB |

### Anti-Patterns Found

| File | Line | Pattern | Severity | Impact |
|------|------|---------|----------|--------|
| `auth_service/main.py` | 335 | `SYMBOL_PATTERN` defined after `execute_order` function that references it | Info | No runtime risk — Python resolves module-level names at function call time, not at function definition time. The route is registered and the import check passes. However, the pattern definition at line 335 is below the function at line 119 that uses it; a future developer moving `execute_order` to a separate module could miss this dependency. |

No blockers found. No stub patterns detected. All TODO/FIXME scans clean on modified files.

### Human Verification Required

#### 1. End-to-End Order Placement

**Test:** With the full stack running (backend + Python auth service + Angular frontend, logged into Robinhood), navigate to the Approvals page, run an analysis, and click Approve on a Buy recommendation.
**Expected:** Confirm dialog appears; after clicking Confirm, the card shows "Order placed" with a Robinhood order UUID (e.g., `"rh-xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx"`); the order appears in the Robinhood account's order history.
**Why human:** Requires a live Robinhood session — `rh.orders.order_buy_market` must actually call the Robinhood API. Cannot verify with static analysis or offline tests.

#### 2. Tradability Failure — Inline Error

**Test:** Approve a recommendation for a symbol that is currently non-tradable (position-closing-only or halted trading). Alternatively, temporarily mock the Python service to return 422 with `{ "error": "TSLA is not currently tradable: position_closing_only" }`.
**Expected:** The card shows the rejection reason as an inline error message below the action buttons; the Approve button remains enabled for retry; no order is placed.
**Why human:** Requires either a live non-tradable symbol or manual API mock; UI behavior (card remains actionable) requires visual browser inspection.

#### 3. Double-Click / Concurrent Approve Guard

**Test:** In the browser DevTools, throttle the network to "Slow 3G". Click Approve, then immediately click Confirm. While the spinner is showing, attempt to click Confirm again.
**Expected:** The Confirm button is disabled while `submitting=true`; only one HTTP request is sent; the card shows the order ID on the first response.
**Why human:** Race condition behavior requires real browser interaction with network throttling.

#### 4. Audit Log Inspection

**Test:** After a successful approval and after a deliberately failed approval (non-tradable symbol), query the `OrderAttempts` table in the SQLite database.
**Expected:** Placed row: `Outcome="Placed"`, `OrderId` set, `Symbol`/`UserId`/`AttemptedAt` populated. PreflightFailed row: `Outcome="PreflightFailed"`, `RejectionReason` set, `OrderId` null.
**Why human:** Requires querying the live database after real operations; not testable with static analysis.

### Gaps Summary

No gaps. All 4 success criteria are code-verified as VERIFIED with complete implementation chains from Python order placement through .NET service wiring to Angular UI rendering. The 4 human verification items above are behavioral/integration checks that require the full stack running against the live Robinhood API — they cannot be resolved by further code analysis.

---

_Verified: 2026-11-24T22:00:00Z_
_Verifier: Claude (gsd-verifier)_
