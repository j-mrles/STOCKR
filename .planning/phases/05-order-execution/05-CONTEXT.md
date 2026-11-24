# Phase 5: Order Execution - Context

**Gathered:** 2026-11-24
**Status:** Ready for planning
**Mode:** Auto-generated (autonomous mode, --auto)

<domain>
## Phase Boundary

Phase 5 wires the Phase 4 approve endpoint to actual Robinhood order placement: the Python auth_service gains a POST /orders/execute endpoint that calls robin_stocks, the .NET RecommendationsController calls it on approval, an idempotency guard prevents double-orders, a tradability preflight aborts non-tradable symbols, and every attempt is recorded in an audit log entity regardless of outcome.

</domain>

<decisions>
## Implementation Decisions

### Order Execution Architecture
- Python auth_service gets new POST /orders/execute endpoint (matches existing pattern: .NET calls Python for Robinhood ops)
- Endpoint accepts: symbol, quantity (default 1 fractional share or $1 market), userId
- Uses robin_stocks.orders.order_buy_market(symbol, quantity) — quantity in shares
- Returns: { order_id, status, symbol, quantity, created_at } or error body

### Tradability Preflight
- Call robin_stocks.stocks.get_stock_quote_by_symbol(symbol) + check tradability field before placing order
- If not tradable: return 400 with reason string; .NET surfaces this in the approvals UI inline on the card
- Preflight runs inside POST /orders/execute before any order submission

### Idempotency Guard
- TradeRecommendation gains OrderId (nullable string) column
- In .NET approve handler: if OrderId already set, return 200 with existing OrderId (no second Python call)
- Concurrent requests: use EF Core optimistic concurrency on OrderId field (set null check in UPDATE WHERE)

### Audit Log
- New OrderAttempt EF entity: Id, RecommendationId, UserId, Symbol, Outcome (Placed/PreflightFailed/RobinhoodRejected/Error), OrderId (nullable), RejectionReason (nullable), AttemptedAt
- Written by .NET backend regardless of outcome — Python service returns structured error body
- Repository pattern matching Phase 3/4 (IOrderAttemptRepository)

### Error Surfaces (UI)
- Tradability failure: inline error on the card below action buttons ("AAPL is not currently tradable: {reason}")
- Network/Robinhood error: same inline error zone
- Success: card shows order ID and status changes to "Approved — Order Placed"
- Double-click: button disabled after first click (existing Phase 4 analyzing guard pattern)

### Claude's Discretion
- Order quantity: use 1 share (simplest for MVP; fractional if needed)
- EF migration naming conventions follow AddIndicatorsJson/AddRecommendationStatus pattern

</decisions>

<code_context>
## Existing Code Insights

### Reusable Assets
- auth_service/main.py: FastAPI app with existing pattern for robin_stocks calls (login, portfolio, positions, signals/compute)
- RecommendationsController.cs: existing approve/reject endpoints, GetUserId() helper, SetStatusAsync pattern
- RecommendationRepository.cs: GetByIdAndUserAsync, SaveChangesAsync patterns
- IRecommendationService / IRecommendationRepository interfaces: extend with new methods

### Established Patterns
- Python service: FastAPI + pydantic BaseModel for request/response, robin_stocks for Robinhood API
- .NET: HttpClient to call Python service (see existing signal computation call in RecommendationService)
- Error handling: return structured JSON from Python, .NET checks status and returns 400/500 to Angular
- EF migrations: `dotnet ef migrations add <Name> --project src/Stockr.Infrastructure --startup-project src/Stockr.Api`

### Integration Points
- auth_service/main.py: add POST /orders/execute route
- RecommendationsController.cs: Approve() calls new IPythonOrderService.ExecuteOrderAsync()
- StockrDbContext: add OrderAttempts DbSet, new EF migration
- approvals.component.ts: handle new error/success response shapes from approve endpoint

</code_context>

<specifics>
## Specific Ideas

- robin_stocks STATE.md note: "order_buy_market() parameter signature for fractional shares should be verified" — plan should include a quick verification step or use whole-share quantity to avoid this risk
- Audit log must capture ALL outcomes per ORD-04: no silent failures

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope.

</deferred>
