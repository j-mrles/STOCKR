# Research Summary: ML + LLM Trading Intelligence

**Synthesized:** 2026-11-23
**Sources:** STACK.md, FEATURES.md, ARCHITECTURE.md, PITFALLS.md, PROJECT.md
**Confidence:** HIGH overall — all four research areas grounded in direct codebase inspection plus verified external sources

---

## Executive Summary

STOCKR v1.0 AI Trading Intelligence adds a hybrid ML + LLM signal pipeline to an existing three-service app (Angular / ASP.NET Core / Python FastAPI). The approach is well-established: compute deterministic technical indicators (RSI, MACD, Bollinger Bands, moving averages, volume anomaly, momentum) and a news sentiment score in the Python service, then route that structured signal payload to Gemini 2.5 Flash via Semantic Kernel to produce a Buy/Hold/Sell recommendation with reasoning. The user sees pending recommendations in an approval dashboard and approves before any order executes. This human-in-the-loop design is both intentional and correct for v1.0 — autonomous execution is explicitly out of scope.

The recommended stack additions are minimal and deliberate: `ta` 0.11.0 (pure Python, no C compilation) replaces the maintenance-only pandas-ta for indicators; `vaderSentiment` 3.3.2 handles headline scoring cheaply since Gemini does the deep NLP reasoning anyway; `APScheduler` 3.x (pinned `<4.0`) runs in-process alongside Uvicorn; `httpx` enables async HTTP calls from FastAPI; and `lightweight-charts` v5 replaces SVG-based charting for financial time-series in the Angular approval UI. No new databases, no Celery, no FinBERT, no custom ML model training, no additional deployed services.

The single biggest constraint shaping build order is not technical complexity — it is four existing bugs in the codebase that silently break multi-user correctness. These must be fixed before any new recommendation or execution code is written, or the new pipeline will inherit the same user-isolation failures. The pipeline itself is a linear chain (signals → reasoning → recommendation → approval → order), which suggests a straightforward phase-by-phase build where each layer is validated before the next is added.

---

## Stack Additions

| Library | Version Pin | Home | Rationale |
|---------|------------|------|-----------|
| `ta` | `==0.11.0` | Python auth_service | Pure-Python technical indicators (RSI, MACD, Bollinger Bands, EMA/SMA, volume, momentum); no C compilation needed in Docker; pandas-ta is maintenance-only since 2024 |
| `vaderSentiment` | `==3.3.2` | Python auth_service | Zero-dependency headline sentiment scoring; outputs a compound score (-1.0 to +1.0) for the signal vector; FinBERT adds 400MB to the Docker image for no benefit when Gemini handles deep NLP reasoning |
| `APScheduler` | `>=3.10.0,<4.0` | Python auth_service | In-process scheduler via `AsyncIOScheduler`; integrates with FastAPI lifespan hook; 4.x is still alpha (4.0.0a6) with breaking API changes — pin to `<4.0` |
| `httpx` | `>=0.27.0` | Python auth_service | Async HTTP client for MarketStack and TheNewsAPI calls; using `requests` inside `async def` endpoints blocks the Uvicorn event loop |
| `pandas` | `>=2.0.0` | Python auth_service | Required by `ta`; also pulled transitively by robin_stocks — pin explicitly |
| `numpy` | `>=1.26.0` | Python auth_service | Required by `ta` |
| `lightweight-charts` | `v5.x` (npm) | Angular frontend | Canvas-based financial charting for the approval dashboard price chart + Bollinger Band overlay; ngx-charts SVG is too slow above 100 data points and poorly maintained |

**No new .NET NuGet packages.** EF Core 9.0.0, Semantic Kernel 1.79.0, and HttpClient are already present and sufficient. New work is EF migrations for two new tables and extending `TradingAnalysisService`.

---

## Feature Table Stakes

These are the minimum features the system must have to be credible. Shipping without any of them produces either an untrustworthy recommendation or a silent failure.

**Signal Engine (non-negotiable minimums):**
- RSI (14-period), MACD (12/26/9), Bollinger Bands (20-period, 2 SD), EMA 20/50, SMA 50/200
- Volume anomaly (z-score vs 20-day average volume)
- Price momentum (5-day and 20-day rate of change)
- News sentiment score per ticker (TheNewsAPI headlines, VADER scoring, 48-hour lookback with recency weighting)
- Composite signal score that can rank the watchlist
- Timestamp of last computation visible to the user (stale signals destroy trust)

**Recommendation Layer (non-negotiable minimums):**
- Structured Buy / Hold / Sell verdict (strict enum, not freeform)
- Categorical strength (Strong / Moderate / Weak) — not a fabricated float confidence score
- Supporting evidence field that quotes specific signal values from the input
- One-sentence summary of reasoning
- Explicit stale data warning if signals are older than N hours

**Approval Dashboard (non-negotiable minimums):**
- Pending recommendations list as cards (not table rows)
- Per-card signal detail expansion
- Approve and Reject buttons with equal visual weight
- Explicit confirmation step before order placement ("You are about to place a market buy order for AAPL. Confirm?")
- Recommendation age indicator ("Generated 4 hours ago")
- Auto-expiry of recommendations after market close
- Status feedback after approval ("Order submitted — pending Robinhood confirmation")
- Manual "Analyze now" trigger with debounce and last-run timestamp

**Order Execution (non-negotiable minimums):**
- Market order placement via `robin_stocks` through Python auth service
- Idempotency guard to prevent double-submission
- `get_equity_tradability` preflight check before every order
- Explicit order rejection surfacing (never return 200 on a failed order)
- Trade audit log (every execution attempt with outcome, user ID, symbol, guardrail result, timestamp)

**Defer to v1.1:** Limit order types, bulk approve, push notifications, historical accuracy tracking, FinBERT sentiment, edit-before-approve, decision history view.

---

## Architecture Data Flow

A trigger (either the daily pre-market APScheduler job in the Python service or a manual POST from Angular through the .NET backend) causes the .NET backend to call the Python auth service's `POST /signals/compute` endpoint with the user's watchlist symbols; the Python service fetches 250 bars of OHLCV from MarketStack via httpx, runs `ta` indicators and VADER sentiment over the last 48 hours of TheNewsAPI headlines, and returns a structured JSON payload of per-symbol signals with a computed timestamp; the .NET backend persists the signals to a new `StockSignals` table, then calls Gemini 2.5 Flash via Semantic Kernel with a fresh `ChatHistory` per invocation (never the shared instance) and a JSON schema-enforced prompt to produce a structured `{ action, strength, reasoning, evidence, risk_level }` output per symbol; the resulting `TradeRecommendation` records are written to a new `TradeRecommendations` table with `Status = Pending` and an `ExpiresAt` timestamp; Angular polls `GET /api/recommendations` to display the approval dashboard; when the user approves, the .NET backend validates the recommendation is not expired and calls the Python auth service's `POST /orders/place` endpoint, which calls `robin_stocks.order_buy_market()` after a `get_equity_tradability` preflight check; the Robinhood order ID is returned and persisted, the recommendation status advances to `Executed` or `Failed`, and Angular displays the final status to the user.

---

## Must Fix First (Blockers)

These four bugs exist in the current codebase and will silently corrupt the new pipeline if not fixed before any new trade-related code is written.

**Blocker 1 — TradingGuardrails hardcoded `"default"` UserId**
`TradingGuardrails.cs` lines 35 and 48 query and record daily spending against `UserId == "default"` regardless of the authenticated user. All multi-user guardrail checks are meaningless. Fix: inject `ICurrentUserService` and replace the literal.

**Blocker 2 — RobinhoodOAuthService hardcoded `"default"` UserId**
All five OAuth methods (`ExchangeCodeAsync`, `RefreshTokenAsync`, `GetValidTokenAsync`, `IsConnectedAsync`, `DisconnectAsync`) look up tokens by `UserId == "default"`. After the multi-user migration, tokens are stored under numeric IDs (e.g., `"1"`). Order placement will find no token and fail silently. Fix: thread the authenticated user ID through the OAuth state parameter.

**Blocker 3 — ExecuteTrade returns fake success without placing orders**
`AgentController.ExecuteTrade` returns `{"status": "submitted"}` but never calls Robinhood. Building the approval UI on top of this endpoint teaches the user to trust a signal that evaporates. Fix: route approval through the new `ApproveRecommendationCommandHandler` → Python `POST /orders/place` chain; retain `ExecuteTrade` only as a path to create a `Pending` recommendation.

**Blocker 4 — `Console.WriteLine` in exception handlers swallows production errors**
Broad catch blocks in `AgentController`, `RobinhoodOAuthService`, and `RobinhoodAuthController` write `ex.Message` to stdout and return generic errors. On Render, stdout does not persist across restarts. Fix: inject `ILogger<T>` throughout; replace every `Console.WriteLine(ex.Message)` with `_logger.LogError(ex, "context")`.

**Fix all four before writing any new feature code.**

---

## Watch Out For

**1. Indicator NaN from insufficient warm-up data**
RSI needs 14 bars, MACD needs 26, Bollinger Bands need 20. Requesting fewer candles from MarketStack silently produces NaN values that convert to `0.0` downstream, generating false "strong buy" signals. Always request 250 bars minimum. Assert `df[['rsi','macd','bb_upper']].iloc[-1].notna().all()` before passing to any consumer. If NaN, return `{"signal": "insufficient_data"}` and skip that ticker.

**2. Gemini fabricates numeric confidence scores**
Research from August 2026 (360-run study) confirms LLMs are systematically overconfident in trending market conditions. Do not ask Gemini to output a float confidence score — it will output something like `0.84` that is statistically meaningless and that users will over-weight. Instead, use categorical strength (`Strong / Moderate / Weak`) plus a required `evidence` field that must quote specific signal values from the input. Add a validation step: if the evidence field does not contain signal-specific text (e.g., mentions of "RSI" or the actual value), reject and retry once.

**3. Stale recommendation approval**
A pre-market recommendation approved at 3:45 PM is based on morning signals in a market that may have moved substantially. Store `GeneratedAt` and `ExpiresAt` (GeneratedAt + 4 hours or market close, whichever comes first) on every `TradeRecommendation`. The approval endpoint must enforce `ExpiresAt > UtcNow` before calling order placement. Surface the expiry prominently in the UI.

**4. Render free tier has no native cron support and spins down after 15 minutes**
Free tier web services on Render cannot use Render's cron feature (paid only). An APScheduler in the Python process will die when Render spins the container down. Solution: use `cron-job.org` (free, no credit card) to call a secret-keyed `POST /api/signals/run` endpoint. Separately, add a `GET /health` keepalive ping every 10 minutes via cron-job.org to prevent the container from sleeping during active hours. The trigger endpoint should return `202 Accepted` immediately and run analysis in a background thread.

**5. MarketStack N+1 calls exhaust the free tier budget**
MarketStack free tier allows 100 requests/month on the entry plan. Sequential per-ticker calls will exhaust this within a week of daily runs on a 15-stock watchlist. Use the `symbols` comma-separated batch parameter to fetch all watchlist tickers in one call. Cache raw OHLCV in SQLite keyed by `(symbol, date)`. Log the remaining quota from response headers and warn at 20 calls remaining.

---

## Recommended Build Order

The phase sequence is determined by two constraints: (1) each layer of the pipeline depends on the layer below it, and (2) order execution is irreversible and must be validated last.

**Phase 0 — Bug Fixes (prerequisite for everything)**
Fix all four blockers: TradingGuardrails UserId, RobinhoodOAuthService UserId, ExecuteTrade fake success, Console.WriteLine logging. Enable SQLite WAL mode (`PRAGMA journal_mode=WAL`) to prevent write contention when the scheduler and user approvals overlap. These fixes are not features — they are correctness work that makes all subsequent features safe.

**Phase 1 — Signal Engine (Python)**
Add `ta`, `vaderSentiment`, `httpx`, `pandas`, `numpy` to `auth_service/requirements.txt`. Implement `auth_service/signals.py` with indicator computation (250-bar requests, NaN guards, recency-weighted sentiment). Add `POST /signals/compute` endpoint. Validate manually with a few watchlist symbols before connecting to .NET.
_Rationale: Foundation everything else consumes. If signals are wrong, all downstream recommendations are wrong. Validate in isolation._

**Phase 2 — Signal Storage + Gemini Reasoning (.NET)**
Add `StockSignal` and `TradeRecommendation` domain entities. Run EF migrations. Implement `PythonSignalComputationService` (HTTP client to Python). Implement `TradingAnalysisService` with Semantic Kernel structured output (JSON schema enforcement, fresh `ChatHistory` per invocation, categorical strength not float confidence). Implement `GenerateRecommendationsCommandHandler`. Add `GET /api/recommendations` endpoint. Write unit tests.
_Rationale: Validates the full trigger-to-recommendation path before any UI or order execution is involved._

**Phase 3 — Approval Dashboard (Angular)**
Implement `RecommendationsService`. Build `ApprovalsComponent` with signal detail expansion, Approve/Reject buttons, confirmation modal, age indicator, expiry display. Add `/approvals` route and nav link. Wire approve/reject to backend endpoints where approve initially returns a stub `200` — no order execution yet.
_Rationale: Separates UI validation from order placement risk. Find UX problems before any trades are placed._

**Phase 4 — Order Execution (Python + .NET)**
Implement `auth_service/orders.py` with `get_equity_tradability` preflight and `robin_stocks` buy/sell wrappers. Add `POST /orders/place` to Python service. Implement `PythonOrderExecutionService` and `ApproveRecommendationCommandHandler` in .NET. Add idempotency guard (`Executing` transient status set before the Robinhood call). Add onboarding step in Settings for agentic trading enablement. End-to-end test: trigger analysis → approve → verify Robinhood order placed. Add trade audit log.
_Rationale: Order execution is irreversible. Build it last, only after pipeline and UI are confirmed correct._

**Phase 5 — Scheduler + Manual Trigger**
Add `POST /api/signals/run` endpoint protected by a secret key. Set up cron-job.org to call it daily at 8:30 AM ET. Set up keepalive ping to `GET /health` every 10 minutes. Wire Angular "Analyze now" button to `POST /api/recommendations/trigger`. Add loading state and last-run timestamp to dashboard.
_Rationale: Automate last, after the full pipeline is proven correct. A broken pipeline on a schedule wastes API quota and generates bad recommendations silently._

---

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack choices | HIGH | All libraries verified on PyPI/npm with version confirmation; rationale for each selection/rejection is explicit |
| Feature requirements | HIGH | Signal standards and approval UX patterns are well-documented in fintech and algorithmic trading literature |
| Architecture | HIGH | Based on direct codebase inspection plus established FastAPI/ASP.NET patterns |
| Pitfalls | HIGH | Four blockers confirmed by direct code inspection; LLM overconfidence cited from 2026 research; Render constraints are documented platform behavior |

**Gaps that remain open:**
- MarketStack free tier batch query behavior with comma-separated symbols needs a quick validation test before the signal engine is deployed — the API spec documents it but it has not been tested against the actual account plan level
- robin_stocks `order_buy_market()` parameter signature for fractional shares should be verified against the installed version before order execution is built
- TheNewsAPI per-ticker endpoint rate limits and response schema should be confirmed before sentiment scoring logic is finalized

---

## Sources (aggregated)

- ta on PyPI: https://pypi.org/project/ta/
- vaderSentiment on PyPI: https://pypi.org/project/vaderSentiment/
- APScheduler 4.0 alpha status: https://github.com/agronholm/apscheduler/issues/465
- TradingView Lightweight Charts v5: https://tradingview.github.io/lightweight-charts/docs
- Algorithmic trading signal standards: https://www.clearedge.trading/post/algorithmic-trading-signals-automation-guide
- Hybrid ML + LLM trading (RSI, MACD, FinBERT): https://arxiv.org/html/2601.19504v1
- LLM non-determinism in trading (360-run study): https://jiripik.com/2026/08/09/one-prompt-one-stock-360-runs/
- LLM overconfidence amplifies bias: https://arxiv.org/pdf/2505.02151
- Human-in-the-loop approval patterns: https://www.agentic-patterns.com/patterns/human-in-loop-approval-framework/
- Fintech UX best practices 2026: https://www.eleken.co/blog-posts/fintech-ux-best-practices
- Robinhood MCP troubleshooting: https://coil.trade/guides/robinhood-mcp-troubleshooting
- Market buy order error — robin_stocks fix: https://github.com/kevin1chun/robinhood-for-agents/issues/11
- Render free tier cron limitations: https://expresstech.io/render-pricing/
- cron-job.org as Render scheduler workaround: https://dev.to/zaerohell/moving-daily-jobs-from-github-actions-to-cron-joborg-for-a-render-free-api-2fna
- Codebase audit: `.planning/codebase/CONCERNS.md` (2026-11-23)
