---
phase: 02-signal-engine
plan: 02
subsystem: auth_service/signals.py
tags: [signals, sentiment, vader, thenewsapi, composite-scoring, python]
dependency_graph:
  requires: ["02-01"]
  provides: ["02-03"]
  affects: ["auth_service/signals.py"]
tech_stack:
  added: ["vaderSentiment==3.3.2", "TheNewsAPI REST API"]
  patterns: ["VADER sentiment averaging", "tanh normalization", "zone-based RSI scoring", "weighted composite scoring"]
key_files:
  created: []
  modified:
    - auth_service/signals.py
    - auth_service/tests/test_signals.py
    - auth_service/tests/conftest.py
decisions:
  - "VADER analyzer instantiated once at module level (_analyzer) to avoid lexicon reload overhead per call"
  - "fetch_news_headlines returns empty list on any error or missing API key — sentiment gracefully falls back to 0.0"
  - "RSI zone logic: 30-50 + MACD positive = 0.75 (bullish recovery); >70 = 0.1 (overbought); <30 = 0.3 (oversold risky); else = 0.5 (neutral)"
  - "Composite weights locked: RSI(25%) + MACD(25%) + volume(20%) + momentum(20%) + sentiment(10%)"
metrics:
  duration: "~15 minutes"
  completed: "2026-11-23"
  tasks_completed: 2
  files_modified: 3
---

# Phase 02 Plan 02: Sentiment and Composite Scoring Summary

**One-liner:** VADER sentiment scoring from TheNewsAPI headlines plus weighted composite signal (RSI+MACD+volume+momentum+sentiment) added to signals.py, bringing the module to 13 exported functions.

## What Was Built

Extended `auth_service/signals.py` with two categories of new functions:

**Sentiment pipeline (SIG-03):**
- `fetch_news_headlines(symbol, api_key)` — fetches up to 50 recent articles from TheNewsAPI `/v1/news/all` with 48-hour lookback, returning `title + description` strings. Returns empty list on any error or missing key.
- `compute_sentiment(headlines)` — averages VADER compound scores across headlines, returns `0.0` for empty list.

**Normalization + composite scoring (SIG-04):**
- `normalize_rsi(rsi, macd_hist)` — zone-based: 0.75 (bullish recovery), 0.1 (overbought), 0.3 (oversold), 0.5 (neutral)
- `normalize_macd(macd_hist)` — tanh scaling to [0, 1]
- `normalize_volume_zscore(z)` — clamp [-3, 3] then scale to [0, 1]
- `normalize_momentum(mom_20)` — clamp [-10%, +10%] then scale to [0, 1]
- `normalize_sentiment(compound)` — shift [-1, 1] to [0, 1]
- `compute_composite(rsi_score, macd_score, vol_score, mom_score, sent_score)` — weighted sum returning [0.0, 1.0]

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 | Add sentiment/composite test cases (TDD RED) | 5c46e471 | auth_service/tests/test_signals.py, auth_service/tests/conftest.py |
| 2 | Implement sentiment/composite functions (TDD GREEN) | 68b500e6 | auth_service/signals.py |

## Verification Results

- `python -m pytest tests/test_signals.py -x -v` — 27 passed, 0 failed
- `grep -c "^def " auth_service/signals.py` — 13 functions
- `from signals import compute_sentiment, compute_composite, normalize_rsi, fetch_news_headlines` — imports ok
- `grep "0.25 * rsi_score" auth_service/signals.py` — composite weights present
- `grep "SentimentIntensityAnalyzer" auth_service/signals.py` — VADER instantiated at module level

## Deviations from Plan

None — plan executed exactly as written.

## Threat Mitigations Applied

| Threat ID | Mitigation |
|-----------|-----------|
| T-02-04 | `fetch_news_headlines` logs only symbol name and article count, never the `api_token` parameter value |
| T-02-07 | `fetch_news_headlines` returns empty list immediately if `api_key` is falsy, preventing unauthenticated requests |

## Known Stubs

None. All functions return computed values. `fetch_news_headlines` requires a live `THENEWSAPI_KEY` for real data but gracefully returns `[]` without it, which flows to `compute_sentiment` returning `0.0` — the neutral fallback per locked decision.

## Self-Check: PASSED

- FOUND: auth_service/signals.py
- FOUND: auth_service/tests/test_signals.py
- FOUND: auth_service/tests/conftest.py
- FOUND commit: 5c46e471 (TDD RED — test stubs)
- FOUND commit: 68b500e6 (TDD GREEN — implementation)
