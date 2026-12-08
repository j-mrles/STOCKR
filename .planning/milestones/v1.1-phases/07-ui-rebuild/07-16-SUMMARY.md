---
phase: 07-ui-rebuild
plan: 16
subsystem: ui
tags: [angular, lightweight-charts, rxjs, playwright, gap-closure]

requires:
  - phase: 07-ui-rebuild
    provides: "07-13 cancel-previous loadSub guard and loadedKey gate in StockChartComponent"
provides:
  - "loadAll() empty-input branch resets loading and clears series (WR-01)"
  - "catchError resets loadedKey so the next equal input retries a failed load (WR-02)"
  - "Deterministic served/issued sync in the G-07-4 overlap test (WR-03)"
  - "3 new regression tests in tests/settings-chart.spec.ts"
affects: [phase-07-verification, 07-VERIFICATION truth 17]

actuals:
  tokens: 6500
  tasks: 2
  commits: 5

plan_head_before: 060c4d1e23ff21eb1516569bc334326e31ef0e06
plan_head_after: ad3d0bd8e5d93204baa6a0f16ea5c914d8057318

tech-stack:
  added: []
  patterns:
    - "Gated route handlers (promise gate released in finally) to hold a request in flight while driving the real UI"

key-files:
  created: []
  modified:
    - frontend/src/app/shared/stock-chart/stock-chart.component.ts
    - tests/settings-chart.spec.ts

key-decisions:
  - "Fixed the empty-input branch inside loadAll() (not ngOnChanges), keeping the gate line and template untouched"
  - "WR-02 retry stays input-driven (ngOnChanges/setPeriod); catchError only resets the key, so no request loop is possible"

requirements-completed: [UI-C, UI-D]

duration: 20min
completed: 2026-12-07
status: complete
---

# Phase 7 Plan 16: Chart empty-input and failed-load recovery Summary

**StockChartComponent now ends the spinner and drops stale lines when its input empties (WR-01), and retries a failed load on the next equal input (WR-02); the overlap test syncs on both counts (WR-03).**

## What changed

- `stock-chart.component.ts`, empty-input branch of `loadAll()`: after `loadedKey = null` it now calls `loading.set(false)` and `clearSeries()`.
- `stock-chart.component.ts`, `catchError` in `loadAll()`: first statement is `this.loadedKey = null`, so an equal-input re-emit is not skipped by the `ngOnChanges` gate.
- `tests/settings-chart.spec.ts`: helpers `ONE_NVDA`, `DELETE_NVDA`, `removeLastSymbol`; tests for WR-01 (mid-load and post-load) and WR-02; the G-07-4 overlap sync is now `served === batchRequests(state) && batchRequests(state) >= 2` polled to `true` (WR-03).

## TDD evidence

| Test | RED failure (before fix) | GREEN | Batch requests observed |
|------|--------------------------|-------|-------------------------|
| chart clears the spinner when the last symbol is removed mid-load (WR-01) | `.chart-overlay` toHaveCount(0): Expected 0, Received 1 | pass | 1 (asserted still 1 after the 1Y click) |
| chart drops stale series when the last symbol is removed (WR-01) | probe poll: Received `{count: 2, perSymbol: {NVDA: 1}}`, expected count 0 | pass | 1 |
| chart retries a failed load when equal input re-emits (WR-02) | `expect.poll(batchRequests).toBe(2)`: Received 1 | pass | 2 (still 2 after 500ms, no retry loop) |

## Verification results

- `tests/settings-chart.spec.ts`: 12 passed (9 prior + 3 new).
- settings-chart + home.spec: 22 passed.
- settings-chart + shell + signal-deck + font-fallback: 51 passed, 0 failed, 0 skipped (font-fallback ran without skipping).
- `-g "/home @"` on screens + a11y: 7 passed.
- `bash tests/tools/audit-k-deck.sh`: `audit: clean`.
- Production build: exit clean, no `Error:` line; Initial total 726.15 kB (expected 500 kB budget Warning only). `frontend/dist/verify-final` removed.
- Protected-file diff vs `ab9a00ba`: empty. `git diff --name-only ab9a00ba HEAD -- frontend tests` lists only the two planned files.
- CHART_PALETTE hex literals: 8, unchanged.

## Commits

- 5c35cc84 test(07-16): failing WR-01 tests for removing the last chart symbol
- 5776bd92 fix(07-16): reset loading and clear series when the chart input empties (WR-01)
- e86527b0 test(07-16): failing WR-02 test for retrying a failed chart load
- a0aab715 fix(07-16): reset loadedKey when a chart load fails (WR-02)
- ad3d0bd8 test(07-16): poll served and issued batch counts together (WR-03)

Nothing was pushed. `main` is ahead of `origin/main` by the prior unpushed work plus these commits.

## Review findings

07-REVIEW.md findings WR-01, WR-02 and WR-03 are closed by this plan. The rows WR-01 and WR-02 in 07-REVIEW-DISPOSITION.md already read `fixed`, but they cite PR #44, which fixed an earlier review's signal-deck findings that used the same IDs. Re-running the disposition gate after this plan should record 07-16 as the source. The disposition file was not edited.

## Deviations from Plan

None - plan executed exactly as written.

## Known Stubs

None.

## Threat Flags

None. The only new request is a mocked `DELETE /api/watchlist/NVDA` inside tests, answered locally; every new test asserts `state.unexpected` is empty.

## Self-Check: PASSED

- stock-chart.component.ts and settings-chart.spec.ts modified and committed; all 5 commit hashes present in `git log`.
