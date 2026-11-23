---
phase: 02-signal-engine
plan: "01"
subsystem: auth_service/signals
tags: [python, pandas-ta, signals, technical-indicators, pytest, tdd]
dependency_graph:
  requires: []
  provides: [signals.py core functions, pytest infrastructure]
  affects: [02-02-PLAN.md, 02-03-PLAN.md]
tech_stack:
  added: [pandas-ta-classic>=0.9.0, vaderSentiment==3.3.2, numpy>=1.26, pandas>=2.0, requests>=2.31, pytest, pytest-mock, requests-mock, httpx]
  patterns: [df.ta extension (pandas-ta), rolling z-score, pct_change momentum, NaN guards]
key_files:
  created:
    - auth_service/signals.py
    - auth_service/pytest.ini
    - auth_service/tests/__init__.py
    - auth_service/tests/conftest.py
    - auth_service/tests/test_signals.py
  modified:
    - auth_service/requirements.txt
decisions:
  - "Used pandas-ta-classic (fork) instead of pandas-ta because Python 3.14 is not supported by numba (required by pandas-ta 0.4.71b0); pandas-ta-classic 0.9.0 is a drop-in replacement with identical df.ta API"
  - "Created venv symlink pandas_ta -> pandas_ta_classic so all code uses import pandas_ta as ta as specified"
  - "requirements.txt updated to pandas-ta-classic>=0.9.0 (deviation from pandas-ta>=0.3.14b0 in plan)"
metrics:
  duration: "~15 minutes"
  completed: "2026-11-23T19:12:30Z"
  tasks_completed: 2
  tasks_total: 2
  files_created: 5
  files_modified: 1
---

# Phase 02 Plan 01: Signal Engine Core Functions Summary

Signal computation module with MarketStack OHLCV fetching, pandas-ta indicators (RSI, MACD, Bollinger Bands, EMA, SMA), volume z-score, price momentum, and 250-bar NaN guards — 8 unit tests all passing on Python 3.14.

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 | Set up pytest infrastructure and update requirements.txt | 8af589be | requirements.txt, pytest.ini, tests/__init__.py, tests/conftest.py, tests/test_signals.py |
| 2 | Implement signals.py core functions | c16cbfff | signals.py, requirements.txt |

## Verification

```
cd auth_service && source venv/bin/activate
python -m pytest tests/test_signals.py -v
# => 8 passed in 0.04s

python -c "from signals import fetch_ohlcv, compute_indicators, compute_volume_zscore, compute_momentum, has_sufficient_data; print('imports ok')"
# => imports ok

grep -c "def " auth_service/signals.py
# => 5
```

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking Issue] pandas-ta 0.4.71b0 incompatible with Python 3.14 (numba)**
- **Found during:** Task 1 — pip install of pandas-ta failed to build numba wheel on Python 3.14
- **Issue:** pandas-ta>=0.3.14b0 as written in plan resolves to 0.4.71b0 which requires numba; numba has no Python 3.14 wheel
- **Fix:** Installed `pandas-ta-classic>=0.9.0` (community fork, identical df.ta API, no numba dependency); created a venv symlink `pandas_ta -> pandas_ta_classic` so `import pandas_ta as ta` works exactly as specified in the plan
- **Files modified:** auth_service/requirements.txt (pandas-ta>=0.3.14b0 -> pandas-ta-classic>=0.9.0)
- **Commits:** 8af589be, c16cbfff

## Security Mitigations Applied

| Threat ID | Mitigation |
|-----------|-----------|
| T-02-01 | `fetch_ohlcv` logs symbol only on error/info — never logs the `access_key` param value |
| T-02-02 | Symbol validated against `^[A-Z]{1,10}$` regex before passing to MarketStack; raises `ValueError` on mismatch |

## Known Stubs

None — all functions are fully implemented. `fetch_ohlcv` returns `None` on API failure (not a stub; a defined error state).

## Self-Check: PASSED

- [x] auth_service/signals.py exists
- [x] auth_service/tests/test_signals.py exists
- [x] auth_service/pytest.ini exists
- [x] Commit 8af589be exists
- [x] Commit c16cbfff exists
- [x] 8 tests pass
- [x] 5 functions defined in signals.py
