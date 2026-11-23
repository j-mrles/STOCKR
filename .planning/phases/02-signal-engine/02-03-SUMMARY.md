---
phase: 02-signal-engine
plan: 03
subsystem: auth_service/main.py
tags: [signals, fastapi, endpoint, pydantic, dockerfile, tdd, integration-tests]
dependency_graph:
  requires: ["02-01", "02-02"]
  provides: ["03-01"]
  affects: ["auth_service/main.py", "auth_service/Dockerfile", "auth_service/tests/test_endpoint.py"]
tech_stack:
  added: []
  patterns: ["FastAPI TestClient integration tests", "Pydantic response models", "SYMBOL_PATTERN regex validation", "composite score descending sort"]
key_files:
  created:
    - auth_service/tests/test_endpoint.py
  modified:
    - auth_service/main.py
    - auth_service/Dockerfile
decisions:
  - "Generic 'processing error' message used in HTTP responses; full exception string goes only to logger (T-02-10)"
  - "MARKETSTACK_KEY missing returns HTTP 500 (server misconfiguration); missing THENEWSAPI_KEY returns empty headlines and 0.0 sentiment (graceful fallback)"
  - "insufficient_data symbols included in response body ordered last (composite_score=-1.0 sort key), not as HTTP errors"
metrics:
  duration: "~20 minutes"
  completed: "2026-11-23"
  tasks_completed: 2
  files_modified: 3
---

# Phase 02 Plan 03: Signal Endpoint and Dockerfile Summary

**One-liner:** POST /signals/compute endpoint wired into main.py with Pydantic models, symbol validation, composite scoring, and descending-order response; Dockerfile updated to copy signals.py; 34 tests green.

## What Was Built

### POST /signals/compute endpoint (SIG-01 through SIG-05)

Added to `auth_service/main.py`:

**Pydantic models:**
- `SignalRequest` — `symbols: list[str]`
- `IndicatorData` — 15 nullable float fields (rsi, macd, macd_histogram, macd_signal, bb_upper/middle/lower, ema_20/50, sma_50/200, volume_zscore, momentum_5d/20d, sentiment_score)
- `SymbolSignal` — `symbol`, `signal` ("ok" / "insufficient_data"), `composite_score`, `indicators`, `reason`
- `SignalResponse` — `symbols: list[SymbolSignal]`

**Input validation (T-02-08, T-02-09):**
- `SYMBOL_PATTERN = re.compile(r"^[A-Z]{1,10}$")` applied to every symbol before any external call
- Empty list → HTTP 400
- More than 50 symbols → HTTP 400
- Symbol failing regex → HTTP 400

**Per-symbol processing loop:**
- `fetch_ohlcv` → `has_sufficient_data` → extract last-row indicators → `compute_volume_zscore` / `compute_momentum` → `fetch_news_headlines` / `compute_sentiment` → normalize → `compute_composite`
- `insufficient_data` path produces first-class `SymbolSignal` object (not HTTP error)

**Ordering:** `results.sort(key=lambda r: r.composite_score if r.composite_score is not None else -1.0, reverse=True)`

### Dockerfile update

Changed `COPY main.py .` to `COPY main.py signals.py ./` so the signals module is available in the container. Added `ENV PYTHONDONTWRITEBYTECODE=1` and `ENV PYTHONUNBUFFERED=1` per container best practices.

### Integration tests (`auth_service/tests/test_endpoint.py`)

7 tests using `FastAPI TestClient` with `@patch("signals.requests.get")`:
- `test_signals_compute_valid` — 200 response, signal=ok, composite_score in [0,1]
- `test_signals_compute_insufficient_data` — 50-bar mock → signal=insufficient_data, composite_score=null
- `test_signals_compute_empty_symbols` — 400
- `test_signals_compute_invalid_symbol` — 400 for "123bad"
- `test_signals_compute_too_many_symbols` — 400 for 51 symbols
- `test_signals_compute_ordering` — composite_score descending verified
- `test_signals_compute_missing_api_key` — 500 when MARKETSTACK_KEY absent

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 (RED) | Add failing integration tests | 04373a91 | auth_service/tests/test_endpoint.py |
| 1 (GREEN) | Implement POST /signals/compute endpoint | 8578095e | auth_service/main.py |
| 2 | Update Dockerfile to copy signals.py | 5beac93a | auth_service/Dockerfile |

## Verification Results

- `python -m pytest tests/ -v` — 34 passed, 0 failed (27 unit + 7 integration)
- `grep "signals/compute" auth_service/main.py` — endpoint present
- `grep "COPY main.py signals.py" auth_service/Dockerfile` — both files in image
- `grep -c "class.*BaseModel" auth_service/main.py` — 6 models
- Existing routes (/health, /auth/login, /auth/logout, /auth/portfolio, /auth/positions) unchanged

## Deviations from Plan

None — plan executed exactly as written.

## Threat Mitigations Applied

| Threat ID | Mitigation |
|-----------|-----------|
| T-02-08 | `SYMBOL_PATTERN = re.compile(r"^[A-Z]{1,10}$")` applied before any external API call; invalid symbols return HTTP 400 |
| T-02-09 | `len(request.symbols) > 50` check raises HTTP 400; each symbol costs exactly 1 MarketStack + 1 TheNewsAPI call |
| T-02-10 | Exception handler appends generic `"processing error"` to response; `logger.error(symbol, str(e))` for internal diagnostics only |
| T-02-11 | Accepted — no auth on signal endpoint for MVP; Phase 6 scheduler gates access |
| T-02-12 | `COPY main.py signals.py ./` — test files and conftest excluded from Docker image |

## Known Stubs

None. All response fields are computed from live (mocked in tests) data. `fetch_news_headlines` falls back to `[]` / `0.0` sentiment when `THENEWSAPI_KEY` is absent — documented graceful fallback, not a stub.

## Threat Flags

None. No new network endpoints, auth paths, or schema changes beyond what was planned.

## Self-Check: PASSED

- FOUND: auth_service/main.py (contains @app.post("/signals/compute"))
- FOUND: auth_service/tests/test_endpoint.py (7 integration tests)
- FOUND: auth_service/Dockerfile (COPY main.py signals.py ./)
- FOUND commit: 04373a91 (TDD RED — integration test stubs)
- FOUND commit: 8578095e (TDD GREEN — endpoint implementation)
- FOUND commit: 5beac93a (Dockerfile update)
