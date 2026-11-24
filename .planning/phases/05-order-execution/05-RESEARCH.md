# Phase 5: Order Execution - Research

**Researched:** 2026-11-24
**Domain:** robin_stocks order placement, EF Core optimistic concurrency, audit log entity, .NET HttpClient service pattern
**Confidence:** HIGH

## Summary

Phase 5 wires the Phase 4 approve endpoint to actual Robinhood order placement. The Python auth_service gains a `POST /orders/execute` endpoint that calls `robin_stocks.orders.order_buy_market()`, the .NET backend gains a typed `IPythonOrderService` HttpClient that calls it on approval, an idempotency guard on `TradeRecommendation.OrderId` prevents double-orders, a tradability preflight using `get_instruments_by_symbols()` aborts non-tradable symbols, and a new `OrderAttempt` EF entity records every attempt regardless of outcome.

All research questions were answered directly from the installed robin_stocks source (Python venv at `/Users/jmrles/DEV/STOCKR/auth_service/venv/`), the existing .NET codebase, and EF Core documentation. No alternatives are proposed for locked decisions.

**Primary recommendation:** Use `rh.orders.order_buy_market(symbol, quantity)` with `quantity=1` (whole share); check `tradability == "tradable"` from `rh.stocks.get_instruments_by_symbols(symbol, info=None)[0]` for preflight; guard idempotency at the .NET layer by checking `OrderId != null` before calling Python.

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

- Python auth_service gets new `POST /orders/execute` endpoint (matches existing pattern: .NET calls Python for Robinhood ops)
- Endpoint accepts: symbol, quantity (default 1 fractional share or $1 market), userId
- Uses `robin_stocks.orders.order_buy_market(symbol, quantity)` — quantity in shares
- Returns: `{ order_id, status, symbol, quantity, created_at }` or error body
- Tradability preflight: call `robin_stocks.stocks.get_stock_quote_by_symbol(symbol)` + check tradability field before placing order
- If not tradable: return 400 with reason string; .NET surfaces this in the approvals UI inline on the card
- Preflight runs inside `POST /orders/execute` before any order submission
- `TradeRecommendation` gains `OrderId` (nullable string) column
- In .NET approve handler: if `OrderId` already set, return 200 with existing OrderId (no second Python call)
- Concurrent requests: use EF Core optimistic concurrency on `OrderId` field (set null check in UPDATE WHERE)
- New `OrderAttempt` EF entity: `Id, RecommendationId, UserId, Symbol, Outcome (Placed/PreflightFailed/RobinhoodRejected/Error), OrderId (nullable), RejectionReason (nullable), AttemptedAt`
- Written by .NET backend regardless of outcome — Python service returns structured error body
- Repository pattern matching Phase 3/4 (`IOrderAttemptRepository`)
- Tradability failure: inline error on the card below action buttons
- Network/Robinhood error: same inline error zone
- Success: card shows order ID and status changes to "Approved — Order Placed"
- Double-click: button disabled after first click (existing Phase 4 analyzing guard pattern)

### Claude's Discretion

- Order quantity: use 1 share (simplest for MVP; fractional if needed)
- EF migration naming conventions follow `AddIndicatorsJson`/`AddRecommendationStatus` pattern

### Deferred Ideas (OUT OF SCOPE)

None — discussion stayed within phase scope.
</user_constraints>

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| ORD-01 | Approved trades place a market order via robin_stocks through the Python auth service | robin_stocks `order_buy_market()` verified — see Architecture Patterns |
| ORD-02 | Order placement performs a tradability preflight check before submitting | `get_instruments_by_symbols()` returns `tradability` and `tradeable` fields — see Code Examples |
| ORD-03 | Order submission is idempotent — a double-approve is a no-op | EF optimistic concurrency on `OrderId` verified — see Architecture Patterns |
| ORD-04 | Every execution attempt is logged with outcome, symbol, user ID, and timestamp | `OrderAttempt` entity design documented — see Architecture Patterns |
</phase_requirements>

---

## Standard Stack

### Core

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| robin_stocks | installed (pinned in venv) | Robinhood order placement and instrument lookup | Already used in auth_service for portfolio/positions |
| FastAPI + Pydantic | installed | New Python endpoint `POST /orders/execute` | Existing pattern in auth_service/main.py |
| EF Core 9 | project target | `OrderAttempt` entity, `OrderId` column on `TradeRecommendation` | All existing persistence uses EF Core |
| `HttpClient<T>` (typed) | .NET BCL | .NET calls Python order endpoint | Same pattern as `SignalServiceClient` |

### Existing Pattern Reference (do not change)

| Component | File | Pattern to Follow |
|-----------|------|-------------------|
| Python endpoint | `auth_service/main.py` | Pydantic `BaseModel` for request/response, `rh.*` calls, `HTTPException` on errors |
| .NET typed client | `SignalServiceClient.cs` | `HttpClient` injected via DI, `BaseAddress` from config, `PostAsJsonAsync` |
| DI registration | `DependencyInjection.cs` | `services.AddHttpClient<IInterface, Implementation>()` |
| Repository | `RecommendationRepository.cs` | `StockrDbContext` injected, `SaveChangesAsync`, `FirstOrDefaultAsync` |
| DbContext | `StockrDbContext.cs` | `DbSet<T>`, `OnModelCreating` with `ToTable`, `HasKey`, `HasIndex`, `HasMaxLength` |

**Installation:** No new packages needed. All dependencies are already present in both the Python venv and .NET projects.

---

## Architecture Patterns

### Python Service: POST /orders/execute

**What:** New FastAPI route added to `auth_service/main.py`. Follows the same structure as the existing `/signals/compute` endpoint.

**Request model:**
```python
# Source: verified pattern from main.py
class ExecuteOrderRequest(BaseModel):
    symbol: str
    quantity: float = 1.0
    user_id: int

class ExecuteOrderResponse(BaseModel):
    order_id: str
    status: str        # "queued", "confirmed", "filled", "failed", etc.
    symbol: str
    quantity: float
    created_at: str    # ISO string from Robinhood response
```

**Route structure:**
```python
# Source: verified against robin_stocks/orders.py L301 and L751
@app.post("/orders/execute", response_model=ExecuteOrderResponse)
def execute_order(request: ExecuteOrderRequest):
    if not SYMBOL_PATTERN.match(request.symbol.upper()):
        raise HTTPException(status_code=400, detail="invalid symbol format")

    # Preflight: check tradability
    instruments = rh.stocks.get_instruments_by_symbols(request.symbol)
    if not instruments or instruments[0] is None:
        raise HTTPException(status_code=400, detail=f"{request.symbol}: instrument not found")
    instrument = instruments[0]
    tradability = instrument.get("tradability", "")
    tradeable = instrument.get("tradeable", False)
    if tradability != "tradable" or not tradeable:
        rhs = instrument.get("rhs_tradability", tradability)
        raise HTTPException(status_code=400, detail=f"{request.symbol} is not currently tradable: {rhs}")

    # Place order
    result = rh.orders.order_buy_market(request.symbol, request.quantity)
    if result is None:
        raise HTTPException(status_code=502, detail="Robinhood returned no response")

    return ExecuteOrderResponse(
        order_id=result.get("id", ""),
        status=result.get("state", "unknown"),
        symbol=result.get("symbol", request.symbol),
        quantity=float(result.get("quantity", request.quantity)),
        created_at=result.get("created_at", ""),
    )
```

**Critical finding — tradability fields:** `get_instruments_by_symbols()` returns `tradability` (string: `"tradable"` or `"untradable"`), `tradeable` (bool), `rhs_tradability` (string, more specific), and `fractional_tradability`. The CONTEXT.md says to call `get_stock_quote_by_symbol()` for the preflight, but that function only returns quote data (ask/bid/last_trade_price, `trading_halted`) — it does NOT return a `tradability` field. `get_instruments_by_symbols()` is the correct function for tradability. [VERIFIED: robin_stocks/robinhood/stocks.py L105-L140, L621-L649]

### .NET: IPythonOrderService Typed Client

**What:** New typed `HttpClient` service, registered in `DependencyInjection.cs`, called by `RecommendationsController.Approve()`.

```csharp
// Source: verified pattern from SignalServiceClient.cs
public interface IPythonOrderService
{
    Task<OrderExecutionResult> ExecuteOrderAsync(string symbol, decimal quantity, int userId, CancellationToken ct);
}

public sealed class PythonOrderService : IPythonOrderService
{
    private readonly HttpClient _httpClient;

    public PythonOrderService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        var baseUrl = configuration["SignalService:BaseUrl"]
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000";
        _httpClient.BaseAddress = new Uri(baseUrl);
    }

    public async Task<OrderExecutionResult> ExecuteOrderAsync(
        string symbol, decimal quantity, int userId, CancellationToken ct)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "/orders/execute",
            new { symbol, quantity, user_id = userId },
            ct);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadFromJsonAsync<PythonErrorBody>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, ct);
            return OrderExecutionResult.Failure(body?.Detail ?? "Unknown error", response.StatusCode);
        }

        var result = await response.Content.ReadFromJsonAsync<OrderExecutionResult>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, ct);
        return result ?? throw new InvalidOperationException("Order service returned null.");
    }
}
```

**DI registration (in DependencyInjection.cs):**
```csharp
// Source: verified pattern from DependencyInjection.cs L41
services.AddHttpClient<IPythonOrderService, PythonOrderService>();
```

### .NET: Idempotency Guard + Approve Flow

**What:** `RecommendationsController.Approve()` is extended to: check idempotency, call Python, write audit log.

```csharp
// Source: verified SetStatusAsync pattern from RecommendationService.cs L144
[HttpPost("{id}/approve")]
public async Task<IActionResult> Approve(int id, CancellationToken ct)
{
    var userId = GetUserId();
    if (userId == 0) return Unauthorized();

    var result = await _recommendationService.ApproveAndExecuteAsync(id, userId, ct);
    return result switch
    {
        { AlreadyExecuted: true } => Ok(new { orderId = result.OrderId }),
        { Success: true }         => Accepted(new { orderId = result.OrderId }),
        { NotFound: true }        => NotFound(),
        _                         => StatusCode(422, new { error = result.ErrorMessage }),
    };
}
```

**Key flow in `RecommendationService.ApproveAndExecuteAsync()`:**

1. `GetByIdAndUserAsync(id, userId)` — returns null = 404
2. If `rec.Status != "Active"` — return early (re-approve guard, same as Phase 4)
3. If `rec.OrderId != null` — return `AlreadyExecuted = true` with existing `OrderId` (idempotency, no Python call)
4. Call `IPythonOrderService.ExecuteOrderAsync()`
5. Write `OrderAttempt` record regardless of outcome
6. On success: set `rec.OrderId`, `rec.Status = "Approved"`, `SaveChangesAsync()`

**EF Core Optimistic Concurrency on OrderId:**

The CONTEXT.md decision is to use "set null check in UPDATE WHERE" for concurrent requests. EF Core's `[ConcurrencyCheck]` attribute is the standard way to implement this — it adds the original value to the WHERE clause of the UPDATE statement, causing a `DbUpdateConcurrencyException` if another request already set the field.

```csharp
// Source: verified EF Core pattern — applied to TradeRecommendation.cs
using System.ComponentModel.DataAnnotations;

public class TradeRecommendation
{
    // ... existing properties ...
    public string? OrderId { get; set; }

    [ConcurrencyCheck]
    public string? OrderIdConcurrencyToken => OrderId;  // OR use RowVersion
}
```

**Simpler alternative (recommended):** EF Core's `IsConcurrencyToken()` in fluent config, or simply handle `DbUpdateConcurrencyException` in `SaveChangesAsync()` — if thrown, re-read the record (OrderId was already set by another request) and return idempotent response. This avoids a dedicated token column. [ASSUMED — specific EF concurrency token approach for this exact pattern needs selection; both are valid]

### OrderAttempt Entity

```csharp
// Source: verified pattern matches existing domain entity style (TradeRecommendation.cs)
namespace Stockr.Domain.Trading;

public class OrderAttempt
{
    public int Id { get; set; }
    public int RecommendationId { get; set; }
    public int UserId { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;  // Placed/PreflightFailed/RobinhoodRejected/Error
    public string? OrderId { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime AttemptedAt { get; set; }
}
```

**DbContext addition:**
```csharp
// In StockrDbContext.cs — add to DbSet list and OnModelCreating
public DbSet<OrderAttempt> OrderAttempts { get; set; }

// In OnModelCreating:
modelBuilder.Entity<OrderAttempt>(entity =>
{
    entity.ToTable("OrderAttempts");
    entity.HasKey(e => e.Id);
    entity.HasIndex(e => e.RecommendationId);
    entity.HasIndex(e => new { e.UserId, e.AttemptedAt });
    entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
    entity.Property(e => e.Outcome).IsRequired().HasMaxLength(30);
});
```

**EF migration command (from CONTEXT.md):**
```bash
dotnet ef migrations add AddOrderExecutionSchema \
  --project src/Stockr.Infrastructure \
  --startup-project src/Stockr.Api
```

### Robin Stocks Session Management

The auth_service uses `store_session=True` on login, which persists the session to disk. All subsequent `rh.*` calls use the stored session automatically — there is no per-request token threading. The existing `/orders/execute` endpoint will work as long as `rh.login()` was called at least once (it has been, since `/auth/portfolio` and `/auth/positions` already work this way). [VERIFIED: auth_service/main.py L118-L121, pattern confirmed by existing portfolio/positions endpoints that make rh calls without re-authenticating]

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Tradability check | Custom Robinhood API call | `rh.stocks.get_instruments_by_symbols()` | Returns `tradability`, `tradeable`, `rhs_tradability` in one call |
| Order placement | Direct HTTP to Robinhood | `rh.orders.order_buy_market()` | Handles account URL lookup, instrument URL resolution, price fetch, payload construction |
| Concurrency guard | Application-level mutex or Redis lock | EF Core `[ConcurrencyCheck]` + `DbUpdateConcurrencyException` catch | Database-level guarantee; no distributed state needed |
| Audit log write | Inline in controller | Repository via `IOrderAttemptRepository` | Matches Phase 3/4 pattern; testable via unit tests |

---

## Common Pitfalls

### Pitfall 1: Using get_stock_quote_by_symbol() for Tradability

**What goes wrong:** `rh.stocks.get_stock_quote_by_symbol()` returns quote data (`ask_price`, `bid_price`, `trading_halted`) but does NOT include a `tradability` field. Code checking `quote.get("tradability")` will always get `None`.

**Why it happens:** The CONTEXT.md mentions this function by name for the preflight check, but it returns instrument data only via `get_stock_quote_by_id -> get_instrument_by_url`, not tradability.

**How to avoid:** Use `rh.stocks.get_instruments_by_symbols(symbol)` instead — it returns `tradability`, `tradeable`, `rhs_tradability`, and `fractional_tradability`. [VERIFIED: robin_stocks/robinhood/stocks.py L105-L140, L621-L649]

**Warning signs:** Preflight always passes even for halted symbols.

### Pitfall 2: order_buy_market() Returns None on Failure

**What goes wrong:** `rh.orders.order_buy_market()` returns `None` if the symbol string is invalid (raises `AttributeError` internally, caught, returns `None`) or if Robinhood rejects the order. The Python endpoint must check for `None` explicitly.

**Why it happens:** The `order()` function at L776-L780 catches `AttributeError` and returns `None` rather than raising. [VERIFIED: robin_stocks/orders.py L776-L780]

**How to avoid:** `if result is None: raise HTTPException(status_code=502, ...)` immediately after the order call.

### Pitfall 3: order() Result Dictionary Key is "id" not "order_id"

**What goes wrong:** Code that reads `result.get("order_id")` gets `None`. The Robinhood API response dict key is `"id"`.

**Why it happens:** Convention mismatch — the Python function signature and docs say "order id" but the dict key is `"id"`. [VERIFIED: robin_stocks/orders.py L808-L826 — payload uses `'ref_id'`, response dict from Robinhood uses `'id'`]

**How to avoid:** Use `result.get("id", "")` when extracting the order ID.

### Pitfall 4: Double Migration for OrderId on TradeRecommendation

**What goes wrong:** Two separate migrations are created — one for `OrderAttempts` table and one for `OrderId` column — but they conflict or run out of order.

**How to avoid:** Create a single migration `AddOrderExecutionSchema` that adds both the `OrderId` nullable column to `TradeRecommendations` AND the new `OrderAttempts` table.

### Pitfall 5: Robin Stocks @login_required Decorator

**What goes wrong:** `order_buy_market()` is decorated with `@helper.login_required` (L300) — if the session has expired or was never established, it raises an exception rather than returning `None`.

**Why it happens:** `store_session=True` on login persists the token to `~/.tokens/` or the working directory, but the token can expire (Robinhood tokens expire after ~24h by default).

**How to avoid:** Wrap the order call in a try/except and return a 503 or 401 with a clear message: "Robinhood session expired — reconnect in Settings." This is the same error handling already used for portfolio/positions endpoints. [VERIFIED: auth_service/main.py L147-L163 — login endpoint catches all exceptions]

---

## Code Examples

### Full Python Endpoint Pattern

```python
# Source: verified against main.py structure + robin_stocks/orders.py L301 + stocks.py L105
import robin_stocks.robinhood as rh
from fastapi import HTTPException
from pydantic import BaseModel

class ExecuteOrderRequest(BaseModel):
    symbol: str
    quantity: float = 1.0
    user_id: int

class ExecuteOrderResponse(BaseModel):
    order_id: str
    status: str
    symbol: str
    quantity: float
    created_at: str

@app.post("/orders/execute", response_model=ExecuteOrderResponse)
def execute_order(request: ExecuteOrderRequest):
    sym = request.symbol.upper().strip()
    if not SYMBOL_PATTERN.match(sym):
        raise HTTPException(status_code=400, detail=f"invalid symbol format: {sym}")

    # Preflight — tradability check
    try:
        instruments = rh.stocks.get_instruments_by_symbols(sym)
    except Exception as e:
        logger.error("Instrument lookup failed for %s: %s", sym, e)
        raise HTTPException(status_code=502, detail="instrument lookup failed")

    if not instruments or instruments[0] is None:
        raise HTTPException(status_code=400, detail=f"{sym}: instrument not found")

    inst = instruments[0]
    tradability = inst.get("tradability", "")
    tradeable = inst.get("tradeable", False)
    if tradability != "tradable" or not tradeable:
        reason = inst.get("rhs_tradability", tradability) or "not tradable"
        raise HTTPException(status_code=400, detail=f"{sym} is not currently tradable: {reason}")

    # Place order
    try:
        result = rh.orders.order_buy_market(sym, request.quantity)
    except Exception as e:
        logger.error("Order placement failed for %s: %s", sym, e)
        raise HTTPException(status_code=502, detail="order placement failed")

    if result is None:
        raise HTTPException(status_code=502, detail=f"Robinhood returned no response for {sym}")

    return ExecuteOrderResponse(
        order_id=result.get("id", ""),
        status=result.get("state", "unknown"),
        symbol=result.get("symbol", sym),
        quantity=float(result.get("quantity") or request.quantity),
        created_at=result.get("created_at", ""),
    )
```

### .NET Approve Handler Extension

```csharp
// Source: verified pattern from RecommendationsController.cs L86-L95 + RecommendationService.cs L144-L158
[HttpPost("{id}/approve")]
public async Task<IActionResult> Approve(int id, CancellationToken ct)
{
    var userId = GetUserId();
    if (userId == 0) return Unauthorized();

    var result = await _recommendationService.ApproveAndExecuteAsync(id, userId, ct);

    if (result.NotFound) return NotFound();
    if (result.AlreadyExecuted) return Ok(new { orderId = result.OrderId, idempotent = true });
    if (result.Success) return Accepted(new { orderId = result.OrderId });
    return UnprocessableEntity(new { error = result.ErrorMessage });
}
```

### EF Optimistic Concurrency for OrderId

```csharp
// Source: EF Core docs pattern — applied to TradeRecommendation
// In OnModelCreating, fluent config:
entity.Property(e => e.OrderId).IsConcurrencyToken();

// In ApproveAndExecuteAsync, after getting the record:
rec.OrderId = orderId;
try
{
    await _repository.SaveChangesAsync(ct);
}
catch (DbUpdateConcurrencyException)
{
    // Another request set OrderId first — re-read and return idempotent response
    await _dbContext.Entry(rec).ReloadAsync(ct);
    return ApproveResult.AlreadyExecuted(rec.OrderId!);
}
```

---

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | EF Core concurrency approach: `IsConcurrencyToken()` on `OrderId` column is the right choice (vs. a separate RowVersion column) | Architecture Patterns — Idempotency Guard | RowVersion is safer for SQLite-based setups; if SQLite doesn't support row versioning well, need fallback |
| A2 | Robin stocks session persisted from previous login is still valid when order is placed | Architecture Patterns — Session Management | If session is expired, all order calls fail with @login_required exception — needs 401 error surfacing |

---

## Open Questions

1. **Which database engine is in use (SQLite vs PostgreSQL)?**
   - What we know: EF Core is configured via `StockrDbContext`, migrations exist and run successfully
   - What's unclear: `IsConcurrencyToken()` behavior differs between SQLite (uses column value) and PostgreSQL (can use RowVersion)
   - Recommendation: Use `IsConcurrencyToken()` on the `OrderId` column — this works with both engines by embedding the original value in the WHERE clause

2. **Does the Python service need userId to load a user-specific Robinhood session?**
   - What we know: `store_session=True` stores ONE session to disk; there is no per-user session management
   - What's unclear: If STOCKR is multi-user, `user_id` passed to `/orders/execute` currently has no effect on which Robinhood account is used
   - Recommendation: Accept `user_id` in the request model for future use; for v1.0 single-account assumption this is a no-op; add a comment in the code

---

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| Python 3.14 venv | auth_service runtime | confirmed | 3.14 | — |
| robin_stocks | order_buy_market, get_instruments_by_symbols | confirmed (venv) | installed | — |
| .NET SDK | backend build + EF migrations | confirmed (project builds) | net10.0 target | — |
| dotnet-ef | EF migrations | assumed present (Phase 4 ran migrations) | — | `dotnet tool install --global dotnet-ef` |

---

## Validation Architecture

### Test Framework

| Property | Value |
|----------|-------|
| Framework | xUnit (existing, all Phase 3/4 tests use it) |
| Config file | `backend/tests/Stockr.Tests/Stockr.Tests.csproj` |
| Quick run command | `dotnet test --filter "Category=Phase5" --no-build` |
| Full suite command | `dotnet test` |

### Phase Requirements to Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| ORD-01 | `ApproveAndExecuteAsync` calls `IPythonOrderService.ExecuteOrderAsync` on a Buy recommendation | unit | `dotnet test --filter "Category=Phase5"` | Wave 0 |
| ORD-02 | `POST /orders/execute` returns 400 when `tradability != "tradable"` | unit (Python) + unit (.NET) | `dotnet test --filter "Category=Phase5"` / `pytest auth_service/` | Wave 0 |
| ORD-03 | Second approve call returns existing `OrderId` without calling Python | unit | `dotnet test --filter "Category=Phase5"` | Wave 0 |
| ORD-04 | `OrderAttempt` row is written for Placed, PreflightFailed, RobinhoodRejected, and Error outcomes | unit | `dotnet test --filter "Category=Phase5"` | Wave 0 |

### Sampling Rate

- **Per task commit:** `dotnet test --filter "Category=Phase5" --no-build`
- **Per wave merge:** `dotnet test`
- **Phase gate:** Full suite green before `/gsd-verify-work`

### Wave 0 Gaps

- [ ] `backend/tests/Stockr.Tests/Infrastructure/OrderAttemptRepositoryTests.cs` — covers ORD-04
- [ ] `backend/tests/Stockr.Tests/Api/RecommendationsApproveOrderTests.cs` — covers ORD-01, ORD-02, ORD-03
- [ ] `auth_service/tests/test_orders.py` — covers Python preflight + order placement (ORD-01, ORD-02)

---

## Security Domain

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | yes | JWT bearer on `[Authorize]`; Python endpoint called only by .NET backend (not public) |
| V4 Access Control | yes | `GetByIdAndUserAsync` enforces `UserId == authenticatedUserId` before order placement |
| V5 Input Validation | yes | Symbol validated against `SYMBOL_PATTERN` in Python; quantity bounded in .NET |
| V6 Cryptography | no | No new secrets introduced |

### Known Threat Patterns

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| IDOR on approve endpoint | Elevation of Privilege | `GetByIdAndUserAsync(id, userId)` — returns 404 for wrong-user (Phase 4 pattern preserved) |
| Double-submit / race condition | Repudiation | EF `IsConcurrencyToken()` on `OrderId`; `DbUpdateConcurrencyException` caught and returns idempotent response |
| Symbol injection via order endpoint | Tampering | `SYMBOL_PATTERN = re.compile(r"^[A-Z]{1,10}$")` validated in Python before any Robinhood call |
| Order placed without auth session | Repudiation | `@helper.login_required` decorator on `order_buy_market`; Python catches exception and returns 503 |
| Audit gap (silent failure) | Repudiation | `OrderAttempt` written in finally-equivalent logic regardless of Python response outcome |

---

## Sources

### Primary (HIGH confidence)

- `auth_service/venv/lib/python3.14/site-packages/robin_stocks/orders.py` — `order_buy_market()` signature (L301), `order()` return dict (L808-L826), `@login_required` decorator (L300)
- `auth_service/venv/lib/python3.14/site-packages/robin_stocks/robinhood/stocks.py` — `get_instruments_by_symbols()` tradability fields (L105-L140), `get_stock_quote_by_symbol()` fields (L621-L649)
- `auth_service/main.py` — Python service structure, session management pattern, `SYMBOL_PATTERN`
- `backend/src/Stockr.Infrastructure/Recommendations/SignalServiceClient.cs` — HttpClient typed client pattern
- `backend/src/Stockr.Infrastructure/DependencyInjection.cs` — `AddHttpClient<I,T>()` registration pattern
- `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs` — DbContext structure, `OnModelCreating` conventions
- `backend/src/Stockr.Domain/Trading/TradeRecommendation.cs` — domain entity property style
- `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs` — repository pattern

### Secondary (MEDIUM confidence)

- EF Core documentation — `IsConcurrencyToken()` fluent configuration, `DbUpdateConcurrencyException` handling

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — all libraries already installed and in use
- Architecture: HIGH — patterns verified directly from installed source and existing codebase
- Pitfalls: HIGH — robin_stocks findings verified against installed source; EF concurrency is MEDIUM (approach selection)
- robin_stocks return value: HIGH — verified `order()` function at L751-L826

**Research date:** 2026-11-24
**Valid until:** 2026-12-24 (stable — robin_stocks version is pinned in venv, .NET patterns are stable)
