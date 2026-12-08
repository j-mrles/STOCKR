---
phase: 07-ui-rebuild
plan: 18
subsystem: ui
tags: [angular, scss, playwright, stock-chart, touch-targets, audit, mobile, gap-closure]

requires:
  - phase: 07-ui-rebuild
    provides: "07-17 phone deck clearance and single-check tab (D14, D15); 07-UI-REVIEW.md gaps G-07-UI-3 and G-07-UI-4"
provides:
  - "8-symbol chart legend as one horizontally scrolling row of full-size chips below 768 (plot moves up 104px at 390)"
  - "data-series-colors probe: chip dot color is pinned to the series color the chart actually drew"
  - "role=group aria-label='Chart symbols' on the legend"
  - "Audit rule A7: px min-width/min-height under 44 cannot come back unnoticed"
  - "/home 44px control sweep at 390 and 1440 plus score-readout label checks"
  - "UI-SPEC deviation row D16"
affects: [phase-07-verification, ui-review, roadmap-999.1]

actuals:
  tokens: 5170
  tasks: 2
  commits: 5

plan_head_before: e48818a431538e6a9891109df27cee5add4d46c4
plan_head_after: af820719721bbf9663e3f94b4d8ac930d85d506a

tech-stack:
  added: []
  patterns:
    - "Test probe attributes on .chart-container (data-series-count, -titles, -colors) read from the chart's own series options, never from the component's palette"
    - "Non-control text measures are sized in ch; px min sizes under 44 are an audit finding (A7)"

key-files:
  created: []
  modified:
    - frontend/src/app/shared/stock-chart/stock-chart.component.scss
    - frontend/src/app/shared/stock-chart/stock-chart.component.html
    - frontend/src/app/shared/stock-chart/stock-chart.component.ts
    - frontend/src/app/pages/home/home.component.scss
    - tests/settings-chart.spec.ts
    - tests/home.spec.ts
    - tests/tools/audit-k-deck.sh
    - .planning/phases/07-ui-rebuild/07-UI-SPEC.md

key-decisions:
  - "Phone legend is a scroll row (nowrap, overflow-x auto) with chips unchanged, instead of shrinking chips or hiding symbols: keeps 44px targets and every toggle reachable"
  - "Chip color is verified against series options through a DOM probe, not against colorFor()/CHART_PALETTE, so the test compares the chip with the line actually drawn"
  - ".score-num is a label, not a control: width expressed as 5ch rather than enlarged to 44px; A7 plus the /home sweep enforce the rule for real controls"
  - "lightweight-charts attribution link (35x19) excluded from the sweep by selector; its placement stays with ROADMAP 999.1"

requirements-completed: [UI-A, UI-C, UI-D]

coverage:
  - id: D1
    description: "At 390x844 with 8 symbols the legend is one scrolling row: chips share one top, legend box 60px, plot 76px below the toolbar, plot height 280, no page overflow"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart legend is one scrollable row on phone (G-07-UI-3) @390"
        status: pass
    human_judgment: false
  - id: D2
    description: "Chips stay >=44x44 aria-pressed toggles in a group named 'Chart symbols'; focusing the last chip scrolls it fully into the legend; Space toggles aria-pressed and .off; axe has no serious or critical violation at 390 with 8 symbols"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart legend is one scrollable row on phone (G-07-UI-3) @390"
        status: pass
    human_judgment: false
  - id: D3
    description: "Each chip dot color equals the line color of its symbol's series (data-series-colors) at 390 and 1440; at 1440 the legend still wraps and the plot stays 360"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart legend still wraps on desktop (G-07-UI-3) @1440"
        status: pass
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart legend is one scrollable row on phone (G-07-UI-3) @390"
        status: pass
    human_judgment: false
  - id: D4
    description: "Audit A7 flags px min-width/min-height under 44, ignores 44px, ch, 0 and 48px (planted-file self-tests), and the full audit prints 'audit: clean'"
    requirement: UI-D
    verification:
      - kind: other
        ref: "bash tests/tools/audit-k-deck.sh (planted bad dir: 2 [A7] lines, exit 1; planted ok dir: audit: clean, exit 0; full: audit: clean)"
        status: pass
    human_judgment: false
  - id: D5
    description: "/home: every control inside .page-wrap is >=44x44 at 390 and 1440 (except the chart attribution link, ROADMAP 999.1); .score-num is a non-interactive span, unclipped, right-aligned"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/home.spec.ts#home controls are at least 44px and the score readout is a label (G-07-UI-4) @390 / @1440"
        status: pass
    human_judgment: false
  - id: D6
    description: "Whether the bleed-to-edge scrolling legend reads as scrollable on a real phone"
    verification: []
    human_judgment: true
    rationale: "Discoverability of a cut-off chip is a visual and touch UX judgment no assertion makes"

duration: 10min
completed: 2026-12-08
status: complete
---

# Phase 07 Plan 18: Phone legend scroller and sub-44px audit Summary

**On a 390px phone the 8-symbol chart legend is now one sideways-scrolling row of full-size toggle chips (plot moves up 104px, card 580 -> 476px), chip dots are provably the line colors via a `data-series-colors` probe, the score readout is a `5ch` label, and new audit rule A7 plus a /home sweep keep every control at 44px or more.**

## Performance

- **Duration:** about 10 min (start time was not captured; completion 2026-12-08T00:48Z)
- **Completed:** 2026-12-08T00:48:00Z
- **Tasks:** 2
- **Files modified:** 8 (3 source, 1 scss, 2 specs, 1 audit script, 1 contract)

## Accomplishments

- G-07-UI-3: below 768 `.stock-toggles` is `flex-wrap: nowrap; overflow-x: auto` with side bleed, focus-ring padding and scroll-padding. Chips keep 44px height, 2px border, dot, text and `aria-pressed`. Desktop and tablet are untouched (still wraps, overflow visible).
- Legend is a labelled group (`role="group"`, `aria-label="Chart symbols"`), an additive aria change.
- `data-series-colors` probe on `.chart-container` (SYMBOL:#HEX for titled series, from `series.options().color`) lets the test compare each chip dot with the drawn line at both widths.
- G-07-UI-4: `.score-num` `min-width: 40px` -> `5ch` (it is a span label, not a control). Audit rule A7 flags any px `min-width`/`min-height` under 44. A Playwright sweep proves every control in `/home` `.page-wrap` is at least 44x44 at 390 and 1440.
- UI-SPEC row D16 and the S2 sentence record the new phone legend.

## Measured legend geometry at 390x844 (8 symbols, THREE_RECS, reduced motion)

| | chip tops | legend box | toolbar -> plot | card height | plot height |
|---|---|---|---|---|---|
| RED (before) | 2285, 2285, 2285, 2337, 2337, 2337, 2389, 2389 (3 rows) | 148 | 180 | 580 | 280 |
| GREEN (after) | 2285 x 8 (1 row) | 60 | 76 | 476 | 280 |

GREEN legend scrollWidth is 810 against clientWidth 350, so the row scrolls. At 1440 nothing moved: flex-wrap wrap, overflow visible, chips on one row at the 1104px content width (legend 44, plot 360, card 536).

## RED failure lines

- `chart legend is one scrollable row on phone (G-07-UI-3) @390`: `expect(geo.flexWrap).toBe('nowrap')` at settings-chart.spec.ts:459, received `"wrap"`.
- `chart legend still wraps on desktop (G-07-UI-3) @1440`: `expect.poll(...readColors...).toBe(8)` at settings-chart.spec.ts:520, received 0 (no `data-series-colors` probe).
- Both failed on their target assertions, not on a selector or fixture.

## Audit A7

- RED: `bash tests/tools/audit-k-deck.sh frontend/src/app/pages/home` printed `[A7] frontend/src/app/pages/home/home.component.scss:278:   min-width: 40px;` and exited 1. The full-app audit had exactly this one finding.
- Self-test, planted `min-height: 43.5px` and `min-width: 40px`: exit 1 with exactly 2 `[A7]` lines.
- Self-test, planted `min-width: 44px`, `min-width: 5ch`, `min-width: 0`, `min-height: 48px`: `audit: clean`, exit 0.
- After the fix the full audit prints `audit: clean`.
- Diff against 686b061e for `audit-k-deck.sh` has no removed line: A7 only adds.

## /home 44px sweep result

Both instances pass at @390 and @1440. Every visible element in `.page-wrap` matching `a[href], button, [role="button"], [role="tab"], input, select, textarea, [tabindex]:not([tabindex="-1"])` is at least 44x44. The one skipped element is lightweight-charts' 35x19 TradingView attribution link inside `app-stock-chart .chart-container`, which the library's NOTICE requires and whose placement is ROADMAP 999.1. A throwaway run with the skip removed failed on exactly that link (A, 35x19) at both widths, so the sweep is not vacuous. `.score-num` checks: all SPAN, no tabindex/role/interactive ancestor, cursor not pointer, scrollWidth <= clientWidth + 1, right edges within 1px.

## Full gate

- `PW_PORT=4218 npx playwright test` over a11y, auth-pages, content-pages, data-pages, font-fallback, home, primitives, screens, settings-chart, shell and signal-deck: **195 passed, 0 failed, 0 skipped, 0 flaky** (1.1m).
- `settings-chart.spec.ts` alone: 14 passed (12 existing + 2 new). `home.spec.ts`: 12 passed (10 existing + 2 new instances of 1 title).
- Production build to `dist/verify-07-18` exited 0 with `Initial total 727.01 kB` (raw) / 179.67 kB estimated transfer. It prints the existing initial-bundle budget warning (500 kB), which predates this plan. The output directory was removed.
- `CHART_PALETTE = [` appears once and `stock-chart.component.ts` holds exactly 8 hex literals. `data-series-colors` and `aria-label="Chart symbols"` each appear once in the template.
- `stock-chart.component.ts` diff changes only the `seriesProbe` type/initial value and the body of `syncSeriesProbe`; no line of loadAll, toggleStock, colorFor, initChart or ngOnChanges was removed.
- Protected-file diff against 686b061e is empty. `git diff --name-only 686b061e HEAD -- frontend tests` lists the 13 expected files (6 from 07-17, 7 from 07-18).

## Task Commits

1. **Task 1 (tracer): 8-symbol legend on a phone**
   - RED `4a14ee57` (test)
   - GREEN `3b130b02` (fix)
2. **Task 2: Score readout as a text measure, A7, /home sweep, D16**
   - RED `ee06202f` (test)
   - GREEN `123f1b3a` (fix)
   - Contract `af820719` (docs)

**Plan metadata:** the docs commit that adds this SUMMARY and the STATE/ROADMAP updates follows this file.

## Files Created/Modified

- `frontend/src/app/shared/stock-chart/stock-chart.component.scss` - phone nowrap scrolling legend with bleed, focus-ring padding and scroll-padding
- `frontend/src/app/shared/stock-chart/stock-chart.component.html` - legend group label, `data-series-colors` attribute
- `frontend/src/app/shared/stock-chart/stock-chart.component.ts` - `colors` field on the series probe
- `frontend/src/app/pages/home/home.component.scss` - `.score-num` `min-width: 5ch`
- `tests/settings-chart.spec.ts` - 2 G-07-UI-3 tests and helpers (AxeBuilder import added)
- `tests/home.spec.ts` - G-07-UI-4 sweep, 2 instances
- `tests/tools/audit-k-deck.sh` - rule A7
- `.planning/phases/07-ui-rebuild/07-UI-SPEC.md` - D16 row and S2 sentence

## Decisions Made

- Scroll row over shrinking or truncating chips: chips stay 44px accessible toggles and every symbol stays reachable.
- Probe reads series options, so chip color equality cannot pass by both sides reading the same palette constant.
- `.score-num` is not enlarged to 44px: it is a non-interactive span label. The px value was only expressed as a text measure, and the touch-target rule is enforced for real controls by A7 and the sweep.

## Deviations from Plan

None - plan executed exactly as written.

Two small test-structure choices inside the plan's freedom: `openEight` does not poll for the color attribute (each test polls it after its geometry assertions), so the 390 RED fails on `flex-wrap` and the RED geometry is logged; the sweep gathers controls through `.page-wrap` then `querySelectorAll(selector)` instead of string-prefixing the selector list.

## Issues Encountered

None. The home.spec.ts file uses CRLF line endings, so the new section was appended with CRLF to match.

## Threat Flags

None. No new network endpoint, auth path or schema change. T-07-42 (reachable chips) is pinned by the focus-scroll, Space-toggle and axe checks. T-07-43 (`data-series-colors` exposes only symbol-to-palette colors for tickers already on the card) is accepted. T-07-44 (A7 only adds a finding class) is pinned by the diff gate and both self-tests.

## Known Stubs

None.

## Nothing pushed

No push was made. `main` is ahead of `origin/main` and stays unpushed, because `main` deploys to production through Netlify (D-10).

## UI-audit gap closure

| Gap | Closed by | Commits | Tests |
|---|---|---|---|
| G-07-UI-1 (deck card covered by sticky row, Approvals and Home) | 07-17 Tasks 1 and 2 | `fd2fb5a6`, `40f6b912`, `184fa868`, `92218d4e` | signal-deck.spec.ts: first-paint /approvals @390x844, scrolled-into-place @360x640 and @390x844, /home in-flow @360x640 and @390x844 |
| G-07-UI-2 (two identical check glyphs on phone) | 07-17 Task 3 | `224b92ca`, `5c8bbaf0`, `e0e7138e` | shell.spec.ts: center tab shows a deck glyph, not the Approve check @360x640 and @390x844 |
| G-07-UI-3 (legend wraps to 3 rows at 390 with 8 symbols) | 07-18 Task 1 | `4a14ee57`, `3b130b02`, `af820719` | settings-chart.spec.ts: legend is one scrollable row on phone @390; legend still wraps on desktop @1440 |
| G-07-UI-4 (`.score-num` px min-width under 44) | 07-18 Task 2 | `ee06202f`, `123f1b3a` | home.spec.ts: controls at least 44px and score readout is a label @390 and @1440; audit A7 self-tests |

The 999.1 chart items (right-scale label clipping, TradingView logo overlap) are untouched.

## Next Phase Readiness

All four UI-audit gaps (G-07-UI-1 to G-07-UI-4) are closed. Ready for phase 07 verification. D6 (legend scroll discoverability on a real phone) and 07-17's D5 (glyph legibility, Home row scroll) remain human judgments for UAT.

---
*Phase: 07-ui-rebuild*
*Completed: 2026-12-08*

## Self-Check: PASSED

- Modified files exist on disk and `git diff --name-only 686b061e HEAD -- frontend tests` lists the 13 expected files.
- Commits 4a14ee57, 3b130b02, ee06202f, 123f1b3a and af820719 all present in `git log e48818a4..HEAD` (5 commits, measured).
- All task acceptance criteria and plan-level verification commands re-run green.
