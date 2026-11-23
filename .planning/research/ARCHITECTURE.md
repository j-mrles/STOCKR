# Architecture: Trading Signal Pipeline

**Project:** STOCKR — v1.0 AI Trading Intelligence milestone
**Researched:** 2026-11-23
**Confidence:** HIGH — based on direct codebase inspection

---

## Data Flow

```
TRIGGER
  ├── Scheduler (daily, pre-market ~8am ET) OR
  └── Manual "Analyze now" button (Angular → .NET backend)
        │
        ▼
SIGNAL COMPUTATION (Python auth_service)
  POST /signals/compute  ←  watchlist symbols from .NET backend
  │
  ├── MarketStack API — OHLCV price history (via .NET backend proxy)
  ├── TheNewsAPI — per-ticker news articles (via .NET backend proxy)
  └── robin_stocks — real-time price/quote data (already authenticated)
  │
  Computes per symbol:
  ├── RSI (14-period)
  ├── MACD (12/26/9)
  ├── Bollinger Bands (20-period)
  ├── SMA 20 / SMA 50
  ├── Volume anomaly score (z-score vs 20d avg)
  ├── Price momentum (5d, 20d)
  └── News sentiment score (title+description keyword analysis)
        │
        ▼ JSON payload: { symbol, signals: {...}, computed_at }
        │
SIGNAL RECEIPT + PERSISTENCE (.NET backend)
  POST /api/signals/ingest  (new endpoint, internal call from Python service)
  │
  ├── Validates payload (schema + per-user scope)
  ├── Persists to StockSignals table (new EF entity)
  └── Triggers Gemini reasoning per symbol (or batch per user)
        │
        ▼
GEMINI REASONING (.NET backend — Semantic Kernel, existing infra)
  For each watchlist symbol:
  │
  TradingAnalysisService.AnalyzeSignalAsync(signal, userContext)
  │
  ├── Builds structured prompt from signal payload
  ├── Calls Gemini 2.5 Flash with JSON schema enforcement
  │   Output schema: { action: "Buy|Hold|Sell", confidence: 0-1,
  │                    reasoning: string, price_target: float|null,
  │                    risk_level: "Low|Medium|High" }
  └── Returns strongly-typed AnalysisResult
        │
        ▼
RECOMMENDATION PERSISTENCE (.NET backend)
  │
  ├── Saves to TradeRecommendations table (new EF entity, per user per symbol)
  ├── Status: "Pending" (default on creation)
  └── Links to StockSignal record (FK)
        │
        ▼
RECOMMENDATION SURFACE (Angular → .NET backend API)
  GET /api/recommendations  → list of pending recommendations per user
  │
  Angular ApprovalDashboard:
  ├── Shows symbol, action, confidence, Gemini reasoning, risk level
  ├── Shows underlying signals (RSI, MACD, etc.) expandable detail
  └── Approve / Reject buttons per card
        │
        ▼
USER DECISION (Angular)
  │
  ├── REJECT: POST /api/recommendations/{id}/reject
  │          Status → "Rejected"; no order placed
  │
  └── APPROVE: POST /api/recommendations/{id}/approve
              │
              ▼
ORDER EXECUTION (.NET backend → Python auth_service)
  POST /orders/place  (new Python endpoint)
  │
  ├── .NET backend passes: symbol, side (buy/sell), quantity, type (market/limit)
  ├── Python auth_service calls robin_stocks.orders.order_buy_market() or order_sell_market()
  ├── Returns: Robinhood order_id, status, filled_at
  └── .NET backend records execution in TradeRecommendations (status → "Executed")
        │
        ▼
CONFIRMATION
  Angular receives success/failure, shows result to user
  TradingDailyLog updated via existing RecordTradeAsync()
```

---

## Component Placement

### Python auth_service — ML signal computation + order execution

**Rationale:** Python owns robin_stocks (required for order placement). It is already the Robinhood integration boundary. `pandas-ta` and `textblob`/`vaderSentiment` are Python-native libraries with no .NET equivalents of comparable maturity. Adding signal computation here keeps all Robinhood and quant logic co-located, avoids duplicating data fetching, and means Python never needs to call .NET for market data it already has access to.

**New responsibilities added to auth_service:**
- `POST /signals/compute` — accept list of symbols, return computed signals payload
- `POST /orders/place` — accept order params, call robin_stocks, return order result
- Scheduler hook: either an internal APScheduler job or a triggered endpoint called by .NET

**What stays out of Python:** recommendation persistence, user management, approval state, Gemini calls. Python is a computation + Robinhood execution layer only. It holds no persistent state.

### .NET Backend — orchestration, reasoning, persistence, approval lifecycle

**Rationale:** .NET already owns SQLite (EF Core), JWT auth, user scoping, and Semantic Kernel + Gemini. All new persistent state (signals, recommendations, executions) belongs here because SQLite migrations, user-scoped queries, and the CQRS pattern are already established. The scheduler trigger that initiates the pipeline is also cleanest here — it can read the watchlist from the DB and call Python directly.

**New responsibilities:**
- Trigger pipeline (via `IHostedService` background scheduler)
- Call Python `/signals/compute` with watchlist symbols
- Persist received signals to `StockSignals` table
- Call Gemini via Semantic Kernel to reason over signals (new `TradingAnalysisService`)
- Persist recommendations to `TradeRecommendations` table
- Expose `/api/recommendations` endpoints (list, approve, reject)
- On approval, call Python `/orders/place` and record execution

### Angular Frontend — approval dashboard only (new page)

**What stays:** Existing pages untouched for this milestone.

**New:** An `ApprovalsComponent` at `/approvals` route — polling or one-shot fetch of pending recommendations, approve/reject interaction, signal detail expansion. Add nav link in `AppComponent`. New `RecommendationsService` in `core/`.

---

## New Components

### Python auth_service additions

| File | Purpose |
|------|---------|
| `auth_service/signals.py` | Signal computation module: pandas-ta indicators, news sentiment, volume anomaly |
| `auth_service/orders.py` | Order execution module: robin_stocks order placement wrappers |
| `auth_service/scheduler.py` | APScheduler setup (optional — .NET may own trigger instead) |

New FastAPI endpoints added to `auth_service/main.py`:
- `POST /signals/compute` — body: `{ symbols: ["AAPL", ...], user_id: int }`
- `POST /orders/place` — body: `{ symbol, side, quantity, order_type, limit_price? }`

New Python dependencies (`auth_service/requirements.txt`):
- `pandas` — time series data manipulation
- `pandas-ta` — technical analysis indicators (RSI, MACD, Bollinger Bands)
- `vaderSentiment` — news sentiment scoring (rule-based, no model download needed)
- `APScheduler` — if Python owns the schedule trigger (alternative: skip this, .NET calls on a timer)
- `httpx` — async HTTP for MarketStack/TheNewsAPI calls from Python (optional — may proxy through .NET)

### .NET Backend additions

**Domain layer** (`backend/src/Stockr.Domain/`):
| File | Purpose |
|------|---------|
| `Signals/StockSignal.cs` | Entity: Id, UserId, Symbol, SignalJson, ComputedAt |
| `Recommendations/TradeRecommendation.cs` | Entity: Id, UserId, Symbol, Action (enum Buy/Hold/Sell), Confidence, Reasoning, RiskLevel, Status (enum Pending/Approved/Rejected/Executed), SignalId (FK), CreatedAt, ActedAt |

**Application layer** (`backend/src/Stockr.Application/`):
| File | Purpose |
|------|---------|
| `Signals/Abstractions/ISignalRepository.cs` | Interface: Save, GetLatestBySymbol |
| `Recommendations/Abstractions/IRecommendationRepository.cs` | Interface: Save, GetPending, UpdateStatus |
| `Recommendations/Abstractions/ISignalComputationService.cs` | Interface: ComputeSignalsAsync(symbols, userId) |
| `Recommendations/Abstractions/IOrderExecutionService.cs` | Interface: PlaceOrderAsync(params) |
| `Recommendations/GenerateRecommendations/GenerateRecommendationsCommand.cs` | Command: triggered by scheduler or manual |
| `Recommendations/GenerateRecommendations/GenerateRecommendationsCommandHandler.cs` | Orchestrates: get watchlist → call Python → persist signals → call Gemini → persist recommendations |
| `Recommendations/ApproveRecommendation/ApproveRecommendationCommand.cs` + handler | Validates, calls order execution, records result |
| `Recommendations/RejectRecommendation/RejectRecommendationCommand.cs` + handler | Updates status to Rejected |
| `Recommendations/GetPendingRecommendations/GetPendingRecommendationsQuery.cs` + handler | Returns pending list for dashboard |

**Infrastructure layer** (`backend/src/Stockr.Infrastructure/`):
| File | Purpose |
|------|---------|
| `Persistence/SignalRepository.cs` | EF Core implementation of ISignalRepository |
| `Persistence/RecommendationRepository.cs` | EF Core implementation of IRecommendationRepository |
| `Signals/PythonSignalComputationService.cs` | HTTP client calling auth_service `/signals/compute` |
| `Orders/PythonOrderExecutionService.cs` | HTTP client calling auth_service `/orders/place` |
| `Agent/TradingAnalysisService.cs` | Gemini reasoning via Semantic Kernel — structured output for signal → recommendation |
| `Scheduling/AnalysisSchedulerService.cs` | `IHostedService` running pre-market daily trigger |

**API layer** (`backend/src/Stockr.Api/Controllers/`):
| File | Purpose |
|------|---------|
| `RecommendationsController.cs` | GET pending, POST approve/{id}, POST reject/{id}, POST trigger |

**DB migrations:**
- `AddStockSignals` — creates StockSignals table
- `AddTradeRecommendations` — creates TradeRecommendations table

### Angular Frontend additions

| File | Purpose |
|------|---------|
| `frontend/src/app/core/recommendations/recommendations.service.ts` | HTTP calls to RecommendationsController |
| `frontend/src/app/pages/approvals/approvals.component.ts` | Approval dashboard page component |
| `frontend/src/app/pages/approvals/approvals.component.html` | Card-per-recommendation UI with signal detail expansion |
| Route added to `frontend/src/app/app.routes.ts` | `/approvals` path, protected by authGuard |
| Nav link added to `frontend/src/app/app.component.ts` | "Approvals" with pending badge count |

---

## Modified Existing Components

### `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs`
**Current problem:** Hardcodes `UserId == "default"` in the daily log query (line 35). The new pipeline will be per-user. Must use actual `userId` parameter from `RecordTradeAsync` consistently in `ValidateTradeAsync` as well.

**Change:** Replace the `"default"` literal with the `userId` parameter. Also update the method signature to accept `userId` for validation, not just for recording.

### `backend/src/Stockr.Domain/Agent/TradingDailyLog.cs`
**Current state:** `UserId` defaults to `"default"` string. No breaking change needed — the column is already a `string`. Existing behavior continues for chat-based trades; new approval flow uses correct user ID.

**Change:** Default value should be removed (new code should always pass a real userId).

### `backend/src/Stockr.Api/Controllers/AgentController.cs` — `ExecuteTrade` method
**Current state:** TODO comment at line 76; logs but does not place orders. The hardcoded watchlist symbols at line 65 (`"NVDA", "TSLA", ...`) bypass the actual user watchlist.

**Change:** Route actual order execution through the new approval pipeline. `ExecuteTrade` can be retained for the chat-initiated trade proposal path, but it should create a `TradeRecommendation` with `Pending` status rather than attempting direct execution. The approval dashboard then handles execution.

### `backend/src/Stockr.Infrastructure/Agent/TradingAgentService.cs`
**Current state:** `GetSuggestionsAsync` constructs its own ad-hoc suggestions from portfolio data. These overlap with the new structured recommendation pipeline.

**Change (deferred or coordinate):** `GetSuggestionsAsync` can remain for the chat interface. The new batch pipeline is separate. Eventually they may merge, but for this milestone keep them independent to avoid breaking the existing chat feature.

### `auth_service/main.py`
**Change:** Add the two new route registrations (`/signals/compute`, `/orders/place`) by importing from the new module files. No structural change to existing endpoints.

### `auth_service/requirements.txt`
**Change:** Add `pandas`, `pandas-ta`, `vaderSentiment`, `httpx` (or `requests` if already present).

---

## Suggested Build Order

### Phase 1 — Signal Computation (Python)
Build and validate the ML layer in isolation before connecting anything.

- Add `pandas-ta` + `vaderSentiment` to `auth_service/requirements.txt`
- Implement `auth_service/signals.py`: indicator computation functions, sentiment scoring
- Add `POST /signals/compute` endpoint to `auth_service/main.py`
- Test manually: call the endpoint with a few symbols, verify signal JSON shape
- Deploy Python service with new deps

**Rationale:** This is the data foundation everything else consumes. If signal computation is broken or slow, the rest of the pipeline will not work. Isolating it first lets you iterate on indicator logic before wiring up .NET.

### Phase 2 — Signal Storage + Gemini Reasoning (.NET)
Add the new entities, wire up the HTTP client to call Python, and implement the Gemini analysis step.

- Add `StockSignal` and `TradeRecommendation` domain entities
- Run EF Core migrations
- Implement `PythonSignalComputationService` (HTTP client)
- Implement `TradingAnalysisService` (Gemini structured output via Semantic Kernel)
- Implement `GenerateRecommendationsCommandHandler` (orchestrates: watchlist → Python → signals → Gemini → recommendations)
- Fix `TradingGuardrails` `UserId == "default"` bug
- Implement `RecommendationsController` (GET pending endpoint only — no approval execution yet)
- Write unit tests for handler and analysis service

**Rationale:** This builds the full trigger-to-recommendation path. Approval and execution are deferred so the pipeline can be validated end-to-end (recommendations appear in DB) before adding the irreversible order placement path.

### Phase 3 — Approval Dashboard (Angular)
Build the UI before connecting order execution so it can be tested with fake/pending data.

- Implement `RecommendationsService` in Angular
- Implement `ApprovalsComponent` with signal detail expansion
- Add route `/approvals` and nav link
- Wire approve/reject buttons to backend endpoints (approve initially returns a stub 200 — not yet executing orders)

**Rationale:** Separating UI from order execution lets the full approval UX be validated without risk. If the UI is wrong, you discover it before any trades are placed.

### Phase 4 — Order Execution (Python + .NET connection)
Implement the last and most consequential step.

- Implement `auth_service/orders.py` with robin_stocks buy/sell wrappers
- Add `POST /orders/place` to `auth_service/main.py`
- Implement `PythonOrderExecutionService` in .NET
- Implement `ApproveRecommendationCommandHandler` (calls execution, updates status)
- Fix `ExecuteTrade` in `AgentController` to create `Pending` recommendation instead of stub logging
- End-to-end test: trigger analysis → approve → verify Robinhood order placed

**Rationale:** Order execution is irreversible. Build it last, after the pipeline and UI are confirmed correct. Keeps real money safe during development.

### Phase 5 — Scheduler + Manual Trigger
Add the automated daily trigger and the "Analyze now" button.

- Implement `AnalysisSchedulerService` as `IHostedService` with cron-style 8am ET trigger
- Add `POST /api/recommendations/trigger` endpoint (manual, requires auth)
- Wire Angular "Analyze now" button to the trigger endpoint
- Add status indicator (loading state while analysis runs)

**Rationale:** Schedule last because it requires the full pipeline to work correctly. Running broken analysis on a schedule wastes API quota and could generate bad recommendations. The manual trigger validates everything first.

---

## Integration Points Between Services

| Caller | Callee | Endpoint | Auth |
|--------|--------|----------|------|
| .NET backend | Python auth_service | `POST /signals/compute` | Internal shared secret (`INTERNAL_API_KEY` env var) |
| .NET backend | Python auth_service | `POST /orders/place` | Internal shared secret |
| Angular | .NET backend | `GET /api/recommendations` | JWT Bearer |
| Angular | .NET backend | `POST /api/recommendations/{id}/approve` | JWT Bearer |
| Angular | .NET backend | `POST /api/recommendations/{id}/reject` | JWT Bearer |
| Angular | .NET backend | `POST /api/recommendations/trigger` | JWT Bearer |

**Service communication pattern:** .NET calls Python synchronously (HTTP, `HttpClient`). The signal computation step may take 5-30 seconds per symbol batch depending on number of symbols and API latency. The `GenerateRecommendationsCommandHandler` should run as a background job (fire-and-forget from the trigger endpoint returning 202 Accepted) so the HTTP request doesn't time out. Angular polls or refetches after the trigger completes.

---

## Data Model Sketch

### StockSignal (new)
```
Id          int PK
UserId      int (FK → Users)
Symbol      string (max 10)
SignalJson  string (JSON blob: { rsi, macd, bollinger, sma20, sma50, volumeZScore, momentum5d, momentum20d, sentimentScore })
ComputedAt  DateTime
```
Index: `(UserId, Symbol, ComputedAt)` — for fetching latest signal per symbol per user.

### TradeRecommendation (new)
```
Id          int PK
UserId      int (FK → Users)
Symbol      string (max 10)
Action      string enum ("Buy" | "Hold" | "Sell")
Confidence  double (0.0 - 1.0)
Reasoning   string (Gemini explanation text)
RiskLevel   string enum ("Low" | "Medium" | "High")
Status      string enum ("Pending" | "Approved" | "Rejected" | "Executed" | "Failed")
SignalId    int (FK → StockSignals, nullable)
CreatedAt   DateTime
ActedAt     DateTime (nullable — when approved/rejected/executed)
OrderId     string (nullable — Robinhood order ID after execution)
```
Index: `(UserId, Status)` — for the pending recommendations query.

---

## Key Risks

| Risk | Impact | Mitigation |
|------|--------|------------|
| Python service cold start on Render (free tier) | Signal computation times out before .NET HTTP call deadline | Use 60s timeout; handle 503 gracefully in `PythonSignalComputationService`; return "analysis in progress" to Angular |
| MarketStack free tier rate limits | Signal computation fails mid-batch | Batch symbols into groups of 5; add retry with backoff; cache price history response for 1 hour |
| Gemini structured output non-compliance | Deserialization fails → no recommendation stored | Use Semantic Kernel's structured output with schema enforcement; fall back to regex extraction if deserialization fails |
| Order execution double-submit | User clicks Approve twice → two orders placed | Set recommendation status to "Executing" (new transient state) before calling Python; check status before executing |
| `UserId == "default"` bug in TradingGuardrails | Daily limits not enforced per user | Fix this in Phase 2 before order execution is wired; it's a known bug in existing code |

---

*Architecture research: 2026-11-23*
