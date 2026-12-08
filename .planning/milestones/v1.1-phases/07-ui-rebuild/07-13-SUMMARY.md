---
phase: 07-ui-rebuild
plan: 13
subsystem: ui
tags: [angular, lightweight-charts, rxjs, playwright, gap-closure]
status: complete
gap_closure: true
gap_ids: [G-07-4]

requires:
  - phase: 07-ui-rebuild
    provides: "07-10 shared StockChartComponent on a cream card with CHART_PALETTE; 07-01 mocked Playwright harness"
provides:
  - "StockChartComponent.loadAll() is re-entrant: every new load unsubscribes the previous in-flight request (HttpClient aborts the XHR), and clear-and-rebuild happens inside the surviving callback from a captured snapshot of stocks and period"
  - "Identical-input skip: ngOnChanges reloads only when stocksKey(stocks) (symbol:compositeScore joined) differs from loadedKey; period changes and first view init still load unconditionally"
  - "data-series-count and data-series-titles probe on .chart-container, synced from chart.panes()[*].getSeries() (the chart's real series, not seriesMap)"
  - "4 G-07-4 regression tests in tests/settings-chart.spec.ts; stockPrice and priceHistory exported from tests/helpers/mock-api.ts"
affects: []

actuals:
  tokens: 3400
  tasks: 2
  commits: 4

plan_head_before: 74bf8eb48fd58eb3a6298175075e36894166a598
plan_head_after: 09dd9526018653b416a2a278c4dcc307142a720a

tech-stack:
  added: []
  patterns:
    - "Cancel-previous request guard: keep the Subscription, unsubscribe at the top of the load method and in ngOnDestroy"
    - "Content-keyed input skip in ngOnChanges so a host passing a fresh but equal array does not trigger work"
    - "DOM probe attributes for canvas-library state, because ngDevMode is off in this ng serve build and window.ng.getComponent is unavailable"

key-files:
  created: []
  modified:
    - frontend/src/app/shared/stock-chart/stock-chart.component.ts
    - frontend/src/app/shared/stock-chart/stock-chart.component.html
    - tests/settings-chart.spec.ts
    - tests/helpers/mock-api.ts

key-decisions:
  - "Both root-cause parts are fixed inside the shared chart component; home.component.ts and .html are untouched (git status on frontend/src/app/pages/home is empty), so any host benefits"
  - "The old synchronous clearSeries() before the request is removed: previous lines stay on screen under the loading scrim until new data lands, then are replaced in one step"
  - "catchError clears the series, sets 'Failed to load chart data.' verbatim and returns EMPTY"
  - "A failed load leaves loadedKey set, so the same inputs do not retry on their own; a period change or different symbols/scores retry"

patterns-established:
  - "Playwright overrides may race an aborted request: wrap route.fulfill in try/catch and count in finally"

requirements-completed: [UI-A, UI-C, UI-D]

coverage:
  - id: D1
    description: "Overlapping chart loads leave exactly one series set (one titled price series and one dashed projection per symbol); the newest load wins"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart keeps one series set when loads overlap (G-07-4)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Page load requests /api/prices/batch exactly once with no recommendation scores and at most twice when scores arrive; a quote refresh with equal symbols and scores does not reload"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart loads once when inputs do not change (G-07-4)"
        status: pass
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart reloads on score and period changes only (G-07-4)"
        status: pass
    human_judgment: false
  - id: D3
    description: "With 8 watchlist symbols, META and AMD included, every symbol has exactly one price series and one projection (16 series) at 1440 and 390"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart with 8 symbols shows each series once (G-07-4) @1440"
        status: pass
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart with 8 symbols shows each series once (G-07-4) @390"
        status: pass
    human_judgment: false
  - id: D4
    description: "Visual legibility of the 8-symbol last-value labels and the price scale at 390 and 1440 (label overlap is not asserted by any test)"
    requirement: UI-D
    verification: []
    human_judgment: true
    rationale: "Tests prove one series and one label source per symbol; whether the 8 labels read well on screen is a visual judgment left to UAT re-verification of G-07-4"

duration: 31 min
completed: 2026-12-07
---

# Phase 7 Plan 13: Chart duplicate series / load race (G-07-4) Summary

**The shared stock chart now cancels the previous in-flight history request on every new load and skips reloads for content-identical inputs, so each watchlist symbol is drawn once (one line, one dashed projection, one last-value label) at 4 and 8 symbols.**

## Performance

- **Duration:** 31 min
- **Started:** 2026-12-07T18:24Z (approx.)
- **Completed:** 2026-12-07T18:55Z
- **Tasks:** 2 (1 tracer, 1 auto), both TDD
- **Files modified:** 4

## Accomplishments

- Closed root-cause part 1: `loadAll()` was not re-entrant (series cleared synchronously, added inside an un-cancelled subscribe). It now unsubscribes `loadSub` first, snapshots `stocks` and `period`, and clears and rebuilds inside the surviving callback.
- Closed root-cause part 2: Home's `chartStocks` computed emits a new array on every `trendSnapshots`/`compositeScores` set. `ngOnChanges` now compares `stocksKey` against `loadedKey` and ignores equal content.
- Added a series probe (`data-series-count`, `data-series-titles`) read from the chart's actual panes, which is what makes duplicates observable in tests.

## Evidence

**RED, Task 1 (before the fix, overlap test):** `count: 24`, `perSymbol: { AAPL: 3, MSFT: 3, NVDA: 3, TSLA: 3 }`. Expected `count: 8` with 1 each. This is the tripled-label bug from the UAT.

**GREEN, Task 1:** overlap test passes with `count: 8` and 1 per symbol; 5/5 in the `chart` grep (which also matches the 2 settings tests by file name) pass.

**RED, Task 2 (batch requests on page load, before the skip):** 3 requests in every scenario.
- load-once test: expected 1, received 3
- score/period test: expected 2, received 3
- 8-symbol @1440 and @390: expected at most 2, received 3
Series counts were already correct in these tests because Task 1 had landed.

**GREEN, Task 2 (batch requests per test):**

| Test | /api/prices/batch requests |
|------|----------------------------|
| overlap (recs +300ms, batch +800ms) | at least 2 (loads genuinely overlap), final DOM 1 per symbol |
| loads once when inputs do not change | exactly 1 |
| reloads on score and period changes only | 2 after settle, 3 after clicking 1Y (last URL contains `period=1y`) |
| 8 symbols @1440 | at most 2, 16 series, META and AMD present |
| 8 symbols @390 | at most 2, 16 series, META and AMD present |

## Intended side effect

The 15s quote refresh no longer re-fetches chart history. The chart reloads only when symbols, composite scores or the period change. This also removes the 15s loading-scrim flash and zoom reset the debug session found. Before this plan, the per-tick reload only happened because of the identity churn above. Live prices on the chart therefore update on the next period change or symbol/score change, not every 15s; the chart history was never intended to be a live tick feed.

## Task Commits

| Task | Commit | Type | What |
|------|--------|------|------|
| 1 RED | 97aac388 | test | series probe plus failing overlap test (24 series, 3 per symbol) |
| 1 GREEN | 81952b16 | feat | cancel-previous load guard, rebuild inside surviving callback |
| 2 RED | ec1d332c | test | failing load-count and 8-symbol tests; export `stockPrice`/`priceHistory` |
| 2 GREEN | 09dd9526 | feat | `stocksKey`/`loadedKey` identical-input skip |

The SUMMARY/metadata commit follows these four.

## TDD Gate Compliance

RED (`test(07-13)`) precedes GREEN (`feat(07-13)`) for both tasks. Each RED failed on the target assertion for the planned behavior (series counts of 3 per symbol; request counts of 3 versus 1 or 2), not on syntax, discovery or fixture errors. No REFACTOR commits were needed.

## Verification

- `PW_PORT=4213 npx playwright test tests/settings-chart.spec.ts tests/home.spec.ts`: 19 passed (settings-chart 9: 2 settings, 2 existing chart, 1 overlap, 1 load-once, 1 reload, 2 eight-symbol).
- `-g "/home @"` on screens and a11y: 7 passed (screens /home @390 and @1440, a11y /home @390 and @1440, overflow /home @360/@768/@1024).
- `bash tests/tools/audit-k-deck.sh frontend/src/app/shared/stock-chart`: `audit: clean`.
- `CHART_PALETTE = [` appears once and the file holds exactly 8 hex literals.
- Production build to `dist/verify-07-13`: exit 0; only the expected 500 kB initial budget `Warning:` (725.08 kB), no `Error:`.
- Acceptance greps: `loadSub` 6 occurrences (needs 4), `data-series-titles` 1 and `data-series-count` 1 in the html, `Failed to load chart data.` 1, `loadedKey` 4 (needs 3), `function stocksKey` 1, exported `stockPrice`/`priceHistory` 2, Home directory unmodified.

## Deviations from Plan

None - plan executed exactly as written. Two notes on execution, neither a deviation:

- The plan's verify command `-g "/home @"` returns "No tests found" under Git Bash because MSYS rewrites the leading `/home` into a Windows path. Run with `MSYS_NO_PATHCONV=1` (done here). Worth adding to later plans' execution-environment notes.
- The TDD cycle split each task into a RED `test(...)` and a GREEN `feat(...)` commit, giving 4 commits for 2 tasks, as the TDD reference requires.

## Issues Encountered

None blocking. Python is not installed in this shell, so the file edits were made with the Edit tool instead of a scripted rewrite.

## Known Stubs

None. The probe attributes are live state, not placeholders.

## Threat Flags

None. `data-series-*` exposes only ticker symbols already rendered as toggle chips (T-07-30, accepted). New tests answer only GET routes and each asserts `state.unexpected` equals `[]` (T-07-31). No packages were added (T-07-SC).

## Next Phase Readiness

G-07-4 is closed at the code and test level. Re-verifying it visually in UAT (labels and price scale with 8 symbols at 390 and 1440) is the one human-judgment item (coverage D4). 07-14 and 07-15 are independent of this plan; this plan touched only the four files listed in its `files_modified`.

## Self-Check: PASSED

- FOUND: frontend/src/app/shared/stock-chart/stock-chart.component.ts, .html; tests/settings-chart.spec.ts; tests/helpers/mock-api.ts
- FOUND commits: 97aac388, 81952b16, ec1d332c, 09dd9526
- All task acceptance criteria and plan-level verification commands re-run and passing (see Verification).
