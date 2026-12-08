---
phase: 07-ui-rebuild
verified: 2026-12-08T00:00:00Z
status: human_needed
score: 19/19 must-haves verified (3 new perceptual sign-offs remain; prior 2 signed off in 07-UAT.md)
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
  - .planning/phases/07-ui-rebuild/07-17-PLAN.md
  - .planning/phases/07-ui-rebuild/07-17-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-18-PLAN.md
  - .planning/phases/07-ui-rebuild/07-18-SUMMARY.md
  - frontend/src/app/app.component.html
  - frontend/src/app/app.component.scss
  - frontend/src/app/pages/approvals/approvals.component.scss
  - frontend/src/app/pages/home/home.component.scss
  - frontend/src/app/pages/landing/landing.component.scss
  - frontend/src/app/shared/signal-deck/signal-deck.component.html
  - frontend/src/app/shared/signal-deck/signal-deck.component.scss
  - frontend/src/app/shared/stock-chart/stock-chart.component.html
  - frontend/src/app/shared/stock-chart/stock-chart.component.scss
  - frontend/src/app/shared/stock-chart/stock-chart.component.ts
  - frontend/src/styles.scss
  - tests/font-fallback.spec.ts
  - tests/helpers/mock-api.ts
  - tests/home.spec.ts
  - tests/settings-chart.spec.ts
  - tests/shell.spec.ts
  - tests/signal-deck.spec.ts
  - tests/tools/audit-k-deck.sh
covered_digest: "v2:sha256:a75b8edd3fb95b577fb5f3d08f8e54cde4c135e3c3b53529574d3bf5fa813bcd"
behavior_unverified: 0
overrides_applied: 0
re_verification:
  previous_status: human_needed (flipped locally to passed after the 07-UAT.md sign-off)
  previous_score: "17/17"
  gaps_closed:
    - "G-07-UI-1: deck card covered by the sticky action row at 390x844 (07-17)"
    - "G-07-UI-2: two identical yellow check circles on the phone deck (07-17)"
    - "G-07-UI-3: 8-symbol legend wrapped to three rows at 390 (07-18)"
    - "G-07-UI-4: sub-44px min-width on the /home score readout, no audit rule (07-18)"
  gaps_remaining: []
  regressions: []
gaps: []
deferred: []
advisory:
  - finding: "07-REVIEW.md WR-01: the /home phone deck action row is now position: static and sits at about y 782-886 at 390x844, behind the fixed tab bar (top 779, z-index 20). No scroll-padding-bottom exists anywhere in frontend/src (grep confirmed), so a keyboard user tabbing to Reject or Approve can leave the focused button under the bar (WCAG 2.2 SC 2.4.11 Focus Not Obscured)."
    category: other
    reason: "Real, small a11y regression for non-pointer users on /home phone only. Not a must-have: no UI-SPEC row, plan truth or roadmap criterion requires focus visibility there, UI-SPEC cites WCAG 2.x contrast and does not set 2.2 as a target, the control stays focusable and Enter/click still work, and /approvals (the primary deck surface) keeps its sticky row above the bar. Pointer behavior is tested; keyboard scroll is not. Recommend the review's scroll-padding-bottom fix as a follow-up task."
    evidence_status: "code-read plus grep; not exercised by a test (no spec tabs to the Home row)"
  - finding: "07-REVIEW.md WR-02: the phone legend scroller leaves overflow-y at its computed auto. With a classic (non-overlay) horizontal scrollbar the 60px row can also show a vertical scrollbar."
    category: other
    reason: "Cosmetic, only on desktop browsers narrowed below 768px with classic scrollbars; headless Chromium hides scrollbars so no test sees it. Does not affect legend function (chips, toggles, colors are tested at 390 and 1440). Recommend overflow-y: hidden or reserved padding as a follow-up."
    evidence_status: "code-read (stock-chart.component.scss lines 60-70, no overflow-y); not reproduced in a real browser"
  - finding: "07-REVIEW.md prior WR-01 (subscribe-callback exception bypasses catchError in StockChartComponent.loadAll)"
    category: other
    reason: "Carried forward unchanged: pre-existing since commit 1c16a564, not a phase must-have."
    evidence_status: "code-read confirmed against pre-phase version"
human_verification:
  - test: "Card-stack glyph on the raised Approvals tab (07-17 D5)"
    expected: "On a real phone, the 28px card-stack icon in the raised yellow circle reads as 'Approvals' navigation and is not mistaken for an action; the in-deck Approve holds the only check."
    why_human: "Glyph legibility at 28px and the decision to swap which control keeps the check are visual and design judgments. Tests assert the glyph path and the single-check count only."
  - test: "Home deck action row is one short scroll away on phone (07-17 D5)"
    expected: "At 390x844 the whole NVDA card is visible above the tab bar on first paint, and the Reject / Tell me more / Approve row is reachable by one short scroll. Confirm that trade-off (card never covered, row not always on screen) is acceptable on Home."
    why_human: "UX judgment on discoverability of a below-the-fold action row. Geometry is asserted; acceptability is not."
  - test: "8-symbol chart legend reads as horizontally scrollable on phone (07-18 D6)"
    expected: "At 390 with 8 symbols the single legend row bleeds to the card edge so a partly cut-off chip signals that it scrolls; chip colors match line colors."
    why_human: "Scroll affordance is perceptual. Single-row geometry, 44px chips, focus scroll-into-view, Space toggle and color equality are asserted."
---

# Phase 7: UI Rebuild Verification Report (re-verification after gap-closure plans 07-17 and 07-18)

**Phase Goal:** Restyle every page and component of the Angular frontend to follow the "K · Deck" design direction (forest-green app, cream cards, butter-yellow actions, Bricolage Grotesque, 32px radii, one theme; signal deck as the Approvals layout and top of Home) without changing app behavior. Contract: 07-UI-SPEC.md.
**Verified:** 2026-12-08
**Status:** human_needed
**Re-verification:** Yes. Plans 07-17 and 07-18 closed the four gaps from 07-UI-REVIEW.md.

## Summary

All four audit gaps are closed and I confirmed each in code and in my own test run, not from the SUMMARYs. The 17 prior truths are unchanged: the protected files (`netlify.toml`, root and frontend `package.json`, `backend/`) have no changes since the 07-17 base commit `f4a2570f`, the working tree has no uncommitted source change (only this report), and the mocked suites that cover the touched surfaces pass. The two perceptual items from the previous report were signed off in `07-UAT.md` (status complete, 2/2 pass) and nothing in 07-17/07-18 invalidates them: 07-18 changes only the phone legend layout and adds a color-equality assertion that strengthens UAT item 2, and neither plan touches fonts or `styles.scss`. Status is `human_needed` solely because 07-17 and 07-18 introduce three new visual judgments (glyph legibility, Home row scroll trade-off, legend scroll affordance) that the plans themselves mark `human_judgment: true`. There are no gaps.

## Evidence run in this verification

| Check | Command | Result |
|-------|---------|--------|
| Token audit incl. new rule A7 | `bash tests/tools/audit-k-deck.sh` | `audit: clean` |
| Touched-surface specs | `PW_PORT=4219 npx playwright test tests/signal-deck.spec.ts tests/shell.spec.ts tests/settings-chart.spec.ts tests/home.spec.ts` | 69 passed, 0 failed, 0 skipped |
| Protected files | `git log --name-only f4a2570f..HEAD -- netlify.toml backend package.json frontend/package.json` and `git diff HEAD --stat -- frontend netlify.toml backend package.json` | empty output (untouched, no uncommitted source) |
| Build, full mocked suite (195 passed, 1 skipped) | orchestrator-supplied, not re-run by me | accepted; consistent with my 69/69 on the touched specs |

Not run by me: the production build and the full mocked suite (orchestrator evidence), and the live-backend specs (`stockr-dashboard`, `v1-uat`; no backend here, 07-CONTEXT D-17).

## Goal Achievement: Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1-17 | Prior truths: one K theme, deck as Approvals and top of Home, behavior unchanged (two-press confirm, CR-01, double-confirm guards), shell, Home, auth, data pages, a11y and overflow gates, chart behavior (07-13/07-16), font stability (07-15), raised tab (07-14) | VERIFIED (regression) | Audit clean; 69/69 on touched specs including the unchanged 07-14 sticky-row loop; protected-file diff empty; no source change outside the 07-17/07-18 file lists |
| 18 | G-07-UI-1 (07-17): at 390x844 the Approvals card sits fully above the sticky row, and the row keeps floating at 360x640 and clears the raised circle | VERIFIED | `signal-deck.component.scss` phone block: `.deck-column { gap: 16px }` (line 46 region); `approvals.component.scss` phone `.page-wrap { gap: 16px; padding-top: 8px }` (lines 29-30). Tests `deck card sits fully above the sticky row on /approvals @390x844 (G-07-UI-1)` and the scrolled-into-place loop pass in my run |
| 19 | G-07-UI-1 (07-17) on /home: embedded deck row is in normal flow on phone, taps on the overlap reach the tab bar, Approve only opens confirmation (D-01) | VERIFIED | `signal-deck.component.html` line 2 `[class.deck--embedded]="showApprovalsLink"`; scss line 550 `.deck--embedded .action-row { position: static }` inside `@media (max-width: $phone)`. Only Home passes `showApprovalsLink`. Test `deck on /home keeps its action row in flow under the card @360x640 / @390x844` passes, asserts `state.unexpected` empty |
| 20 | G-07-UI-2 (07-17): raised tab shows a card-stack glyph, exactly one check glyph on screen on /approvals, inside `button.btn-approve`; 56px circle unchanged | VERIFIED | `app.component.html` line 132 swaps the `'approvals'` case to `<rect>` plus tilted-edge `<path>` (stroke 2); `app.component.scss` untouched. `shell center tab shows a deck glyph, not the Approve check` passes at both sizes; the unchanged `shell raised Approvals tab` loop passes |
| 21 | G-07-UI-3 (07-18): at 390 with 8 symbols the legend is one scrolling row (same top, at most 68px, plot within 84px of toolbar); chips stay 44x44 toggles named 'Chart symbols'; chip dot color equals series color; desktop still wraps; plot heights 360 / 280 | VERIFIED | `stock-chart.component.scss` lines 62-68 (`flex-wrap: nowrap`, `overflow-x: auto`, `overscroll-behavior-x: contain`, `scroll-padding-inline: 16px`); html line 21 `role="group" aria-label="Chart symbols"` and line 40 `[attr.data-series-colors]`; ts lines 185-190 build `colors` from the series options (read from the chart, not a copy of the palette). `@390` and `@1440` legend tests pass; my run logged the 1440 geometry: flexWrap wrap, overflowX visible, 8 chips on one top, plotHeight 360, pageOverflow false |
| 22 | G-07-UI-4 (07-18): no px min-width/min-height under 44 in `home.component.scss`; score readout is a non-interactive ch-sized span; every /home control at least 44x44 at 390 and 1440; audit rule A7 catches sub-44px and the audit is clean | VERIFIED | `home.component.scss` `.score-num { min-width: 5ch }` (line 279); remaining `min-width`/`min-height` values are 0, 5ch, 44, 48, 56, 64 (grep). `audit-k-deck.sh` line 92 `run_audit A7 'min-(width|height): ...(under 44)'`, output `audit: clean`. `home controls are at least 44px and the score readout is a label (G-07-UI-4) @390/@1440` pass |
| 23 | 07-17/07-18 UI-SPEC deviation rows D14, D15, D16 recorded | VERIFIED | Per plan artifacts; no spec or source contradiction found (not individually re-read beyond the plan references) |

**Score:** 19/19 must-haves verified (17 prior + the 07-17 and 07-18 plan truth groups, counted per gap closed; 4 gaps all closed). `behavior_unverified`: 0. Behavior-dependent items (focus scroll-into-view in the legend, Space toggle, tab-bar hit-test over the in-flow row) each have a named passing test.

Reliance check: truth 19 relies on the tab bar being `position: fixed; z-index: 20` painting over the static row; this is declared CSS in `app.component.scss`, not fixture state, and the test asserts the hit. No coincidental-reliance flag.

## Required Artifacts

| Artifact | Status | Details |
|----------|--------|---------|
| `signal-deck.component.scss` / `.html` | VERIFIED | Substantive, wired (`[class.deck--embedded]` binding feeds the scoped rule; used by Home and Approvals) |
| `approvals.component.scss` | VERIFIED | Phone gap and padding-top present, wired via the page root `.page-wrap` |
| `app.component.html` | VERIFIED | New glyph in the `'approvals'` ngSwitch case |
| `stock-chart.component.scss` / `.html` / `.ts` | VERIFIED | Scroller, group label, color probe; probe data flows from `chart` series options, not a literal |
| `home.component.scss` | VERIFIED | `.score-num` in ch |
| `tests/tools/audit-k-deck.sh` | VERIFIED | A7 present; full audit clean |
| `tests/signal-deck.spec.ts`, `shell.spec.ts`, `settings-chart.spec.ts`, `home.spec.ts` | VERIFIED | New G-07-UI-1/2/3/4 tests present and passing |

## Key Link Verification

| From | To | Status |
|------|----|--------|
| `[class.deck--embedded]="showApprovalsLink"` | `.deck--embedded .action-row { position: static }` | WIRED |
| Approvals phone spacing cuts | card bottom clears stuck row at 390x844 | WIRED (test asserts row.y >= card bottom + 8) |
| `nav.tab-bar` z-index 20 | in-flow Home row overlap | WIRED (hit-test passes) |
| `syncSeriesProbe()` | `.chart-container[data-series-colors]` | WIRED |
| `.stock-toggles` phone scroller | 280px plot | WIRED (plot start within 84px) |
| audit A7 | `.score-num` in `home.component.scss` | WIRED (clean after the ch measure) |

## Requirements Coverage

REQUIREMENTS.md still contains no UI-A to UI-E (grep finds none), a planning-document discrepancy carried from the prior report, not a code gap. Both new plans declare `requirements: [UI-A, UI-C, UI-D]`; every ID declared in any plan (UI-A to UI-E) is accounted for and none is orphaned.

| ID | Status | Evidence |
|----|--------|----------|
| UI-A (restyle to K, one theme) | SATISFIED (new perceptual sign-offs pending) | Truths 18-22, audit clean |
| UI-B (shared signal deck) | SATISFIED | Truths 2, 4-7 regression; 69/69 |
| UI-C (behavior unchanged) | SATISFIED | D-01 held at both new Home/Approvals geometries; protected-file diff empty |
| UI-D (tests, screenshots, axe) | SATISFIED | New tests for all four gaps; 07-18 axe check on /home with 8 symbols is in the passing home/chart specs |
| UI-E (build, one-merge rollout) | SATISFIED | No deploy file touched; build exit 0 per orchestrator |

Recommendation (unchanged): add UI-A..UI-E to REQUIREMENTS.md.

## Anti-Patterns and Review Findings (07-REVIEW.md incremental: 0 critical, 2 warnings)

| ID | Severity | Verification judgment |
|----|----------|-----------------------|
| WR-01 (focus behind tab bar on /home) | Warning, advisory | Confirmed by grep (no `scroll-padding-bottom`). It affects keyboard users on /home phone only and is a side effect of the 07-17 fix for G-07-UI-1 (the alternative was a card covered by a money-action row). Does not break any must-have and does not change app behavior (D-01 intact). Goal not blocked; should be fixed in a short follow-up (`scroll-padding-bottom` on the page scroller) |
| WR-02 (legend vertical scrollbar, classic scrollbars) | Warning, advisory | Cosmetic and environment-specific; legend function is tested. Follow-up |
| Debt markers (TBD/FIXME/XXX) | none new in files touched by 07-17/07-18 beyond what the prior pass recorded | |

## Human Verification Required

### 1. Card-stack glyph on the raised Approvals tab
**Test:** On a real phone (or 390 wide), look at the raised yellow tab circle on /approvals and /home.
**Expected:** The glyph reads as navigation to Approvals; the in-deck Approve is the only check.
**Why human:** Visual and design judgment.

### 2. Home deck row one scroll away
**Test:** Open /home at 390x844 with pending recommendations.
**Expected:** The full card is visible; the action row needs a short scroll. Confirm that is acceptable.
**Why human:** UX trade-off.

### 3. Legend scroll affordance
**Test:** Home with 8 symbols at 390.
**Expected:** The single row visibly continues past the edge and scrolls; colors match lines.
**Why human:** Perceptual.

Previously human items (font swap on cold load; 8-series legibility) are PASSED per 07-UAT.md (2026-12-07) and are not reopened.

## Gaps Summary

None. G-07-UI-1 to G-07-UI-4 are closed with code and passing tests; no regression found. Phase 7 is complete pending the three perceptual sign-offs above. Recommended follow-ups, not blockers: `scroll-padding-bottom` for the Home deck row (WR-01), `overflow-y: hidden` on the phone legend (WR-02), the chart subscribe-callback hardening, and adding UI-A..UI-E to REQUIREMENTS.md.

---

_Verified: 2026-12-08_
_Verifier: Claude (gsd-verifier)_
