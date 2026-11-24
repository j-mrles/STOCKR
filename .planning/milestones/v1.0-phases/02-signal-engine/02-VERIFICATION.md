---
phase: 02-signal-engine
verified: 2026-11-23T20:30:00Z
status: passed
score: 5/5 must-haves verified
overrides_applied: 0
re_verification: false
---

# Phase 2: Signal Engine Verification Report

**Phase Goal:** The Python auth service computes a full set of technical indicators and a news sentiment score for every symbol on the user's watchlist and returns a structured signal payload.
**Verified:** 2026-11-23T20:30:00Z
**Status:** PASSED
**Re-verification:** No — initial verification

---

## Goal Achievement

### Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | POST /signals/compute returns RSI, MACD, Bollinger Bands upper/lower/mid, EMA-20, EMA-50, SMA-50, SMA-200 for each symbol using 250 bars of OHLCV data | VERIFIED | `main.py:250` — endpoint calls `compute_indicators` which runs all 7 `df.ta.*` calls producing the 11 required columns; `test_compute_indicators_adds_all_columns` asserts all present and non-NaN; MarketStack fetch requests `bars=250` with `limit=250` |
| 2 | Response includes volume z-score and 5-day and 20-day price momentum for each symbol | VERIFIED | `signals.py:91-112` — `compute_volume_zscore` (20-day rolling) and `compute_momentum` (5d + 20d pct_change) both implemented and wired into the endpoint's `IndicatorData` response as `volume_zscore`, `momentum_5d`, `momentum_20d` |
| 3 | Response includes VADER-based sentiment score from TheNewsAPI headlines with 48-hour lookback | VERIFIED | `signals.py:139-187` — `fetch_news_headlines` calls `THENEWSAPI_BASE/news/all` with `published_after=(now - 48hr)`, returns headlines to `compute_sentiment` which averages VADER compound scores; `SentimentIntensityAnalyzer` instantiated at module level; wired into endpoint as `sentiment_score` |
| 4 | Each symbol carries composite signal score; payload ordered highest to lowest composite score | VERIFIED | `signals.py:251-270` — `compute_composite` applies locked weights RSI(25%) + MACD(25%) + volume(20%) + momentum(20%) + sentiment(10%); `main.py:373-376` — `results.sort(key=..., reverse=True)`; `test_composite_score_weights` asserts exact weight match; `test_signals_compute_ordering` asserts descending order |
| 5 | Symbols failing 250-bar minimum or NaN guard returned with signal: insufficient_data | VERIFIED | `signals.py:115-136` — `has_sufficient_data` returns `(False, reason)` when `len(df) < 250` or last-row SMA_200/RSI_14/MACD_12_26_9 is NaN; endpoint at `main.py:286-295` builds first-class `SymbolSignal` with `signal="insufficient_data"`, `composite_score=null`; `test_signals_compute_insufficient_data` confirms |

**Score:** 5/5 truths verified

---

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `auth_service/signals.py` | Core signal computation functions | VERIFIED | 271 lines, 13 functions: `fetch_ohlcv`, `compute_indicators`, `compute_volume_zscore`, `compute_momentum`, `has_sufficient_data`, `fetch_news_headlines`, `compute_sentiment`, `normalize_rsi`, `normalize_macd`, `normalize_volume_zscore`, `normalize_momentum`, `normalize_sentiment`, `compute_composite` |
| `auth_service/main.py` | POST /signals/compute endpoint | VERIFIED | Endpoint at line 250 with full Pydantic models (SignalRequest, IndicatorData, SymbolSignal, SignalResponse), input validation, per-symbol processing loop, descending sort |
| `auth_service/Dockerfile` | Copies signals.py alongside main.py | VERIFIED | `COPY main.py signals.py ./` on line 11; `FROM python:3.12-slim`; `ENV PYTHONUNBUFFERED=1` and `ENV PYTHONDONTWRITEBYTECODE=1` |
| `auth_service/tests/test_signals.py` | 27 unit tests for signal functions | VERIFIED | 27 test functions covering all core signal functions from plans 01 and 02; all pass |
| `auth_service/tests/test_endpoint.py` | 7 integration tests | VERIFIED | 7 tests using FastAPI TestClient with mocked MarketStack and TheNewsAPI; all pass |
| `auth_service/requirements.txt` | Updated with pandas, pandas-ta, numpy, vaderSentiment, requests | VERIFIED | `pandas>=2.0`, `numpy>=1.26`, `pandas-ta-classic>=0.9.0` (fork — identical API, Python 3.14 compatible), `vaderSentiment==3.3.2`, `requests>=2.31` |

---

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| `signals.py` | `pandas_ta` | `df.ta.rsi()`, `df.ta.macd()`, `df.ta.bbands()`, `df.ta.ema()`, `df.ta.sma()` | WIRED | Lines 81-87 in `compute_indicators`; `import pandas_ta as ta` resolves via venv symlink from `pandas-ta-classic` |
| `signals.py` | `vaderSentiment` | `SentimentIntensityAnalyzer().polarity_scores(h)['compound']` | WIRED | Line 14 imports `SentimentIntensityAnalyzer`; line 25 instantiates `_analyzer` at module level; line 186 calls `.polarity_scores()` |
| `signals.py` | `TheNewsAPI` | `requests.get(THENEWSAPI_BASE/news/all)` | WIRED | `THENEWSAPI_BASE = "https://api.thenewsapi.com/v1"` at line 24; called at line 162 with 48hr `published_after` param |
| `signals.py:compute_composite` | `signals.py:normalize_*` | Weighted sum of normalized sub-scores | WIRED | Lines 264-270: `0.25*rsi_score + 0.25*macd_score + 0.20*vol_score + 0.20*mom_score + 0.10*sent_score` |
| `main.py` | `signals.py` | `from signals import ...` (13 functions) | WIRED | Lines 15-29 of `main.py` import all 13 functions; each is called in the per-symbol processing loop |
| `main.py:POST /signals/compute` | `signals.py:fetch_ohlcv` | Per-symbol OHLCV fetch loop | WIRED | Line 283 `df = fetch_ohlcv(symbol, marketstack_key)` |
| `main.py:POST /signals/compute` | `signals.py:compute_composite` | Composite score per symbol | WIRED | Line 334 `composite = compute_composite(rsi_score, macd_score, vol_score, mom_score, sent_score)` |
| `auth_service/Dockerfile` | `signals.py` | `COPY` directive | WIRED | Line 11: `COPY main.py signals.py ./` |
| `tests/test_signals.py` | `signals.py` | `from signals import ...` | WIRED | Lines 5-18 import all functions being tested |
| `tests/test_endpoint.py` | `main.py` | `from main import app` | WIRED | Line 14 of test_endpoint.py |

---

### Data-Flow Trace (Level 4)

| Artifact | Data Variable | Source | Produces Real Data | Status |
|----------|---------------|--------|--------------------|--------|
| `main.py:compute_signals` | `df` (OHLCV DataFrame) | `fetch_ohlcv` → MarketStack `/v1/eod` | Yes — real HTTP GET with `limit=250` bars, parses `data[]` array | FLOWING |
| `main.py:compute_signals` | `headlines` (news list) | `fetch_news_headlines` → TheNewsAPI `/v1/news/all` | Yes — real HTTP GET with 48hr lookback, parses `data[]` articles; falls back to `[]` on missing key | FLOWING |
| `main.py:compute_signals` | `composite` (float) | `compute_composite(normalize_*(...)...)` | Yes — derived from real indicator values extracted from `df.iloc[-1]` | FLOWING |
| `main.py:compute_signals` | `results` (SymbolSignal list) | Per-symbol processing loop, sorted by composite_score | Yes — no hardcoded values in response path; insufficient_data path explicitly returns `composite_score=None` | FLOWING |

---

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| All 34 tests pass (27 unit + 7 integration) | `python -m pytest tests/ -v` | `34 passed, 4 warnings in 1.81s` | PASS |
| All 13 signal functions importable | `python -c "from signals import ..."` | `all 13 imports ok` | PASS |
| Input validation rejects empty list | `POST /signals/compute` with `{"symbols": []}` | HTTP 400 | PASS |
| Input validation rejects invalid symbol | `POST /signals/compute` with `{"symbols": ["123bad"]}` | HTTP 400 | PASS |
| Input validation rejects >50 symbols | `POST /signals/compute` with 51 symbols | HTTP 400 | PASS |
| Composite weights match locked decision | `compute_composite(0.75, 0.6, 0.8, 0.7, 0.5)` | `0.25*rsi + 0.25*macd + 0.20*vol + 0.20*mom + 0.10*sent` exact match | PASS |
| RSI zone logic (bullish/bearish/oversold/neutral) | `normalize_rsi(40, 0.5)=0.75`, `normalize_rsi(75, 0.5)=0.1`, `normalize_rsi(25, 0.5)=0.3`, `normalize_rsi(55, 0.5)=0.5` | All 4 correct | PASS |
| 48-hour lookback wired in fetch_news_headlines | `inspect.getsource` check for `hours=48` | Present in source | PASS |

---

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|-------------|-------------|-------------|--------|----------|
| SIG-01 | 02-01, 02-03 | RSI, MACD, Bollinger Bands, EMA/SMA computed daily | SATISFIED | `compute_indicators` in `signals.py` appends all 11 columns via pandas-ta; wired to endpoint in `main.py` |
| SIG-02 | 02-01, 02-03 | Volume anomaly and price momentum computed daily | SATISFIED | `compute_volume_zscore` (20d rolling z-score) and `compute_momentum` (5d + 20d pct_change) wired to endpoint `IndicatorData` |
| SIG-03 | 02-02, 02-03 | News sentiment (VADER, 48hr lookback) | SATISFIED | `fetch_news_headlines` (48hr published_after, TheNewsAPI) + `compute_sentiment` (VADER averaging) wired to endpoint `sentiment_score` |
| SIG-04 | 02-02, 02-03 | Composite signal score ranking watchlist by opportunity | SATISFIED | `compute_composite` with locked weights; endpoint sorts `results` by `composite_score` descending |
| SIG-05 | 02-01, 02-03 | 250-bar minimum with NaN guards; returns insufficient_data | SATISFIED | `has_sufficient_data` checks bar count and last-row NaN for SMA_200/RSI_14/MACD_12_26_9; endpoint returns first-class `insufficient_data` SymbolSignal |

All 5 SIG requirements satisfied. No orphaned requirements — all Phase 2 requirements (SIG-01 through SIG-05) are explicitly claimed across plans 01, 02, and 03.

---

### Anti-Patterns Found

No blockers or stubs detected.

| File | Pattern | Severity | Assessment |
|------|---------|----------|------------|
| `signals.py` | `return None` in `fetch_ohlcv` | INFO | Intentional error state — documented in plan as correct behavior when MarketStack returns insufficient bars or on request failure |
| `main.py` | `return 0.0` / `return []` in fallback paths | INFO | These are defined fallback values (missing THENEWSAPI_KEY → empty headlines → 0.0 sentiment), not stubs — the data path that leads to them is a valid operational mode |
| `requirements.txt` | `pandas-ta-classic>=0.9.0` instead of `pandas-ta>=0.3.14b0` | INFO | Documented deviation — pandas-ta-classic is an API-compatible fork required for Python 3.14 compatibility; identical `df.ta` API, resolved via venv symlink |

---

### Human Verification Required

None. All success criteria are verifiable programmatically. The full test suite (34 tests including 7 integration tests with mocked external APIs) covers all critical paths. Live API connectivity (MarketStack, TheNewsAPI) requires real credentials and cannot be verified without them, but this is a deployment concern, not a code correctness concern.

---

### Gaps Summary

No gaps. All 5 phase success criteria are verified against the actual codebase:

1. The endpoint exists at `POST /signals/compute` in `main.py` and returns all 11 required indicator fields (RSI, MACD, Bollinger Bands upper/lower/mid, EMA-20, EMA-50, SMA-50, SMA-200) alongside volume z-score, momentum, and sentiment.
2. Volume z-score (20-day rolling) and 5d/20d momentum are implemented and wired.
3. VADER sentiment via TheNewsAPI with 48-hour lookback is implemented and wired.
4. Composite score uses exact locked weights (RSI 25% + MACD 25% + volume 20% + momentum 20% + sentiment 10%) and the response is sorted descending.
5. `has_sufficient_data` enforces the 250-bar minimum and NaN guards; failing symbols return `signal: "insufficient_data"` as first-class response objects.

All 34 tests pass. No stubs. No orphaned requirements.

---

_Verified: 2026-11-23T20:30:00Z_
_Verifier: Claude (gsd-verifier)_
