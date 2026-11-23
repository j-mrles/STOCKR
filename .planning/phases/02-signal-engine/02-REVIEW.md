---
phase: 02-signal-engine
reviewed: 2026-11-23T00:00:00Z
depth: standard
files_reviewed: 9
files_reviewed_list:
  - auth_service/Dockerfile
  - auth_service/main.py
  - auth_service/pytest.ini
  - auth_service/requirements.txt
  - auth_service/signals.py
  - auth_service/tests/__init__.py
  - auth_service/tests/conftest.py
  - auth_service/tests/test_endpoint.py
  - auth_service/tests/test_signals.py
findings:
  critical: 1
  warning: 3
  info: 3
  total: 7
status: issues_found
---

# Phase 02: Code Review Report

**Reviewed:** 2026-11-23T00:00:00Z
**Depth:** standard
**Files Reviewed:** 9
**Status:** issues_found

## Summary

Reviewed the signal engine implementation — `signals.py`, `main.py`, test suite, and supporting configuration. The core signal computation logic (indicators, normalization, composite scoring) is well-structured and correctly implemented. Test coverage is solid for pure functions and endpoint happy/sad paths. Several issues require attention: one critical security concern in the login error handler, a CORS misconfiguration on an auth service, dead code in the `compute_signals` endpoint, and missing version pins in requirements.

---

## Critical Issues

### CR-01: Raw Exception Message Exposed in Login Error Response

**File:** `auth_service/main.py:155-158`
**Issue:** The login exception handler returns `f"Login error: {error_msg}"` where `error_msg = str(e)`. Exceptions from `robin_stocks` can embed the username, HTTP response bodies from Robinhood's API, or OAuth error details in their string representation. These are returned verbatim to the client and will appear in network responses visible to browser devtools, proxies, and logs.

**Fix:**
```python
# Before:
return LoginResponse(
    success=False,
    message=f"Login error: {error_msg}"
)

# After:
logger.error("Login failed for user %s: %s", request.username, error_msg)
return LoginResponse(
    success=False,
    message="Login failed. Please check your credentials and try again."
)
```

---

## Warnings

### WR-01: CORS Wildcard on an Auth Service

**File:** `auth_service/main.py:35-40`
**Issue:** `allow_origins=["*"]` permits any origin to make cross-origin requests to this service. Because this service handles Robinhood credentials and bearer tokens, a wildcard CORS policy means malicious pages can make direct requests to it from a user's browser. Even without `allow_credentials=True`, this expands the attack surface unnecessarily for an internal auth microservice.

**Fix:** Restrict origins to known consumer domains (e.g., the Angular frontend on Netlify and localhost for dev):
```python
ALLOWED_ORIGINS = os.environ.get(
    "CORS_ORIGINS",
    "http://localhost:4200,http://localhost:5100"
).split(",")

app.add_middleware(
    CORSMiddleware,
    allow_origins=ALLOWED_ORIGINS,
    allow_methods=["POST", "GET"],
    allow_headers=["Content-Type", "Authorization"],
)
```

### WR-02: Dead Code Branch in `compute_signals` — Indicators Always Pre-Computed

**File:** `auth_service/main.py:298-299`
**Issue:** The check `if "RSI_14" not in df.columns` on line 298 is unreachable in practice. `has_sufficient_data` on line 286 calls `compute_indicators(df)` as a side-effect (via `signals.py:126-127`) whenever indicators are absent. If `has_sufficient_data` returns `True`, the indicators are already appended to `df`. The dead branch on lines 298-299 silently discards the return value of `compute_indicators` and suggests the author was uncertain about the execution path, which could mislead future maintainers.

**Fix:** Remove the dead branch and add a comment clarifying that `has_sufficient_data` guarantees indicators are present:
```python
# has_sufficient_data() computes indicators as a side-effect; they are
# guaranteed present in df after a True return.
last = df.iloc[-1]
```

### WR-03: `fetch_ohlcv` Silently Returns `None` on All Errors — Callers Cannot Distinguish API Errors from No-Data

**File:** `auth_service/signals.py:68-71`
**Issue:** The bare `except Exception` on line 68 catches everything — network timeouts, 401 Unauthorized, 429 rate-limit errors, JSON parse failures — and returns `None`. In `main.py`, a `None` return from `fetch_ohlcv` falls through `has_sufficient_data` and produces `signal="insufficient_data"` with reason `"less than 250 bars available (got 0)"`. An API key expiry or rate-limit hit is silently reported to clients as a data gap rather than a service error. This masks operational failures and makes debugging difficult.

**Fix:** Log the exception type at minimum, and distinguish transient errors from true data gaps:
```python
except requests.exceptions.HTTPError as e:
    logger.error(
        "MarketStack HTTP error for %s: status=%s",
        symbol, e.response.status_code if e.response else "unknown"
    )
    return None
except Exception as e:
    logger.error("MarketStack request failed for %s: %s", symbol, type(e).__name__)
    return None
```

---

## Info

### IN-01: Unpinned Dependencies in requirements.txt

**File:** `auth_service/requirements.txt:1-5,9-12`
**Issue:** `fastapi`, `uvicorn`, `robin_stocks`, `pytest`, `pytest-mock`, `requests-mock`, and `httpx` have no version constraints. Only `pandas`, `numpy`, `pandas-ta-classic`, `vaderSentiment`, and `requests` are pinned. Unpinned dependencies allow silent breaking changes on `pip install`. This is especially risky for `robin_stocks` (which wraps a private API and breaks frequently on upstream changes) and `fastapi` (which has had breaking changes between minor versions).

**Fix:** Pin all dependencies to at least a minimum compatible version, e.g.:
```
fastapi>=0.111,<0.120
uvicorn[standard]>=0.29,<0.35
robin_stocks>=2.1,<3.0
pytest>=8.0,<9.0
pytest-mock>=3.14,<4.0
requests-mock>=1.12,<2.0
httpx>=0.27,<0.29
```

### IN-02: `fetch_ohlcv` Not Tested in Isolation in `test_signals.py`

**File:** `auth_service/tests/test_signals.py`
**Issue:** `fetch_ohlcv` is exercised only through the endpoint integration tests in `test_endpoint.py` (via `patch("signals.requests.get")`). There are no unit tests for `fetch_ohlcv`'s symbol validation, `adj_close` substitution, date parsing, or the `< bars` early-return branch. Edge cases like a response with `adj_close` column or an empty `data` array are not covered.

**Fix:** Add unit tests in `test_signals.py` using `requests_mock` or `pytest-mock` to cover:
- Symbol validation raises `ValueError` for invalid symbols
- `adj_close` column replaces `close` when present
- Fewer-than-250 bars returns `None`
- HTTP error returns `None`

### IN-03: `test_signals_compute_missing_api_key` Has an Overly Permissive Assertion

**File:** `auth_service/tests/test_endpoint.py:170-174`
**Issue:** The test asserts that any of three outcomes is acceptable: `400`, `500`, or `200` with `insufficient_data`. This means the test passes even if the endpoint silently returns `200/ok` with a composite score (which would be a real bug). The intended contract is that a missing `MARKETSTACK_KEY` returns `500`.

**Fix:** Narrow the assertion to match the documented contract (line 277 of `main.py`):
```python
# The endpoint raises HTTP 500 when MARKETSTACK_KEY is not configured
assert response.status_code == 500
body = response.json()
assert "MARKETSTACK_KEY" in body.get("detail", "")
```

---

_Reviewed: 2026-11-23T00:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
