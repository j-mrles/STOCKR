---
phase: 02-signal-engine
fixed_at: 2026-11-23T20:19:18Z
review_path: .planning/phases/02-signal-engine/02-REVIEW.md
iteration: 1
findings_in_scope: 4
fixed: 4
skipped: 0
status: all_fixed
---

# Phase 02: Code Review Fix Report

**Fixed at:** 2026-11-23T20:19:18Z
**Source review:** .planning/phases/02-signal-engine/02-REVIEW.md
**Iteration:** 1

**Summary:**
- Findings in scope: 4
- Fixed: 4
- Skipped: 0

## Fixed Issues

### CR-01: Raw Exception Message Exposed in Login Error Response

**Files modified:** `auth_service/main.py`
**Commit:** f21c912b
**Applied fix:** Added `logger.error(...)` call to record the raw exception detail server-side, then replaced the client-facing `f"Login error: {error_msg}"` with the generic message `"Login failed. Please check your credentials and try again."` so exception contents from robin_stocks are never sent to the client.

### WR-01: CORS Wildcard on an Auth Service

**Files modified:** `auth_service/main.py`
**Commit:** c7d7ff8b
**Applied fix:** Introduced `ALLOWED_ORIGINS` derived from the `CORS_ORIGINS` environment variable (defaulting to `http://localhost:4200,http://localhost:5100`). Replaced `allow_origins=["*"]`, `allow_methods=["*"]`, and `allow_headers=["*"]` with the explicit allowlist, `["POST", "GET"]` methods, and `["Content-Type", "Authorization"]` headers. The production Netlify origin can be injected via the `CORS_ORIGINS` env var on Render at deploy time.

### WR-02: Dead Code Branch in `compute_signals` — Indicators Always Pre-Computed

**Files modified:** `auth_service/main.py`
**Commit:** afb8473f
**Applied fix:** Removed the unreachable `if "RSI_14" not in df.columns: compute_indicators(df)` block (lines 303-305 pre-fix). Replaced it with a comment explaining that `has_sufficient_data()` guarantees indicators are present in `df` after returning `True`, so the guard is unnecessary.

### WR-03: `fetch_ohlcv` Silently Returns `None` on All Errors

**Files modified:** `auth_service/signals.py`
**Commit:** 2e4c247a
**Applied fix:** Split the single bare `except Exception` into two clauses: `except requests.exceptions.HTTPError as e` logs the HTTP status code (without exposing the access key), and the fallback `except Exception as e` logs `type(e).__name__` so the error class (e.g., `Timeout`, `ConnectionError`) is visible in logs. Both branches continue to return `None` and neither logs request params.

---

_Fixed: 2026-11-23T20:19:18Z_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
