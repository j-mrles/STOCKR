---
phase: 07-ui-rebuild
reviewed: 2026-12-07T00:00:00Z
depth: standard
diff_base: 7c2311f517f805293deee0d1ac4566d18ad8c0be
scope: incremental (gap-closure plan 07-16: WR-01 / WR-02 / WR-03 from the prior review)
files_reviewed: 2
files_reviewed_list:
  - frontend/src/app/shared/stock-chart/stock-chart.component.ts
  - tests/settings-chart.spec.ts
findings:
  critical: 0
  warning: 1
  info: 5
  total: 6
status: issues_found
---

# Phase 7: Code Review Report (incremental, plan 07-16)

**Reviewed:** 2026-12-07
**Depth:** standard
**Files Reviewed:** 2
**Status:** issues_found
**Diff base:** 7c2311f5 (this report replaces the prior 07-REVIEW.md; the old version is in git history)

## Summary

This pass re-reviews `stock-chart.component.ts` and `tests/settings-chart.spec.ts` after gap-closure plan 07-16. That plan targeted the prior review's WR-01, WR-02 and WR-03. I also read `stock-chart.component.html` and `price-history.service.ts` to trace the load and error path.

### Disposition of the prior findings

| Prior finding | Status | Evidence |
|---|---|---|
| WR-01: emptying the input left a stuck spinner and stale series | **Resolved** | The empty-input branch of `loadAll()` (lines 192-199) now runs `loadedKey = null`, `loading.set(false)` and `clearSeries()`. `clearSeries()` is safe when `chart` is null. The `.chart-empty` condition `!loading() && stocks.length === 0` can now become true. Two new tests cover the mid-load and post-load cases through the real modal path. |
| WR-02: `loadedKey` committed before the load succeeds, so equal input never retried a failure | **Resolved** | `catchError` now sets `loadedKey = null` first (line 219). Retry stays input-driven (`ngOnChanges` or `setPeriod`), so there is no retry loop. Cancelled loads never reach `catchError`, because unsubscribing does not emit an error. The new WR-02 test pins exactly 2 batch requests and re-checks after 500 ms. |
| WR-03: `expect.poll(...).toBe(batchRequests(state))` evaluated its expected value once | **Resolved** | Line 166 is now `expect.poll(() => served === batchRequests(state) && batchRequests(state) >= 2, ...).toBe(true)`. Both counts are re-read on every poll. |

Prior findings in this component that remain open and unchanged:
- IN-01: the redundant `initialized` check on line 106.
- IN-02: the empty `catch {}` blocks in `clearSeries`.
- IN-03: the test-probe attributes shipped to production.

The prior review's other findings concern signal-deck and the font tests. They are out of scope for this pass.

No security issues or data-loss defects were found. One new robustness defect is present (WR-01 below). It sits on the same path as the fixed bugs: a stuck spinner with no retry. The remaining items are minor.

## Warnings

### WR-01: An exception inside the `subscribe` callback bypasses `catchError`, leaving a stuck spinner, no retry, and leaked series

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:225-263`
**Issue:** `catchError` is upstream of `subscribe`, so it only covers HTTP and `map` errors. Everything in the `next` handler runs outside it. That includes `batchResults[stock.symbol]`, `data.prices.filter(...)`, `data.prediction.map(...)`, `addSeries` and `setData`. Several inputs can make that code throw:
- `price-history.service.ts:50` does `map(r => r.results)`. A 200 response without `results` yields `undefined`, and `batchResults[stock.symbol]` throws a TypeError.
- A per-symbol payload missing `prices` or `prediction` throws on `.filter` or `.map`.
- `setData` can throw on unordered or duplicate times. `predData` starts with the last price point, so a prediction whose first `time` equals it risks a duplicate-time assertion. I could not confirm whether the production build of lightweight-charts enforces this.

When the handler throws, three things go wrong:
1. `loading.set(false)` on line 262 never runs, so the spinner stays up. This is the same symptom WR-01 just fixed, via a different route.
2. `loadedKey` stays committed, so equal input never retries. This is the same symptom WR-02 just fixed.
3. `priceSeries` and `predSeries` are added to the chart (lines 235-243), but `seriesMap.push` (line 257) runs only after `setData`. If `setData` throws, the series are on the chart but not tracked. `clearSeries()` cannot remove them, so the next successful load draws duplicates. That is the G-07-4 defect class.

**Fix:** Make the build step fail through the same recovery path, and track each series as soon as it is created.
```ts
.pipe(
  map(batchResults => {
    if (!batchResults) throw new Error('empty batch response');
    return batchResults;
  }),
  catchError(() => { /* unchanged */ })
).subscribe(batchResults => {
  this.clearSeries();
  try {
    stocks.forEach((stock, idx) => {
      // ...addSeries x2, then:
      const entry = { symbol: stock.symbol, color, priceSeries, predSeries, visible };
      this.seriesMap.push(entry);          // track before setData so clearSeries can always remove it
      priceSeries.setData(priceData);
      predSeries.setData(predData);
    });
    this.chart?.timeScale().fitContent();
  } catch {
    this.loadedKey = null;
    this.clearSeries();
    this.error.set('Failed to load chart data.');
  } finally {
    this.syncSeriesProbe();
    this.loading.set(false);
  }
});
```
Also guard `data.prices ?? []` and `data.prediction ?? []`.

## Info

### IN-01: Redundant `initialized` check (carried over, unchanged)

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:101, 106`
**Issue:** The outer `if` on line 101 already requires `this.initialized`, so the repeat on line 106 is dead.
**Fix:** Drop `this.initialized &&` on line 106.

### IN-02: Empty `catch {}` in `clearSeries` is now on more paths (carried over)

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:171-172`
**Issue:** After 07-16, `clearSeries()` is also called from the empty-input and `catchError` branches. A `removeSeries` failure is swallowed. `seriesMap` is still emptied, so the component loses the handle on a series the chart still holds. Together with WR-01, an orphaned series can never be removed. The test-probe attributes (`data-series-count`, `data-series-titles`) also still ship to production (carried-over IN-03).
**Fix:** `console.warn` in the catch. As a fallback, remove everything the chart reports: `this.chart?.panes().forEach(p => p.getSeries().forEach(s => this.chart!.removeSeries(s)))`.

### IN-03: `visibleStocks` is dead code

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:80-83`
**Issue:** `visibleStocks` is declared but never referenced in the component, the template, or anywhere else under `frontend/src`. It is also a `computed` over a plain `@Input` (`this.stocks`), so it only recomputes when `stockToggles` changes. It would return stale data if someone starts using it.
**Fix:** Delete it. Also merge the duplicate `@angular/core` import on line 15 (`inject`) into the import block at lines 1-13.

### IN-04: A failed load leaves a blank chart with no user-visible message

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:221`, `stock-chart.component.html`
**Issue:** `error()` is set but never rendered (the plan scoped adding UI out on purpose). After a failed load the user sees an empty chart with no spinner and no explanation. With the WR-02 retry, a down backend now retries on every equal input re-emit, for example Home's 15 s quote refresh. The spinner flashes each time and there is still no message. This is accepted by the plan's threat model (T-07-37), but it is poor UX.
**Fix:** In a later UI plan, render `error()` in `.chart-empty` or a `role="alert"` line. `loadAll()` also never clears `error` on the empty-input branch.

### IN-05: Test coverage gaps and fixed sleeps around the 07-16 behaviour

**File:** `tests/settings-chart.spec.ts:303-309, 331-379`
**Issue:**
- Nothing tests the "next non-empty input must always load" claim from the empty-branch comment, that is, re-adding a symbol after emptying the list.
- The WR-02 test asserts `{ count: 0 }` after the 500, but no series existed beforehand. It cannot tell whether `clearSeries()` in `catchError` works, for example a failed period reload after a successful load.
- Negative assertions rely on `waitForTimeout(300)` and `waitForTimeout(500)`. That is acceptable for "no request occurs" checks, but they are timing-sensitive on slow CI.
- The overlap test (lines 160 and 284) swallows every `route.fulfill` error, not only the aborted-request case. A real fulfil failure would show up as a timeout instead of a clear error.

**Fix:**
- Add a test for failure after a successful load, where the second batch request returns 500 and the probe must read count 0.
- Add a test that re-adds a symbol after emptying the list and expects a new load.
- Narrow the catch blocks, for example by checking the error message.

---

_Reviewed: 2026-12-07_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
