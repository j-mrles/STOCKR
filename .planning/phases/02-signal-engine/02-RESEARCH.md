# Phase 2: Signal Engine - Research

**Researched:** 2026-11-23
**Domain:** Python FastAPI, pandas-ta, MarketStack API, vaderSentiment, TheNewsAPI
**Confidence:** HIGH (core stack verified), MEDIUM (API details), LOW (MarketStack rate limits)

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

- Use `pandas-ta` for all technical indicator computation (RSI, MACD, Bollinger Bands, EMA, SMA)
- Use MarketStack API (`MARKETSTACK_KEY` env var) for fetching OHLCV data — request 1 year of daily bars to satisfy 250-bar minimum
- Use `vaderSentiment` package directly — standalone pure Python, no NLTK corpus downloads required
- Call TheNewsAPI directly from the Python service (not proxied through .NET) — `THENEWSAPI_KEY` env var
- Signal logic lives in a new `auth_service/signals.py` module imported by `main.py`
- Add `auth_service/Dockerfile` so the Python service can deploy to Render alongside the .NET backend
- Process symbols sequentially with small rate-limit delays between MarketStack API calls
- Signal endpoint added to the existing FastAPI app on the same port — `/signals/compute` alongside `/auth/*`
- Composite score: weighted normalized sum — RSI momentum (25%) + MACD direction (25%) + volume z-score (20%) + 20-day momentum (20%) + sentiment compound score (10%)
- When TheNewsAPI returns no articles within the 48-hour window: sentiment score = 0.0 — computation continues, symbol is NOT marked insufficient_data
- Composite score normalized to 0.0–1.0 range
- `insufficient_data` is a first-class response field, not an HTTP error: `{"symbol": "AAPL", "signal": "insufficient_data", "reason": "less than 250 bars available"}`

### Claude's Discretion

- Exact composite score normalization math (min-max vs sigmoid)
- MarketStack API call batching strategy (single batch vs per-symbol)
- Exact delay between sequential symbol calls
- Requirements.txt additions (pandas, numpy, pandas-ta, vaderSentiment, requests)

### Deferred Ideas (OUT OF SCOPE)

None — discussion stayed within phase scope.

</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| SIG-01 | User's watchlist stocks have RSI, MACD, Bollinger Bands, EMA/SMA computed daily | pandas-ta verified API patterns, MarketStack OHLCV fetch |
| SIG-02 | User's watchlist stocks have volume anomaly and price momentum computed daily | pandas rolling z-score, pct_change patterns documented |
| SIG-03 | User's watchlist stocks have news sentiment score (VADER, 48hr lookback) computed daily | vaderSentiment SentimentIntensityAnalyzer, TheNewsAPI search param |
| SIG-04 | Each symbol receives a composite signal score that ranks the watchlist by opportunity | Normalization math, weighted sum formula with zone logic |
| SIG-05 | Signal computation requests 250 bars minimum with NaN guards — returns insufficient_data if guards fail | MarketStack limit=250, pandas dropna/isnan guard patterns |

</phase_requirements>

---

## Summary

The Signal Engine phase extends the existing Python FastAPI auth service (currently 185 lines in `main.py`) with a new `signals.py` module and a `POST /signals/compute` endpoint. The tech stack is well-suited: `pandas-ta` v0.4.71b0 provides all required indicators via a clean DataFrame extension API, MarketStack's `/v1/eod` endpoint supports `limit=250` per symbol in a single call (up to 1000 max), and `vaderSentiment` v3.3.2 is a true zero-corpus-download package ideal for Render containers.

The critical research finding is that TheNewsAPI does **not** have a dedicated stock ticker parameter — news must be queried using the `search` parameter with the ticker symbol as a keyword, combined with `published_after` for the 48-hour window. This is functional but means results may include noise (e.g., "AAPL" appears in many non-Apple articles). The composite score normalization decision (min-max vs sigmoid) is left to Claude's discretion; research shows min-max is simpler and appropriate here since all component scores are already bounded or can be bounded before combination.

The existing Dockerfile (`python:3.12-slim`) is already appropriate for Render deployment and needs only the addition of `signals.py` to the COPY directives. MarketStack's free tier has only 100 requests/month, which is a significant operational constraint — a watchlist of 10 symbols requires 10 API calls per analysis run. The service must work within the tier the user has subscribed to.

**Primary recommendation:** Implement `signals.py` as a pure-function module (no side effects, easy to test), use `df.ta.extension()` DataFrame method pattern throughout, and use min-max normalization for the composite score since all sub-scores are already bounded after zone logic is applied.

---

## Standard Stack

### Core

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| pandas-ta | 0.4.71b0 | Technical indicators (RSI, MACD, BBands, EMA, SMA) | 150+ indicators, pure Python, no C compile deps, locked decision |
| vaderSentiment | 3.3.2 | VADER sentiment scoring from news headlines | Zero corpus downloads, locked decision |
| pandas | >=2.0 | DataFrame operations, rolling windows, pct_change | Required by pandas-ta, essential for all indicator math |
| numpy | >=1.26 | NaN handling, array math | Required by pandas-ta |
| requests | >=2.31 | HTTP calls to MarketStack and TheNewsAPI | Already available in most envs, no async needed for sequential |

### Supporting

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| numba | latest | JIT acceleration for pandas-ta | Installed automatically as pandas-ta dependency |
| httpx | optional | Async HTTP if sequential proves too slow | Only if MarketStack calls need parallelism — not needed for MVP |

### Alternatives Considered

| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| pandas-ta | TA-Lib | TA-Lib requires C compilation (libta-lib), breaks on slim Docker |
| pandas-ta | ta (Technical Analysis library) | Less maintained, fewer indicators, no MACD histogram |
| vaderSentiment | TextBlob | Requires NLTK corpus downloads (network calls on cold start) |
| requests | httpx | httpx adds async support but adds complexity; sequential is fine |

**Installation:**
```bash
pip install pandas pandas-ta vaderSentiment requests numpy
```

**Version verification:** [VERIFIED: PyPI registry]
- `pandas-ta`: 0.4.71b0 (released 2025-09-14)
- `vaderSentiment`: 3.3.2
- Both are latest stable releases as of research date

---

## Architecture Patterns

### Recommended Project Structure

```
auth_service/
├── main.py          # FastAPI app — routes only, imports signals router
├── signals.py       # All signal computation logic (pure functions)
├── requirements.txt # Updated with new deps
└── Dockerfile       # Already exists — update COPY to include signals.py
```

### Pattern 1: pandas-ta DataFrame Extension

**What:** Call indicators via `df.ta.<indicator>()` with `append=True` to add result columns to the existing DataFrame.

**When to use:** Always — this is the standard pandas-ta usage pattern.

**Input requirements:** DataFrame must have lowercase columns: `open`, `high`, `low`, `close`, `volume`. MarketStack returns these field names already, but they must be mapped to lowercase if any are uppercase. [VERIFIED: pandas-ta GitHub issues #310, quickstart docs]

**Example:**
```python
# Source: pandas-ta-classic quickstart docs + verified column naming
import pandas as pd
import pandas_ta as ta  # Note: import name is pandas_ta not pandas-ta

df = pd.DataFrame({
    "open": [...], "high": [...], "low": [...],
    "close": [...], "volume": [...]
})
df.index = pd.DatetimeIndex(dates)  # Required for ta extension

# Append indicators to df
df.ta.rsi(length=14, append=True)       # Adds column: RSI_14
df.ta.macd(fast=12, slow=26, signal=9, append=True)
# Adds: MACD_12_26_9, MACDh_12_26_9, MACDs_12_26_9

df.ta.bbands(length=20, std=2, append=True)
# Adds: BBL_20_2.0, BBM_20_2.0, BBU_20_2.0, BBB_20_2.0, BBP_20_2.0

df.ta.ema(length=20, append=True)   # Adds: EMA_20
df.ta.ema(length=50, append=True)   # Adds: EMA_50
df.ta.sma(length=50, append=True)   # Adds: SMA_50
df.ta.sma(length=200, append=True)  # Adds: SMA_200
```

**Output column names (exact):** [VERIFIED: search results, pandas-ta docs]
| Indicator | Column Name(s) |
|-----------|---------------|
| RSI(14) | `RSI_14` |
| MACD | `MACD_12_26_9`, `MACDh_12_26_9`, `MACDs_12_26_9` |
| BBands(20, 2) | `BBL_20_2.0`, `BBM_20_2.0`, `BBU_20_2.0` |
| EMA(20) | `EMA_20` |
| EMA(50) | `EMA_50` |
| SMA(50) | `SMA_50` |
| SMA(200) | `SMA_200` |

### Pattern 2: MarketStack OHLCV Fetch

**What:** Single GET call to `/v1/eod` with `limit=250` and `date_from` set 1 year back.

**When to use:** Per-symbol call in sequential loop with delay.

**Example:**
```python
# Source: MarketStack docs (docs.apilayer.com) [VERIFIED: WebFetch]
import requests
from datetime import datetime, timedelta
import time

MARKETSTACK_BASE = "https://api.marketstack.com/v1"

def fetch_ohlcv(symbol: str, api_key: str, bars: int = 250) -> pd.DataFrame | None:
    date_from = (datetime.now() - timedelta(days=365)).strftime("%Y-%m-%d")
    params = {
        "access_key": api_key,
        "symbols": symbol,
        "limit": bars,         # max 1000 per request
        "date_from": date_from,
        "sort": "ASC",         # oldest first for indicator computation
    }
    resp = requests.get(f"{MARKETSTACK_BASE}/eod", params=params, timeout=15)
    resp.raise_for_status()
    data = resp.json()
    records = data.get("data", [])
    if len(records) < bars:
        return None  # Trigger insufficient_data path
    df = pd.DataFrame(records)
    df = df[["date", "open", "high", "low", "close", "volume"]].copy()
    df["date"] = pd.to_datetime(df["date"])
    df = df.set_index("date").sort_index()
    return df
```

**Key API facts:** [VERIFIED: docs.apilayer.com + WebSearch]
- Endpoint: `GET https://api.marketstack.com/v1/eod`
- Required param: `access_key` (query string)
- `symbols`: comma-separated, max 100; each symbol counts as 1 API call
- `limit`: default 100, max 1000
- `date_from` / `date_to`: ISO-8601 format `YYYY-MM-DD`
- Response fields: `open`, `high`, `low`, `close`, `volume`, `date` (ISO-8601)
- Also provides: `adj_open`, `adj_high`, `adj_low`, `adj_close`, `adj_volume` (use adjusted values for accuracy)
- **NOTE: v1 is deprecated as of June 30, 2025 per docs.** The sunset date has passed. [VERIFIED: WebFetch]
  - If MarketStack key doesn't work with v1, try `https://api.marketstack.com/v2/eod`

### Pattern 3: vaderSentiment Usage

**What:** Instantiate analyzer once, call `polarity_scores()` on each headline string.

**When to use:** Aggregate compound scores from multiple headlines, default to 0.0 on no articles.

**Example:**
```python
# Source: vaderSentiment official docs [VERIFIED: search results, official docs]
from vaderSentiment.vaderSentiment import SentimentIntensityAnalyzer

_analyzer = SentimentIntensityAnalyzer()  # Create once — not per call

def compute_sentiment(headlines: list[str]) -> float:
    if not headlines:
        return 0.0  # Neutral by locked decision
    scores = [_analyzer.polarity_scores(h)["compound"] for h in headlines]
    return sum(scores) / len(scores)  # Simple average of compound scores

# Compound score range: -1.0 (most negative) to +1.0 (most positive)
# Thresholds: >= 0.05 positive, <= -0.05 negative, in-between neutral
```

### Pattern 4: TheNewsAPI Search

**What:** GET `/v1/news/all` with `search=SYMBOL` and `published_after` for 48-hour lookback.

**When to use:** Per-symbol news fetch before sentiment computation.

**Key finding:** TheNewsAPI has NO dedicated ticker/symbol parameter. The `search` field accepts keyword queries. [VERIFIED: WebFetch of thenewsapi.com/documentation]

**Example:**
```python
# Source: TheNewsAPI documentation [VERIFIED: WebFetch]
from datetime import datetime, timedelta, timezone
import requests

THENEWSAPI_BASE = "https://api.thenewsapi.com/v1"

def fetch_news_headlines(symbol: str, api_key: str) -> list[str]:
    since = (datetime.now(timezone.utc) - timedelta(hours=48)).strftime("%Y-%m-%dT%H:%M:%S")
    params = {
        "api_token": api_key,          # Authentication: query param (not header)
        "search": symbol,              # Ticker as keyword search
        "categories": "business",      # Limit to business news for relevance
        "language": "en",
        "published_after": since,
        "limit": 50,
    }
    try:
        resp = requests.get(f"{THENEWSAPI_BASE}/news/all", params=params, timeout=10)
        resp.raise_for_status()
        articles = resp.json().get("data", [])
        # Combine title + description for richer VADER input
        return [
            f"{a.get('title', '')} {a.get('description', '')}".strip()
            for a in articles
        ]
    except Exception:
        return []  # Fallback: no headlines -> sentiment 0.0
```

**Authentication:** `api_token` as query parameter (NOT an Authorization header). [VERIFIED: WebFetch]

### Pattern 5: Volume Z-Score

**What:** Rolling 20-period z-score of volume relative to recent average.

```python
# Source: pandas documentation [ASSUMED — standard pandas rolling pattern]
def compute_volume_zscore(df: pd.DataFrame, window: int = 20) -> float:
    vol_mean = df["volume"].rolling(window).mean()
    vol_std = df["volume"].rolling(window).std()
    z_scores = (df["volume"] - vol_mean) / vol_std.replace(0, float("nan"))
    latest = z_scores.iloc[-1]
    return float(latest) if not pd.isna(latest) else 0.0
```

### Pattern 6: Price Momentum (Rate of Change)

**What:** Percentage change over N periods using `pct_change(N)`.

```python
# Source: pandas documentation [ASSUMED — standard pandas pattern]
def compute_momentum(df: pd.DataFrame) -> tuple[float, float]:
    roc_5 = df["close"].pct_change(5).iloc[-1]
    roc_20 = df["close"].pct_change(20).iloc[-1]
    mom_5 = float(roc_5) if not pd.isna(roc_5) else 0.0
    mom_20 = float(roc_20) if not pd.isna(roc_20) else 0.0
    return mom_5, mom_20
```

### Pattern 7: Composite Score Normalization

**What:** Min-max scale each sub-score to [0, 1], then apply weights.

**Recommendation:** Min-max normalization. Sigmoid is smoother but requires tuning the center/slope — min-max is simpler and appropriate here since the sub-score ranges are well-understood. [ASSUMED — based on common practice]

```python
# RSI zone logic (locked decision: bullish when 30-50 recovering + MACD positive)
def normalize_rsi(rsi: float, macd_hist: float) -> float:
    if pd.isna(rsi):
        return 0.5  # neutral
    if 30 <= rsi <= 50 and macd_hist > 0:
        return 0.75  # recovering with momentum = bullish
    elif rsi > 70:
        return 0.1   # overbought = bearish signal
    elif rsi < 30:
        return 0.3   # oversold (may be bullish reversal but risky)
    else:
        return 0.5   # neutral

def normalize_macd(macd_hist: float) -> float:
    # Map histogram sign + magnitude to 0-1
    # Simple approach: sigmoid-like via tanh, centered at 0
    import math
    if pd.isna(macd_hist):
        return 0.5
    return (math.tanh(macd_hist / 0.5) + 1) / 2  # 0=bearish, 0.5=neutral, 1=bullish

def normalize_volume_zscore(z: float) -> float:
    # High z-score = volume spike = interesting = higher score
    # Clamp to [-3, 3] then scale
    clamped = max(-3.0, min(3.0, z))
    return (clamped + 3.0) / 6.0

def normalize_momentum(mom_20: float) -> float:
    # Rate of change: clamp to [-10%, +10%]
    clamped = max(-0.10, min(0.10, mom_20))
    return (clamped + 0.10) / 0.20

def normalize_sentiment(compound: float) -> float:
    # Compound already in [-1, 1] — shift to [0, 1]
    return (compound + 1.0) / 2.0

def compute_composite(rsi_score, macd_score, vol_score, mom_score, sent_score) -> float:
    return (
        0.25 * rsi_score +
        0.25 * macd_score +
        0.20 * vol_score +
        0.20 * mom_score +
        0.10 * sent_score
    )
```

### Pattern 8: NaN Guard and insufficient_data Response

```python
# Locked decision: return first-class insufficient_data shape, not HTTP error
INSUFFICIENT_DATA_RESPONSE = lambda sym, reason: {
    "symbol": sym,
    "signal": "insufficient_data",
    "reason": reason
}

def has_sufficient_data(df: pd.DataFrame, min_bars: int = 250) -> tuple[bool, str]:
    if df is None or len(df) < min_bars:
        return False, f"less than {min_bars} bars available (got {len(df) if df is not None else 0})"
    # Check SMA_200 (needs most lookback) is not all NaN
    if "SMA_200" in df.columns and df["SMA_200"].isna().all():
        return False, "SMA_200 could not be computed (insufficient history)"
    return True, ""
```

### Anti-Patterns to Avoid

- **Uppercase column names for pandas-ta:** pandas-ta's extension method lowercases automatically but explicit functions (`ta.rsi(df['Close'])`) may not. Use lowercase `close`, `open`, etc. in the DataFrame from the start.
- **Creating SentimentIntensityAnalyzer per call:** The lexicon is loaded at construction. Instantiate once at module level.
- **Calling MarketStack with `limit < 250`:** Default is 100; must set `limit=250` explicitly or the NaN guard will trigger.
- **Trusting MarketStack v1 without fallback:** The v1 API was sunset June 2025. Build in URL as a constant so it can be changed easily.
- **Setting `sort` to descending for indicator computation:** Indicators need oldest-first chronological order. Set `sort: ASC` or sort the DataFrame after fetch.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| RSI computation | Wilder smoothing loop | `df.ta.rsi()` | Wilder's smoothing (RMA) is subtle; pandas-ta handles initial period correctly |
| MACD histogram | EMA subtraction loop | `df.ta.macd()` | Signal line EMA on MACD line is easy to get wrong |
| Bollinger Bands | Rolling std formula | `df.ta.bbands()` | Band percentage, bandwidth already computed; avoids off-by-one in std ddof |
| Sentiment lexicon | Custom word scoring | `SentimentIntensityAnalyzer` | VADER lexicon has 7500+ words with valence + heuristic rules for negation, caps, punctuation |
| NaN propagation | Custom None checks | `pd.isna()` + `.dropna()` | pandas NaN handling is non-trivial across dtypes |

**Key insight:** Technical indicator math appears simple but has subtle correctness issues (Wilder smoothing, EMA initialization, ddof choices). pandas-ta implements these correctly per their published definitions.

---

## Common Pitfalls

### Pitfall 1: MarketStack v1 API Sunset

**What goes wrong:** `GET /v1/eod` returns 410 or error after June 2025 sunset.
**Why it happens:** MarketStack migrated to v2; v1 is officially deprecated.
**How to avoid:** Store the base URL as `MARKETSTACK_BASE = os.environ.get("MARKETSTACK_BASE", "https://api.marketstack.com/v1")` so it can be overridden. Add error handling that surfaces the specific API error message.
**Warning signs:** API returns `{"error": {"code": "...", "message": "..."}}` instead of `{"data": [...]}`.

### Pitfall 2: pandas-ta Import Name

**What goes wrong:** `import pandas-ta as ta` causes SyntaxError (hyphen in module name).
**Why it happens:** Package name on PyPI is `pandas-ta` but import name is `pandas_ta`.
**How to avoid:** Use `import pandas_ta as ta`.
**Warning signs:** `ModuleNotFoundError: No module named 'pandas-ta'`.

### Pitfall 3: DataFrame Index Must Be DatetimeIndex for df.ta Extension

**What goes wrong:** `df.ta.rsi(append=True)` returns all NaN or raises.
**Why it happens:** pandas-ta's extension method expects a DatetimeIndex for time-aware operations.
**How to avoid:** After constructing the DataFrame from MarketStack response, set `df.index = pd.to_datetime(df["date"])`.
**Warning signs:** All indicator columns are NaN; no exception raised.

### Pitfall 4: TheNewsAPI Returns Empty for Obscure Tickers

**What goes wrong:** Small-cap or index symbols (e.g., "SPY", "VXUS") return 0 articles.
**Why it happens:** TheNewsAPI's `search` parameter does keyword matching — many tickers aren't mentioned by name in business news.
**How to avoid:** Per locked decision, treat 0 articles as sentiment = 0.0 and continue. This is already the correct behavior.
**Warning signs:** Empty `data` array in response — handled.

### Pitfall 5: MarketStack Rate Limits on Free Tier

**What goes wrong:** 429 responses after 100 requests in a month on the free tier.
**Why it happens:** Free tier is 100 requests/month; each symbol = 1 API call; 10-symbol watchlist = 10 calls per analysis run.
**How to avoid:** Log each API call; surface 429s clearly. Consider caching daily OHLCV data in memory or file so the signal endpoint can be called multiple times without exhausting quota. This is out of scope for phase 2 but the planner should note it.
**Warning signs:** HTTP 429 response; API returns error `{"error": {"code": "too_many_requests"}}`.

### Pitfall 6: Bollinger Bands Column Name Mismatch

**What goes wrong:** Code accesses `df["BBL_20_2"]` but actual column is `BBL_20_2.0`.
**Why it happens:** pandas-ta formats the std as a float: `BBL_{length}_{std:.1f}` → `BBL_20_2.0`.
**How to avoid:** Always access via exact column name `BBL_20_2.0` or use `df.filter(like="BBL").iloc[-1, 0]` to grab whatever the lower band column was named.
**Warning signs:** `KeyError: 'BBL_20_2'` at runtime.

### Pitfall 7: SMA_200 Requires 200+ Bars — NaN on Short History

**What goes wrong:** Even with 250 bars, the first 200 rows of SMA_200 are NaN; only the last 50 rows have values.
**Why it happens:** SMA_200 needs 200 prior periods for each value; first valid value is at index 199.
**How to avoid:** The NaN guard checks `.iloc[-1]` (the most recent bar). With 250 bars, the latest SMA_200 value will be valid. The guard should check the LAST value specifically.
**Warning signs:** Composite score computes 0 or NaN because SMA isn't used in the composite formula — this pitfall matters if SMA is added to composite later.

---

## Runtime State Inventory

Step 2.5: SKIPPED — this is a greenfield feature addition (new module + new endpoint), not a rename/refactor/migration phase. No runtime state from prior code needs updating.

---

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| Python 3.12+ | pandas-ta (requires >=3.12) | ✓ (host: 3.15) | 3.15.0 | — |
| pip | Package installation | ✓ | 26.2.1 | — |
| requests library | MarketStack + TheNewsAPI HTTP calls | needs install | — | Already in most Python envs |
| pandas-ta | Signal computation | needs install | 0.4.71b0 | — |
| vaderSentiment | Sentiment scoring | needs install | 3.3.2 | — |
| MarketStack API key | OHLCV data fetch | env var MARKETSTACK_KEY | — | No fallback — BLOCKS if missing |
| TheNewsAPI key | Sentiment fetch | env var THENEWSAPI_KEY | — | Fallback: sentiment=0.0 for all symbols |
| Docker | Render deployment | ✓ (Dockerfile exists) | — | — |

**Missing dependencies with no fallback:**
- `MARKETSTACK_KEY` env var — must be set in Render for the auth service; without it signal computation fails for all symbols

**Missing dependencies with fallback:**
- `THENEWSAPI_KEY` — if missing or invalid, all symbols fall back to sentiment=0.0 (neutral); computation continues

**Note on MarketStack v1 sunset:** [VERIFIED: docs.apilayer.com WebFetch] The v1 API was officially deprecated with sunset June 30, 2025. At the time of this research (November 2026), v1 may or may not still respond. The planner should include a task to verify the correct endpoint URL (`v1` vs `v2`) against the user's API key before deployment.

---

## Dockerfile Update

The existing `auth_service/Dockerfile` uses `python:3.12-slim` and copies only `main.py`. It needs `signals.py` added to the COPY directive.

**Current Dockerfile issues:**
1. `COPY main.py .` — only copies main.py; signals.py will be missing
2. No `PYTHONDONTWRITEBYTECODE` or `PYTHONUNBUFFERED` env vars (best practice for containers)
3. Port is hardcoded as 8000; should use `PORT` env var for Render compatibility

**Updated Dockerfile pattern:**
```dockerfile
FROM python:3.12-slim

WORKDIR /app

ENV PYTHONDONTWRITEBYTECODE=1
ENV PYTHONUNBUFFERED=1

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY main.py signals.py ./

EXPOSE 8000

CMD ["uvicorn", "main:app", "--host", "0.0.0.0", "--port", "8000"]
```

[VERIFIED: existing Dockerfile read + deployment best practices from WebSearch]

---

## Pydantic Response Shape

The `/signals/compute` endpoint response is the Phase 3 contract. Based on locked decisions and success criteria:

```python
class SignalRequest(BaseModel):
    symbols: list[str]

# Success shape (per symbol)
class IndicatorData(BaseModel):
    rsi: float | None
    macd: float | None          # MACD line value
    macd_histogram: float | None
    macd_signal: float | None   # Signal line value
    bb_upper: float | None
    bb_middle: float | None
    bb_lower: float | None
    ema_20: float | None
    ema_50: float | None
    sma_50: float | None
    sma_200: float | None
    volume_zscore: float | None
    momentum_5d: float | None
    momentum_20d: float | None
    sentiment_score: float | None   # -1 to 1 compound

class SymbolSignal(BaseModel):
    symbol: str
    signal: str                  # "ok" or "insufficient_data"
    composite_score: float | None   # 0-1; None if insufficient_data
    indicators: IndicatorData | None
    reason: str | None           # Only populated for insufficient_data

class SignalResponse(BaseModel):
    symbols: list[SymbolSignal]  # Ordered highest to lowest composite_score
```

---

## Validation Architecture

`workflow.nyquist_validation` is not set in `.planning/config.json` — treating as enabled.

### Test Framework

| Property | Value |
|----------|-------|
| Framework | pytest (standard Python, not yet installed) |
| Config file | `auth_service/pytest.ini` — does not exist (Wave 0 gap) |
| Quick run command | `cd auth_service && pytest tests/ -x -q` |
| Full suite command | `cd auth_service && pytest tests/ -v` |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| SIG-01 | RSI/MACD/BBands/EMA/SMA computed from OHLCV DataFrame | unit | `pytest tests/test_signals.py::test_compute_indicators -x` | ❌ Wave 0 |
| SIG-02 | Volume z-score and momentum computed correctly | unit | `pytest tests/test_signals.py::test_volume_zscore -x` | ❌ Wave 0 |
| SIG-03 | VADER sentiment from headlines, 0.0 when empty | unit | `pytest tests/test_signals.py::test_sentiment_score -x` | ❌ Wave 0 |
| SIG-04 | Composite score is 0-1, symbols ordered desc | unit | `pytest tests/test_signals.py::test_composite_score -x` | ❌ Wave 0 |
| SIG-05 | insufficient_data returned for < 250 bars or NaN guard fail | unit | `pytest tests/test_signals.py::test_insufficient_data -x` | ❌ Wave 0 |
| SIG-01-05 | Full endpoint integration: POST /signals/compute with mock data | integration | `pytest tests/test_endpoint.py -x` | ❌ Wave 0 |

### Sampling Rate

- **Per task commit:** `cd auth_service && pytest tests/test_signals.py -x -q`
- **Per wave merge:** `cd auth_service && pytest tests/ -v`
- **Phase gate:** Full suite green before `/gsd-verify-work`

### Wave 0 Gaps

- [ ] `auth_service/tests/__init__.py` — package marker
- [ ] `auth_service/tests/test_signals.py` — unit tests for all signal functions with synthetic DataFrame
- [ ] `auth_service/tests/test_endpoint.py` — FastAPI TestClient integration test for POST /signals/compute
- [ ] `auth_service/pytest.ini` — test config with testpaths and asyncio mode
- [ ] pytest install: `pip install pytest pytest-asyncio httpx` — httpx required for FastAPI TestClient

---

## Security Domain

`security_enforcement` is not set in config — treating as enabled.

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | No | N/A — signals endpoint is internal service-to-service call from .NET backend; not user-facing |
| V3 Session Management | No | No session state in signal computation |
| V4 Access Control | Yes (LOW) | Signal endpoint should validate caller — currently no auth on existing auth service endpoints; risk is LOW for MVP |
| V5 Input Validation | Yes | Validate `symbols` list: non-empty, max length (e.g., 50), valid ticker format |
| V6 Cryptography | No | No cryptographic operations |

### Known Threat Patterns for Stack

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| API key exposure in logs | Information Disclosure | Never log `access_key` or `api_token` params; use `params` dict (requests redacts in URL) |
| Symbol injection (e.g., `../../../../etc/passwd`) | Tampering | Validate symbols match `^[A-Z]{1,10}$` regex before passing to APIs |
| SSRF via MarketStack URL override | Elevation of Privilege | Hardcode API base URL; never accept it from request input |
| Rate limit exhaustion by caller | DoS | Limit `symbols` list length; return 400 for > N symbols |

---

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| TA-Lib (C extension) | pandas-ta (pure Python) | 2022-2023 | No compilation needed in Docker |
| NLTK VADER | vaderSentiment standalone | 2018 | Zero corpus downloads |
| MarketStack v1 | MarketStack v2 | June 2025 | v1 sunset — verify which works for user's key |

**Deprecated/outdated:**
- MarketStack v1 API (`/v1/eod`): sunset June 30, 2025 per official docs. Try v1 first (may still respond for existing keys during grace period); v2 uses same parameters.
- `pandas-ta` versions < 0.4.x: required Python < 3.12; current release requires Python >=3.12 which matches the existing Dockerfile base image.

---

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | Pandas rolling z-score pattern for volume anomaly | Pattern 5 | Low — standard pandas; would just need a one-line fix |
| A2 | `pct_change(5)` and `pct_change(20)` for momentum | Pattern 6 | Low — standard pandas; correct implementation of rate of change |
| A3 | Min-max normalization recommended for composite score | Pattern 7 | Low — decision is Claude's discretion; any bounded normalization is fine |
| A4 | Zone logic thresholds (RSI 30-50 bullish, RSI 70+ bearish) | Pattern 7 | Medium — these thresholds are conventional but locked in CONTEXT.md; risk is using wrong RSI boundary values |
| A5 | MACD tanh normalization formula | Pattern 7 | Medium — alternative is simpler sign-based scoring (positive=0.75, negative=0.25, zero=0.5) |
| A6 | TheNewsAPI `search=SYMBOL + categories=business` produces relevant results | Pattern 4 | Medium — ticker search quality is unverified; short tickers (e.g., "F" for Ford) will match many non-financial articles |
| A7 | MarketStack `adj_close` values vs `close` for indicator accuracy | Architecture | Low — adjusted values preferred for split/dividend accuracy; either works for indicators |

---

## Open Questions

1. **MarketStack v1 vs v2 for existing API key**
   - What we know: v1 was sunset June 2025; v2 is current
   - What's unclear: Whether the user's existing `MARKETSTACK_KEY` works with v1 (legacy grace) or requires v2 URL
   - Recommendation: Wave 0 task — test `GET /v1/eod?access_key=...&symbols=AAPL&limit=1` and `GET /v2/eod?...` with real key; use whichever responds with data

2. **TheNewsAPI ticker search quality for obscure symbols**
   - What we know: `search=AAPL` will match articles mentioning "AAPL"; `search=F` for Ford will match many non-Ford articles
   - What's unclear: Whether the signal quality degrades significantly for 1-3 character ticker symbols
   - Recommendation: Acceptable for MVP; Phase 3 (Gemini) can weight sentiment lower for symbols where ticker is ambiguous

3. **MarketStack free tier request budget with watchlist**
   - What we know: Free tier = 100 requests/month; each symbol = 1 request
   - What's unclear: What tier the user is on; whether the 10 request/watchlist-analysis budget is acceptable
   - Recommendation: Document clearly in endpoint implementation; add a header or response field showing remaining API quota if MarketStack exposes it

4. **pandas-ta 0.4.71b0 is a beta release**
   - What we know: Latest release is 0.4.71b0 (pre-release); 0.3.x was last stable
   - What's unclear: Whether the beta has breaking changes vs 0.3.x
   - Recommendation: Pin to `pandas-ta==0.4.71b0` explicitly; test locally before Render deploy. Alternatively pin to `pandas-ta==0.3.14b0` (last 0.3.x) if beta proves unstable.

---

## Sources

### Primary (HIGH confidence)
- docs.apilayer.com/marketstack — MarketStack v1 EOD endpoint, parameters, response schema, deprecation notice [VERIFIED: WebFetch]
- thenewsapi.com/documentation — TheNewsAPI endpoint, search param, auth pattern, date range params [VERIFIED: WebFetch]
- PyPI: pandas-ta — version 0.4.71b0, Python >=3.12 requirement [VERIFIED: WebFetch pypi.org]
- PyPI: vaderSentiment — version 3.3.2 [VERIFIED: WebSearch PyPI sources]
- Existing `auth_service/Dockerfile` — `python:3.12-slim` base, structure [VERIFIED: file read]
- Existing `auth_service/main.py` — FastAPI patterns, Pydantic models, error handling [VERIFIED: file read]

### Secondary (MEDIUM confidence)
- pandas-ta-classic quickstart docs (xgboosted/pandas-ta-classic GitHub) — column naming, function signatures, lowercase column requirement [WebFetch verified against multiple search results]
- WebSearch results for pandas-ta column names — `RSI_14`, `MACD_12_26_9`, `BBL_20_2.0` patterns [Multiple sources agree]
- vaderSentiment official usage — `SentimentIntensityAnalyzer`, `polarity_scores()`, compound range [-1, 1] [Multiple sources agree]

### Tertiary (LOW confidence)
- MarketStack rate limits (100/month free tier) — from WebSearch, not from official rate limit docs page [Single search source]
- MarketStack v1 sunset date (June 30, 2025) — from docs.apilayer.com WebFetch [VERIFIED: Medium confidence — mentioned in deprecation notice]

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — all packages verified on PyPI with current versions
- Architecture patterns: HIGH — column names and API signatures verified from multiple sources
- MarketStack API: MEDIUM — docs fetched but v1 sunset creates uncertainty about which URL to use
- TheNewsAPI: HIGH — no ticker param confirmed from docs; search workaround documented
- Pitfalls: HIGH — most are code-level (column names, import names) verified from real sources
- Rate limits: LOW — single search source for 100/month free tier

**Research date:** 2026-11-23
**Valid until:** 2027-01-23 (stable libraries; TheNewsAPI and MarketStack may change endpoints)
