---
phase: 07-ui-rebuild
verified: 2026-12-07T19:30:00Z
status: gaps_found
score: 16/17 must-haves verified (all 3 UAT gaps closed; 1 behavior-preservation truth of 07-13 fails on an edge path)
covered_files:
  - .planning/phases/07-ui-rebuild/07-01-PLAN.md
  - .planning/phases/07-ui-rebuild/07-01-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-02-PLAN.md
  - .planning/phases/07-ui-rebuild/07-02-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-03-PLAN.md
  - .planning/phases/07-ui-rebuild/07-03-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-04-PLAN.md
  - .planning/phases/07-ui-rebuild/07-04-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-05-PLAN.md
  - .planning/phases/07-ui-rebuild/07-05-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-06-PLAN.md
  - .planning/phases/07-ui-rebuild/07-06-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-07-PLAN.md
  - .planning/phases/07-ui-rebuild/07-07-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-08-PLAN.md
  - .planning/phases/07-ui-rebuild/07-08-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-09-PLAN.md
  - .planning/phases/07-ui-rebuild/07-09-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-10-PLAN.md
  - .planning/phases/07-ui-rebuild/07-10-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-11-PLAN.md
  - .planning/phases/07-ui-rebuild/07-11-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-12-PLAN.md
  - .planning/phases/07-ui-rebuild/07-12-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-13-PLAN.md
  - .planning/phases/07-ui-rebuild/07-13-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-14-PLAN.md
  - .planning/phases/07-ui-rebuild/07-14-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-15-PLAN.md
  - .planning/phases/07-ui-rebuild/07-15-SUMMARY.md
  - frontend/src/app/app.component.scss
  - frontend/src/app/pages/landing/landing.component.scss
  - frontend/src/app/shared/signal-deck/signal-deck.component.scss
  - frontend/src/app/shared/stock-chart/stock-chart.component.html
  - frontend/src/app/shared/stock-chart/stock-chart.component.ts
  - frontend/src/styles.scss
  - tests/font-fallback.spec.ts
  - tests/helpers/mock-api.ts
  - tests/settings-chart.spec.ts
  - tests/shell.spec.ts
  - tests/signal-deck.spec.ts
covered_digest: "v2:sha256:3da58348ace332c36787a0474d5933408011699c4f8ec85585676edf126f3f19"
behavior_unverified: 0
overrides_applied: 0
re_verification:
  previous_status: human_needed
  previous_score: "13/13 non-backstop verified; 5 backstop routed to human"
  gaps_closed:
    - "G-07-1 font-swap layout shift (07-15)"
    - "G-07-2 Approvals center tab not raised (07-14)"
    - "G-07-4 chart duplicate series / load race (07-13)"
  gaps_remaining: []
  regressions:
    - "WR-01 (introduced by 07-13): emptying the chart input while a load is in flight leaves loading() true"
gaps:
  - truth: "07-13: Period tabs, stock toggles, loading overlay, empty state ... behave as before"
    status: partial
    reason: "loadAll() now unsubscribes the in-flight request first, then takes the empty-stocks early return, which never resets loading() and never clears the series. If the last watchlist symbol is removed while a chart request is in flight, the request is cancelled but the .chart-overlay spinner stays forever and .chart-empty (needs !loading()) cannot show. Before 07-13 the in-flight load completed and cleared loading. Calling setPeriod() does not recover, because it hits the same early return. Confirmed by reading stock-chart.component.ts lines 187-196 (not run; the window is narrow). Same root as 07-REVIEW WR-01."
    artifacts:
      - path: "frontend/src/app/shared/stock-chart/stock-chart.component.ts"
        issue: "Empty-input branch of loadAll() omits loading.set(false) and clearSeries()"
    missing:
      - "In the `!this.chart || this.stocks.length === 0` branch: set loadedKey = null, loading.set(false), clearSeries() before returning"
      - "A test that removes the last symbol while /api/prices/batch is delayed and expects no .chart-overlay and a visible .chart-empty"
deferred: []
advisory: []
human_verification:
  - test: "Font swap on a real cold load (G-07-1 residual, 07-15 D5)"
    expected: "On /approvals at 1440 and 390 (and the landing page) with a cold cache and throttled network, the NVDA ticker no longer visibly changes size when Bricolage swaps in, and the desktop nav does not slide. The plan accepts a residual of about 3px cap height at 112px and about +/-8% per-ticker width spread; confirm that is not jarring."
    why_human: "Perceived stability of a swap is a visual judgment. The automated test bounds width (<=5%), baseline (<=2px), box height (<=0.5px) and nav shift (<=2px) on Chromium/Windows only."
  - test: "Chart legibility with 8 series after the fix (07-10 backstop)"
    expected: "On Home with 8 watchlist symbols at 1440 and 390, each symbol shows one right-scale label (META and AMD included), dashed projections are readable, toggles match line colors."
    why_human: "Series and label counts are now asserted (16 series, one per symbol); legibility of 8 lines and label spacing at 390 is a visual judgment."
---

# Phase 7: UI Rebuild Verification Report (re-verification after gap closure)

**Phase Goal:** Restyle every page and component of the Angular frontend to follow the "K · Deck" design direction (forest-green app, cream cards, butter-yellow actions, Bricolage Grotesque, 32px radii, one theme; signal deck as the Approvals layout and top of Home) without changing app behavior. Contract: 07-UI-SPEC.md.
**Verified:** 2026-12-07
**Status:** gaps_found
**Re-verification:** Yes. The prior report (2026-12-04, human_needed) found no gaps. UAT then found G-07-1, G-07-2 and G-07-4, and plans 07-13, 07-14 and 07-15 closed them.

## Summary

All three UAT gaps are closed, and the evidence is my own test runs, not the SUMMARYs. Nothing previously verified regressed. One new defect was introduced by the 07-13 fix: the chart's empty-input branch can leave a spinner stuck (WR-01 in 07-REVIEW). It violates 07-13's own truth that the loading overlay and empty state "behave as before". The edge is narrow (last watchlist symbol removed while a history request is in flight) but real, deterministic from the code, and a one-line-class fix, so it is recorded as a gap. The 07-REVIEW warnings WR-02 to WR-05 are weaker and are listed below as warnings.

## Evidence run in this verification

| Check | Command | Result |
|-------|---------|--------|
| Gap-closure specs | `PW_PORT=4214 npx playwright test tests/settings-chart.spec.ts tests/shell.spec.ts tests/signal-deck.spec.ts tests/font-fallback.spec.ts` | 48 passed, 0 skipped, 0 failed. `font-fallback.spec.ts` ran (no skip) on this Windows machine |
| Remaining mocked suite | `PW_PORT=4214 npx playwright test tests/{screens,a11y,primitives,home,auth-pages,data-pages,content-pages,review}.spec.ts` | 133 passed, 1 skipped (STOCKR_REVIEW-gated harness), 0 failed |
| Token audit | `bash tests/tools/audit-k-deck.sh` | `audit: clean`, exit 0 |
| Production build | `npm --prefix frontend run build -- --configuration production --output-path dist/verify-final` | exit 0. Initial total 726.10 kB (was 724.36 kB), budget warning only. Temp output removed |
| Protected files since `561a9e0e` | `git diff --stat 561a9e0e HEAD -- netlify.toml backend package.json frontend/package.json frontend/src/index.html frontend/src/app/core frontend/src/app/app.routes.ts frontend/src/app/pages/home` | empty. Home was not touched, as 07-13 promised |
| Debt markers | grep TBD/FIXME/XXX in `frontend/src`, `tests` | none (one binary screenshot false match) |

Not run: the RED-before-GREEN history of each plan (not re-executed; the commit order `test(...)` then `feat(...)` exists in git log). Live-backend specs (D-17).

## Gap closure

| Gap | Plan | Status | Evidence |
|-----|------|--------|----------|
| G-07-4 chart tripled labels / 8-series loss | 07-13 | CLOSED | `stock-chart.component.ts`: `loadSub?.unsubscribe()` at top of `loadAll()`, inputs snapshotted, `clearSeries()` and rebuild inside the surviving subscribe callback, `stocksKey`/`loadedKey` gate in `ngOnChanges`, unsubscribe in `ngOnDestroy`. The template exposes `data-series-count`/`data-series-titles` read from `chart.panes()[*].getSeries()`, so the test sees real chart state. Passing: overlap test (one series per symbol, 8 total, at least 2 batch requests), loads-once, score/period reload, 8 symbols at 1440 and 390 (16 series). `CHART_PALETTE` remains the only hex list; `home.component.*` unchanged |
| G-07-2 center tab not raised | 07-14 | CLOSED | `app.component.scss:174` `flex-shrink: 0` on `.tab-bar__center .tab-bar__icon` (single occurrence). Signal-deck loop test asserts 56x56, icon top <= bar top - 14.5, row clears the circle, and `elementFromPoint` hits for the circle, Reject and Approve at 360x640 and 390x844. `shell.spec.ts` adds the same on /home, plus 48px links and a shared label top. All pass. No file under `frontend/src/app/shared` was needed |
| G-07-1 font-swap shift | 07-15 | CLOSED (automated; perceptual sign-off remains) | `styles.scss:54-55,76-111`: `'Bricolage Fallback'` at 400/600/800 and `'Bricolage Fallback Display'` at 800 as local() faces with size-adjust and ascent/descent/line-gap overrides, `--font-sans` keeps `'Bricolage Grotesque'` first, new `--font-display` used by `.deck-ticker` (`signal-deck.component.scss:201`) and `.sample-ticker` (`landing.component.scss:218`). Weights 400/600/800 only; audit clean; `index.html` untouched. `font-fallback.spec.ts` holds `fonts.gstatic.com`, asserts the face is still loading while measuring the fallback, then asserts width <= 5%, baseline <= 2px, box <= 0.5px, nav <= 2px at 1440, deck at 390, and landing at 1440. All 3 ran and passed |

## Goal Achievement: Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1-13 | Prior non-backstop truths (one K theme, deck as Approvals and top of Home, behavior unchanged, two-press confirm, CR-01 held-Enter, double-confirm guards, deck states, shell, Home, auth pages, data/content pages, a11y and overflow gates, release) | VERIFIED (regression check) | 133 + 48 mocked tests pass; audit clean; build exit 0; protected-file diff empty |
| 14 | G-07-4: one series and one label per symbol with 4 and 8 symbols; newest load wins; `/api/prices/batch` once without scores and at most twice with them | VERIFIED | 07-13 tests above pass in my run |
| 15 | G-07-2: raised 56px circle >= 15px above the bar; sticky row clears it; raised part tappable | VERIFIED | 07-14 tests above pass in my run |
| 16 | G-07-1: ticker and nav steady across font swap within stated tolerances; Bricolage first family; weights 400/600/800 | VERIFIED (automated; Chromium/Windows only) | `font-fallback.spec.ts` 3 tests passed without skipping; `screens.spec.ts` body-font check passes |
| 17 | 07-13: loading overlay, empty state, period tabs, toggles, error message behave as before | FAILED (partial) | Period tabs, toggles, error text and the normal loading overlay pass. The empty-input path fails: see gap and WR-01 |
| B3, B5 | Header glass; visual density; overall K look | RESOLVED by UAT 2026-12-07 (tests 3, 5, 6 pass) | 07-UAT.md. Note: the backdrop-filter fallback is 92% green, not opaque (UAT note), unchanged by this phase's gap plans |
| B1, B4 | Font swap; 8-series legibility | Fixes landed; perceptual confirmation remains | human_verification items 1 and 2 |
| B2 | Sticky row vs raised tab | VERIFIED | Closed by G-07-2 with geometry assertions, no longer vacuous |

**Score:** 16/17 truths verified. `behavior_unverified`: 0. Behavior-dependent truths (cancel-previous load, newest-wins, identical-input skip) each have a named passing test; WR-01 shows the cancellation's cleanup invariant has an untested path.

## Required Artifacts

| Artifact | Status | Details |
|----------|--------|---------|
| `frontend/src/app/shared/stock-chart/stock-chart.component.ts` / `.html` | VERIFIED with defect | Substantive, wired from Home, data flows from `PriceHistoryService.getBatchHistory`. Empty branch of `loadAll()` is incomplete (gap) |
| `frontend/src/app/app.component.scss` | VERIFIED | `flex-shrink: 0` present once; label rule and `tab-label-exception` untouched |
| `frontend/src/styles.scss` | VERIFIED | Fallback faces, `--font-display`, tokens |
| `signal-deck.component.scss`, `landing.component.scss` | VERIFIED | `font-family: var(--font-display)` on the two tickers |
| `tests/font-fallback.spec.ts`, `tests/settings-chart.spec.ts`, `tests/shell.spec.ts`, `tests/signal-deck.spec.ts`, `tests/helpers/mock-api.ts` | VERIFIED | All present, all pass |

## Key Links

| From | To | Status |
|------|----|--------|
| `loadAll()` | previous in-flight subscription (`loadSub?.unsubscribe()`) | WIRED |
| `ngOnChanges()` | `loadAll()` gated by `stocksKey` vs `loadedKey` | WIRED |
| chart probe attrs | `chart.panes()[*].getSeries()` | WIRED |
| `--font-sans` / `--font-display` | `@font-face` fallbacks | WIRED |
| `.tab-bar__center .tab-bar__icon` | `flex-shrink: 0` / 48px item overflow | WIRED |

## Requirements Coverage

REQUIREMENTS.md contains no UI-A to UI-E (grep finds none), and ROADMAP lists `Requirements: TBD` for Phase 7. The IDs are derived in 07-RESEARCH.md and declared in the plan frontmatter. This confirms 07-15's executor note. It is a planning-document discrepancy, not a code gap, and no ID is orphaned.

| ID | Claimed by | Status | Evidence |
|----|-----------|--------|----------|
| UI-A (restyle to K, one theme) | 01, 02, 05-11, 13, 14, 15 | SATISFIED (visual sign-off pending) | Truths 1, 14-16; audit clean |
| UI-B (shared signal deck) | 04, 05, 06 | SATISFIED | Truths 2, 4-7 regression pass |
| UI-C (behavior unchanged) | 01, 02, 04, 06-11, 13 | PARTIAL | Protected-file diff empty and all specs pass, but 07-13 introduced WR-01 (stuck spinner), see gap |
| UI-D (tests, screenshots, axe) | 01-11, 13, 14, 15 | SATISFIED | 181 mocked tests pass |
| UI-E (build, one-merge rollout) | 01, 11, 12, 15 | SATISFIED | Build exit 0; merge fc2f0e1a; 07-15 changed no deploy file |

Recommendation: add UI-A..UI-E to REQUIREMENTS.md, or leave ROADMAP "TBD" with a note, so traceability is not by convention only.

## Anti-Patterns and Review Findings (07-REVIEW.md, 0 critical, 5 warnings)

| ID | Severity | Verification judgment |
|----|----------|-----------------------|
| WR-01 | Warning in review, GAP here | Real regression from 07-13 against the phase rule "without changing app behavior". Confirmed in code |
| WR-02 | Warning | Real. `loadedKey` is committed before success and `catchError` does not reset it, so an equal-input re-emit no longer retries a failed chart load. Previously the 15s identity churn retried incidentally. Recovery exists via the period tabs. Fold into the WR-01 fix (`this.loadedKey = null` in `catchError`) |
| WR-03 | Warning | Real test weakness. `expect.poll(...).toBe(batchRequests(state))` evaluates the expected value once. The test still catches G-07-4 because the later series poll retries (my run: RED/GREEN evidence is in the 07-13 commits), but the sync point is accidental |
| WR-04 | Warning | Real. `font-fallback.spec.ts` skips on Linux CI or without Google Fonts, reporting green. It ran here without skipping. Calibration is Chromium/Windows only, as 07-15 states |
| WR-05 | Warning | Real but accepted by 07-15: 72px `.deck-ticker--long` and the +/-8% ticker spread are not covered. NVDA passes by about 0.8 points inside the gate at 1440 |
| IN-01..IN-05 | Info | Redundant `initialized` check, empty `catch {}` in `clearSeries`, probe attributes ship to production, tab lift depends on implicit flex overflow (pinned by tests), focus not restored after Go Back |

Open from the earlier review (unchanged): WR-03 (stale deck on slow Analyze), Portfolio Symbol sort, nested `<main>`, footer `href="#"`. None contradicts a must-have.

## Human Verification Required

1. **Font swap on a real cold load.** On /approvals at 1440 and 390 and on the landing page, with a cold cache and throttled network: ticker and nav do not visibly jump. Accepted residuals: about 3px cap height at 112px, +/-8% per-ticker width. Why human: perceptual; the test is Chromium/Windows only.
2. **8-series chart legibility after the fix.** Home with 8 symbols at 1440 and 390: one label per symbol, projections readable, chips match lines. Why human: legibility is visual.

## Gaps Summary

One gap, small and well defined: the chart's empty-input branch must reset `loading`, clear stale series, and (with WR-02) reset `loadedKey` on a failed load, plus a regression test that empties the input mid-load. The three UAT gaps themselves are closed and verified by passing tests I ran. Once the WR-01 fix and test land, the remaining items are the two perceptual checks above, so the phase would move to `human_needed` and then to complete after your sign-off.

---

_Verified: 2026-12-07_
_Verifier: Claude (gsd-verifier)_
