# Phase 2: Signal Engine - Context

**Gathered:** 2026-11-23
**Status:** Ready for planning

<domain>
## Phase Boundary

Add a `POST /signals/compute` endpoint to the Python FastAPI auth service that accepts a list of symbols and returns a full structured signal payload: technical indicators (RSI, MACD, Bollinger Bands, EMA/SMA), volume anomaly, price momentum, news sentiment score, and a composite signal score per symbol — ordered highest to lowest composite score.

**Requirements covered:** SIG-01, SIG-02, SIG-03, SIG-04, SIG-05

**Success criteria:**
1. POST /signals/compute with a list of symbols returns RSI, MACD, Bollinger Bands upper/lower/mid, EMA-20, EMA-50, SMA-50, SMA-200 using 250 bars of OHLCV data
2. Response includes volume z-score and 5-day and 20-day price momentum (rate of change)
3. Response includes VADER-based sentiment score from TheNewsAPI headlines with 48-hour lookback
4. Each symbol carries a composite signal score; payload ordered highest to lowest composite score
5. Symbols failing 250-bar minimum or NaN guard return `signal: "insufficient_data"` rather than zeroed indicators

</domain>

<decisions>
## Implementation Decisions

### Technical Stack & Data Source
- Use `pandas-ta` for all technical indicator computation (RSI, MACD, Bollinger Bands, EMA, SMA) — pure Python, no native C deps, easy to install on Render Docker
- Use MarketStack API (`MARKETSTACK_KEY` env var, matching .NET backend convention) for fetching OHLCV data — request 1 year of daily bars to satisfy 250-bar minimum
- Use `vaderSentiment` package directly — standalone pure Python, no NLTK corpus downloads required
- Call TheNewsAPI directly from the Python service (not proxied through .NET) — keeps signal computation self-contained

### Composite Score Formula
- Weighted normalized sum: RSI momentum (25%) + MACD direction (25%) + volume z-score (20%) + 20-day momentum (20%) + sentiment compound score (10%)
- RSI scoring uses zone logic: bullish signal when RSI 30-50 (recovering) and MACD positive; bearish when RSI 70+ (overbought); neutral otherwise
- When TheNewsAPI returns no articles within the 48-hour window for a symbol: sentiment score = 0.0 (neutral) — computation continues with the other indicators, symbol is NOT marked insufficient_data
- Composite score normalized to 0.0–1.0 range for clean ranking and Phase 3 consumption

### Code Structure & Deployment
- Signal logic lives in a new `auth_service/signals.py` module imported by `main.py` — keeps main.py focused on HTTP routing; signal functions are independently testable
- Add `auth_service/Dockerfile` so the Python service can deploy to Render alongside the .NET backend
- Process symbols sequentially with small rate-limit delays between MarketStack API calls — avoids burst rate limiting
- Signal endpoint added to the existing FastAPI app on the same port (no new service) — `/signals/compute` alongside `/auth/*`

### Claude's Discretion
- Exact composite score normalization math (min-max vs sigmoid)
- MarketStack API call batching strategy (single batch vs per-symbol)
- Exact delay between sequential symbol calls
- Requirements.txt additions (pandas, numpy, pandas-ta, vaderSentiment, requests)

</decisions>

<code_context>
## Existing Code Insights

### Reusable Assets
- `auth_service/main.py` — existing FastAPI app with CORS middleware and health/auth/portfolio/positions endpoints; new signals router adds to this
- `auth_service/requirements.txt` — currently has fastapi, uvicorn, robin_stocks; needs pandas, numpy, pandas-ta, vaderSentiment, requests added
- `MARKETSTACK_KEY` env var already used by .NET backend — same name in Python for consistency

### Established Patterns
- FastAPI endpoint pattern: Pydantic BaseModel for request/response, plain function handlers
- Error handling: `try/except` returning dict with `error` key (consistent with existing endpoints)
- Environment config: `os.environ.get("KEY_NAME")` pattern used throughout

### Integration Points
- Phase 3 (.NET backend) will call `POST /signals/compute` with the user's watchlist symbols — the response payload structure defined here becomes the Phase 3 contract
- `MARKETSTACK_KEY` and `THENEWSAPI_KEY` env vars need to be set in Render for the auth service (same vars already set for backend)

</code_context>

<specifics>
## Specific Ideas

No specific UI requirements — this is a backend API phase with no user-facing interface.

The `/signals/compute` endpoint path is literal from the ROADMAP success criteria — do not change it.

The `insufficient_data` return shape should be a first-class response field (not an HTTP error) so Phase 3 can filter gracefully: `{"symbol": "AAPL", "signal": "insufficient_data", "reason": "less than 250 bars available"}`.

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope.

</deferred>
