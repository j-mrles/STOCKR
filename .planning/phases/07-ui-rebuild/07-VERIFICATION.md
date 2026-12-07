---
phase: 07-ui-rebuild
verified: 2026-12-07T21:00:00Z
status: human_needed
score: 17/17 must-haves verified (2 perceptual sign-offs remain)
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
  - .planning/phases/07-ui-rebuild/07-16-PLAN.md
  - .planning/phases/07-ui-rebuild/07-16-SUMMARY.md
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
covered_digest: "v2:sha256:c98e0fc26bb055abd58bd27a490d1298caa55b07ec7645bf613caabaf66458f9"
behavior_unverified: 0
overrides_applied: 0
re_verification:
  previous_status: gaps_found
  previous_score: "16/17 (truth 17, 07-13 behavior preservation, failed on the empty-input path)"
  gaps_closed:
    - "07-13 truth 17 / WR-01: emptying the chart input mid-load left a stuck spinner and stale series (closed by 07-16)"
    - "WR-02: a failed chart load was never retried on equal input (closed by 07-16)"
    - "WR-03: overlap test synced on a once-evaluated expected value (closed by 07-16)"
  gaps_remaining: []
  regressions: []
gaps: []
deferred: []
advisory:
  - finding: "New review WR-01 (07-REVIEW.md, 07-16 incremental): an exception thrown inside the subscribe callback of StockChartComponent.loadAll() (malformed 200 response, setData assertion) bypasses catchError, so the spinner stays up, loadedKey stays committed, and a half-built series can be orphaned."
    category: other
    reason: "Not a regression and not a phase must-have. The identical unguarded subscribe-callback structure exists in the pre-phase component (commit 1c16a564, before any 07-13 change). No truth or UI-SPEC row requires malformed-200 handling, and the backend contract returns a well-formed results object. Recommend a hardening follow-up using the review's try/catch/finally fix, not a gap closure."
    evidence_status: "code-read confirmed against pre-phase version; not exercised by a test (no test injects a malformed 200)"
human_verification:
  - test: "Font swap on a real cold load (G-07-1 residual, 07-15 D5)"
    expected: "On /approvals at 1440 and 390 (and the landing page) with a cold cache and throttled network, the NVDA ticker no longer visibly changes size when Bricolage swaps in, and the desktop nav does not slide. The plan accepts a residual of about 3px cap height at 112px and about +/-8% per-ticker width spread; confirm that is not jarring."
    why_human: "Perceived stability of a swap is a visual judgment. The automated test bounds width (<=5%), baseline (<=2px), box height (<=0.5px) and nav shift (<=2px) on Chromium/Windows only."
  - test: "Chart legibility with 8 series (07-10 backstop)"
    expected: "On Home with 8 watchlist symbols at 1440 and 390, each symbol shows one right-scale label (META and AMD included), dashed projections are readable, toggles match line colors."
    why_human: "Series and label counts are asserted (16 series, one per symbol); legibility of 8 lines and label spacing at 390 is a visual judgment."
---

# Phase 7: UI Rebuild Verification Report (re-verification after gap-closure plan 07-16)

**Phase Goal:** Restyle every page and component of the Angular frontend to follow the "K · Deck" design direction (forest-green app, cream cards, butter-yellow actions, Bricolage Grotesque, 32px radii, one theme; signal deck as the Approvals layout and top of Home) without changing app behavior. Contract: 07-UI-SPEC.md.
**Verified:** 2026-12-07
**Status:** human_needed
**Re-verification:** Yes. The prior report (gaps_found, 16/17) failed truth 17 on the chart's empty-input path (stuck spinner, WR-01). Plan 07-16 targeted it.

## Summary

The one gap is closed. I read the code, not the SUMMARY: the empty-input branch of `loadAll()` now runs `loadedKey = null`, `loading.set(false)` and `clearSeries()` (stock-chart.component.ts lines 192-199), and `catchError` resets `loadedKey` first (line 219), so a failed load retries on the next equal input without a retry loop. The three new regression tests pass in my own run. Nothing previously verified regressed. The new review warning (subscribe-callback exceptions bypass `catchError`) is advisory: it predates the phase and no must-have covers it. What remains is the two perceptual sign-offs, so status is `human_needed`, with no gaps.

## Evidence run in this verification

| Check | Command | Result |
|-------|---------|--------|
| Chart + Home specs (incl. the 3 new 07-16 tests) | `PW_PORT=4215 npx playwright test tests/settings-chart.spec.ts tests/home.spec.ts` | 22 passed, 0 failed, 0 skipped |
| Token audit | `bash tests/tools/audit-k-deck.sh` | `audit: clean` |
| Protected files since `ab9a00ba` | `git diff --name-only ab9a00ba HEAD -- frontend tests netlify.toml backend package.json` | only `stock-chart.component.ts` and `tests/settings-chart.spec.ts`, exactly the plan's `files_modified` |
| Debt markers | grep TBD/FIXME/XXX in the two modified files | none |
| CHART_PALETTE | grep of hex literals in stock-chart.component.ts | single line (the palette), unchanged |
| Pre-phase comparison | `git show 1c16a564:.../stock-chart.component.ts` | the unguarded subscribe-callback pattern pre-dates 07-13 and 07-16 |
| Full suite (orchestrator-supplied, not re-run by me) | full Playwright | 187 passed, 2 skipped, 32 failed. All 32 are in `stockr-dashboard.spec.ts` (14) and `v1-uat.spec.ts` (18), the live-backend specs that cannot run here (no .NET backend, 07-CONTEXT D-17). Mocked suite: 0 failures |

Not run: a production build (the only file changed since the last passing build is the chart component, whose change is covered by the 22 passing specs; the orchestrator's full run compiled it) and the RED-before-GREEN history (commit order `test(07-16)` then `fix(07-16)` is present in `git log`).

## Goal Achievement: Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1-13 | Prior non-backstop truths (one K theme, deck as Approvals and top of Home, behavior unchanged, two-press confirm, CR-01 held-Enter, double-confirm guards, deck states, shell, Home, auth pages, data/content pages, a11y and overflow gates, release) | VERIFIED (regression check) | Orchestrator's full run shows 0 mocked failures; audit clean; protected-file diff limited to the two planned files |
| 14 | G-07-4: one series and one label per symbol with 4 and 8 symbols; newest load wins; batch once without scores, at most twice with them | VERIFIED | `settings-chart.spec.ts` overlap, loads-once, reload-on-score/period and 8-symbol @1440/@390 tests pass in my run |
| 15 | G-07-2: raised 56px circle above the bar; sticky row clears it; raised part tappable | VERIFIED (regression) | `app.component.scss` untouched since the prior pass; shell and signal-deck specs pass in the orchestrator's mocked run |
| 16 | G-07-1: ticker and nav steady across font swap within stated tolerances | VERIFIED (automated; Chromium/Windows only) | `styles.scss` and `font-fallback.spec.ts` untouched since the prior pass; passes in the mocked run |
| 17 | 07-13: loading overlay, empty state, period tabs, toggles, error message behave as before | VERIFIED (was FAILED) | Mid-load removal: `.chart-overlay` count 0, `.chart-empty` visible, 1Y click selects with no spinner and no new batch request. Post-load removal: probe `data-series-count` 0. Failed load then equal input: exactly 2 batch requests, no loop after 500 ms. All three pass in my run. Code: lines 192-199 and 217-224 |
| B3, B5 | Header glass; visual density; overall K look | RESOLVED by UAT 2026-12-07 | 07-UAT.md |
| B1, B4 | Font swap; 8-series legibility | Fixes landed; perceptual confirmation remains | human_verification items 1 and 2 |

**Score:** 17/17 truths verified. `behavior_unverified`: 0. The behavior-dependent invariants (cancel-previous load, newest wins, identical-input skip, empty-input cleanup, failed-load retry) each have a named passing test.

Reliance check: truth 17 depends on `clearSeries()` being safe with `chart` null and on `ngOnChanges` re-calling `loadAll()` when `loadedKey` is null; both are enforced by code (`this.chart?.` guards, the `stocksKey !== loadedKey` gate), not by fixture setup. No coincidental-reliance flag.

## Required Artifacts

| Artifact | Status | Details |
|----------|--------|---------|
| `frontend/src/app/shared/stock-chart/stock-chart.component.ts` | VERIFIED | Substantive, wired from Home, data from `PriceHistoryService.getBatchHistory`. Empty branch and `catchError` now complete. Advisory: subscribe callback unguarded (pre-existing) |
| `tests/settings-chart.spec.ts` | VERIFIED | 12 tests, 3 new (WR-01 x2, WR-02), overlap sync fixed (WR-03); all pass |
| Remaining phase artifacts (`app.component.scss`, `styles.scss`, signal-deck and landing SCSS, `font-fallback.spec.ts`, `shell.spec.ts`, `signal-deck.spec.ts`, `mock-api.ts`) | VERIFIED (regression) | Unchanged by 07-16 (diff against `ab9a00ba` shows only the two files above) |

## Key Links

| From | To | Status |
|------|----|--------|
| `loadAll()` empty branch | `loading.set(false)` and `clearSeries()` | WIRED (lines 196-197) |
| `catchError` | `loadedKey = null` so `ngOnChanges` gate re-admits equal input | WIRED (line 219 vs gate on line 106) |
| `setPeriod()` | `loadAll()` with empty input: no request, no spinner | WIRED (test asserts 1 batch request total) |
| `loadAll()` | previous in-flight subscription cancel | WIRED (unchanged) |
| chart probe attrs | `chart.panes()[*].getSeries()` | WIRED (unchanged) |

## Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| Empty-input mid-load, post-load, failed-load retry | `npx playwright test tests/settings-chart.spec.ts` | 12/12 | PASS |
| Home still consumes the chart unchanged | `npx playwright test tests/home.spec.ts` | 10/10 | PASS |

## Probe Execution

No probes declared by any plan. Step skipped.

## Requirements Coverage

REQUIREMENTS.md contains no UI-A to UI-E (grep finds none) and ROADMAP lists Phase 7 requirements as TBD. The IDs come from 07-RESEARCH.md and the plan frontmatter. This is a planning-document discrepancy, not a code gap. Every ID declared in any plan (`UI-A, UI-B, UI-C, UI-D, UI-E`) is accounted for below; none is orphaned.

| ID | Claimed by | Status | Evidence |
|----|-----------|--------|----------|
| UI-A (restyle to K, one theme) | 01, 02, 05-11, 13, 14, 15 | SATISFIED (visual sign-off pending) | Truths 1, 14-16; audit clean |
| UI-B (shared signal deck) | 04, 05, 06 | SATISFIED | Truths 2, 4-7 regression pass |
| UI-C (behavior unchanged) | 01, 02, 04, 06-11, 13, 16 | SATISFIED | Truth 17 now verified; protected-file diff limited to planned files; mocked suite 0 failures. Was PARTIAL |
| UI-D (tests, screenshots, axe) | 01-11, 13, 14, 15, 16 | SATISFIED | Mocked suite green; 3 new regression tests |
| UI-E (build, one-merge rollout) | 01, 11, 12, 15 | SATISFIED | No deploy file touched by 07-16; last full build exit 0 |

Recommendation: add UI-A..UI-E to REQUIREMENTS.md so traceability is not by convention only.

## Anti-Patterns and Review Findings (07-REVIEW.md incremental: 0 critical, 1 warning, 5 info)

| ID | Severity | Verification judgment |
|----|----------|-----------------------|
| WR-01 (new) | Warning, advisory here | Real robustness defect, but pre-existing (same structure in commit 1c16a564), not introduced or worsened by 07-13/07-16 in its trigger conditions. Reachable only via a malformed 200 or a `setData` assertion; the backend returns a well-formed `results` map. No truth requires it. Not a gap. Recommend a follow-up hardening task (try/catch/finally in the callback, track series before `setData`, `?? []` guards) |
| Prior WR-01/02/03 | Resolved | Confirmed in code and tests above |
| IN-01..IN-05 | Info | Redundant `initialized` check, empty `catch {}`, dead `visibleStocks`, `error()` never rendered (T-07-37 accepted), fixed sleeps and missing re-add-after-empty test. None contradicts a must-have |

Note on IN-04: with the WR-02 retry, a down backend re-attempts on each equal input re-emit (Home's 15 s refresh) and flashes the spinner with no message. It is the intended trade of WR-02 and was accepted in the plan's threat model.

## Human Verification Required

### 1. Font swap on a real cold load

**Test:** On /approvals at 1440 and 390 and on the landing page, with a cold cache and throttled network, watch the NVDA ticker and the desktop nav when Bricolage swaps in.
**Expected:** No visible jump. Accepted residuals: about 3px cap height at 112px, about +/-8% per-ticker width.
**Why human:** Perceptual. The automated gate is Chromium/Windows only.

### 2. 8-series chart legibility

**Test:** Home with 8 watchlist symbols at 1440 and 390.
**Expected:** One right-scale label per symbol, dashed projections readable, toggle chips match line colors.
**Why human:** Counts are asserted (16 series); legibility and label spacing are visual.

## Gaps Summary

None. The WR-01 stuck-spinner gap that held truth 17 is closed with code and passing tests. The phase moves to `human_needed` only for the two perceptual sign-offs above. The malformed-response exception handling in the chart's subscribe callback is advisory and should be tracked as a hardening follow-up, not a blocker.

---

_Verified: 2026-12-07_
_Verifier: Claude (gsd-verifier)_
