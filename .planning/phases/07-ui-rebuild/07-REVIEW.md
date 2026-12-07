---
phase: 07-ui-rebuild
reviewed: 2026-12-07T00:00:00Z
depth: standard
diff_base: 561a9e0e2333f2616039ab1030a210f9c40ef0fb
scope: incremental (561a9e0e..HEAD; gap-closure plans 07-13, 07-14, 07-15 plus the CR-01 / WR-01 / WR-02 hotfix lines in signal-deck)
files_reviewed: 13
files_reviewed_list:
  - frontend/src/app/app.component.scss
  - frontend/src/app/pages/landing/landing.component.scss
  - frontend/src/app/shared/signal-deck/signal-deck.component.html
  - frontend/src/app/shared/signal-deck/signal-deck.component.scss
  - frontend/src/app/shared/signal-deck/signal-deck.component.ts
  - frontend/src/app/shared/stock-chart/stock-chart.component.html
  - frontend/src/app/shared/stock-chart/stock-chart.component.ts
  - frontend/src/styles.scss
  - tests/font-fallback.spec.ts
  - tests/helpers/mock-api.ts
  - tests/settings-chart.spec.ts
  - tests/shell.spec.ts
  - tests/signal-deck.spec.ts
findings:
  critical: 0
  warning: 5
  info: 5
  total: 10
status: issues_found
---

# Phase 7: Code Review Report (incremental)

**Reviewed:** 2026-12-07
**Depth:** standard
**Files Reviewed:** 13
**Status:** issues_found
**Diff base:** 561a9e0e (this report replaces the prior 07-REVIEW.md; the old version is in git history)

## Summary

This pass covers the changes since 561a9e0e. These are the chart load cancellation and reload gating (07-13), the raised Approvals tab circle (07-14), the metric-matched fallback faces and `--font-display` token (07-15), and the signal-deck confirm-focus, in-flight reject guard and null-reasoning hotfixes.

The core mechanics are sound:
- `unsubscribe()` on the `HttpClient` observable does abort the XHR.
- Clearing and rebuilding inside the surviving `subscribe` callback means only the newest load touches the chart.
- `stocksKey` correctly keeps quote-refresh array churn from the home page from triggering reloads. `chartStocks` is a `computed` that emits a fresh array on every `trendSnapshots` update, and the key equality check absorbs that.
- Focusing the confirm sentence instead of the Confirm button closes the held-Enter fall-through. The Approve button is destroyed by the `*ngIf` swap, so the key-repeat target is no longer a button.
- The `confirmAction` guards are sound. The synchronous `submitting: true` write covers approve double-clicks, and `rejectInFlight` covers reject.

No security or data-loss defects were found. The findings below are state-handling gaps introduced by the cancellation logic, plus several weak points in the new tests. The most important is WR-01, a permanently stuck loading spinner.

## Warnings

### WR-01: Emptying the chart input leaves a stuck spinner and stale series

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:187-196`
**Issue:** `loadAll()` now unsubscribes the in-flight request first (line 189) and then takes the "no stocks" early return. That branch does not reset `loading`, and it does not clear the chart. If the user removes the last watchlist symbol while a history request is in flight, the request is cancelled but `loading()` stays `true`. This has two effects:
- The `.chart-overlay` spinner never goes away.
- The `.chart-empty` message (`*ngIf="!loading() && stocks.length === 0"`) can never show.

Before 07-13 the in-flight load would complete and clear `loading`, so the cancellation introduced the stuck state. Separately, when the chart was already loaded and the list is emptied, the old lines remain drawn behind the "Add stocks to your watchlist" text. The early return never calls `clearSeries()`.
**Fix:**
```ts
if (!this.chart || this.stocks.length === 0) {
  this.loadedKey = null;
  this.loading.set(false);
  this.clearSeries();
  return;
}
```
Also add a test that removes the last symbol mid-load.

### WR-02: `loadedKey` is committed before the load succeeds, so a failed load is never retried by equal input

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:199, 106, 214-219`
**Issue:** `loadedKey` is set at the start of `loadAll()`. If the request fails, `catchError` shows "Failed to load chart data." but leaves `loadedKey` equal to the current input. Any later `ngOnChanges` with the same symbols and scores, such as a parent re-emit, is then suppressed by the gate on line 106. Before 07-13 the same input re-triggered a load, so this is a behaviour regression. The user can still recover through the period tabs (`setPeriod` calls `loadAll` directly), but nothing else retries.
**Fix:** Reset the key when the load fails.
```ts
catchError(() => {
  this.loadedKey = null;
  this.clearSeries();
  ...
```

### WR-03: `expect.poll(...).toBe(batchRequests(state))` evaluates its expected value once, before polling

**File:** `tests/settings-chart.spec.ts:166`
**Issue:** The argument to `.toBe()` is computed eagerly, at the moment the assertion is built. Only the poll callback `() => served` is re-evaluated. If the second batch request has not been issued yet, the expected value is stale, for example 1. The poll then passes as soon as the first (cancelled) request has been counted, at roughly 800 ms. The "all requests served" synchronisation therefore does not hold. The test only works because the later `toHaveCount(0)` and series polls retry. This is the test guarding the G-07-4 race, so its sync point should not be accidental.
**Fix:** Poll a single function that returns both counts, or assert `served === batchRequests(state) && batchRequests(state) >= 2` inside one `expect.poll(() => ...).toBe(true)`.

### WR-04: The font-swap tests silently skip on any machine without Google Fonts access or local Arial

**File:** `tests/font-fallback.spec.ts:134-162`
**Issue:** The G-07-1 regression test depends on live `fonts.googleapis.com` and `fonts.gstatic.com`, and on Windows-metric local Arial. On Linux CI, in a sandbox, or on macOS it calls `test.skip(...)` and reports green. The header comment says "on the Windows dev machine a skip counts as a failure", but nothing enforces that. The tolerances are documented as measured on Chromium/Windows only. The Arial guard is also weaker than it looks. `local()` faces stay `unloaded` until some text uses them, so a missing Arial can produce a spurious width failure instead of a skip.
**Fix:**
- Make the skip conditional on an explicit opt-out, for example `process.env.ALLOW_FONT_SKIP`. Otherwise fail.
- Or self-host a fixture woff2 and route `fonts.gstatic.com` to it, so the test is hermetic.

### WR-05: Display fallback is calibrated for one ticker at 112px and 88px; the 72px `.deck-ticker--long` case and per-ticker variance are unguarded

**File:** `frontend/src/styles.scss:108-117`, `frontend/src/app/shared/signal-deck/signal-deck.component.scss:213`, `tests/font-fallback.spec.ts:202-229`
**Issue:** The 07-15 summary records a per-ticker width spread of about +/-8% (a 40-ticker range of -7.6% to +8.6% at 112px). The test gate is 5% and only NVDA is measured (-3.05% / -4.18%). The measured result sits 0.8 points inside the gate and passes by fitting one string. Long tickers use `.deck-ticker--long` at 72px. At that size `opsz` and therefore the glyph widths differ again from both calibration points (112 and 88), and it is not tested. The overrides are also tuned to Windows Arial advance widths. The face is declared with `local('Arial')`, so macOS or Linux may resolve a different font under the same `size-adjust`.
**Fix:**
- Add the `--long` case, for example a 6-letter ticker at 72px, to the swap test.
- Either widen the gate to match the documented spread or test two or three tickers.
- Note in the CSS comment that the values are Windows-Arial-specific.

## Info

### IN-01: Redundant `initialized` check

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:101, 106`
**Issue:** The outer `if` on line 101 already requires `this.initialized`, so the repeat on line 106 is dead.
**Fix:** Drop `this.initialized &&` on line 106.

### IN-02: Empty `catch {}` blocks in `clearSeries` can hide the very duplicate-series defect this plan addresses

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:171-172`
**Issue:** If `removeSeries` throws, the series stays on the chart. `seriesMap` is still emptied, so the component loses its handle on it. The probe would show the extra series, but production gets no signal.
**Fix:** At least `console.warn` in the catch, or remove only the entries that succeeded.

### IN-03: Test-only probe attributes ship to production DOM

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.html:35-39`, `.ts:86, 178-185`
**Issue:** `data-series-count` and `data-series-titles` are bound on every build. `syncSeriesProbe` walks `panes()` and `series.options()` after every load and clear.
**Fix:** Acceptable as a deliberate test hook, but gate it (for example behind `isDevMode()`) or document it as permanent.

### IN-04: The raised tab lift depends on implicit flex overflow, and the shell test's deck-clearance check can go vacuous

**File:** `frontend/src/app/app.component.scss:170-175`, `tests/shell.spec.ts:219-226`
**Issue:** The 16px lift comes from the `flex-end` overflow of a 56px circle in a 48px item (`label 12px + gap 4px`). Any change to label size, gap or item height silently changes the lift. The dependency is documented in a comment, and the tests pin 56x56 and at least 14.5px above the bar. The clearance block at lines 219-226 sits behind two `if` guards, which skip it when the row is not visible or is below the fold. The same check in `signal-deck.spec.ts` is unconditional, so coverage is fine, but this copy can assert nothing.
**Fix:** Either set the lift explicitly (for example `margin-top: -16px` or `transform`), or drop the conditional block in `shell.spec.ts` in favour of the `signal-deck.spec.ts` check.

### IN-05: Focus is dropped after "Go Back" and after the confirm row opens

**File:** `frontend/src/app/shared/signal-deck/signal-deck.component.html:171-195`
**Issue:** The action row and the confirmation row are swapped with `*ngIf`, so the previously focused button is destroyed. Opening the row now lands focus on the sentence, which is correct. `cancelConfirm` does not restore focus to the Approve or Reject button, so keyboard users fall back to `<body>` after "Go Back".
**Fix:** After `cancelConfirm`, refocus the originating action button (a small `ViewChild` setter, like the existing ones).

---

_Reviewed: 2026-12-07_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
