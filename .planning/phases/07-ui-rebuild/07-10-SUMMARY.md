---
phase: 07-ui-rebuild
plan: 10
subsystem: ui
tags: [angular, scss, settings, learn, lightweight-charts, accessibility, playwright]
status: complete

requires:
  - phase: 07-ui-rebuild
    provides: "07-01 global primitives (card, card--deep, chip, segmented, btn-*, form-field, alert, alert-next, spinner, page-wrap), mocked Playwright harness, audit tool; 07-06 Home with the embedded chart"
provides:
  - "Settings in K: 640px Robinhood card with Connected/Not Connected chip, Disconnect as btn-danger, Sign In/Verify/Connect as btn-primary, 'Cancel Robinhood sign-in' ghost buttons, sign-in and MFA recovery lines, dashed cream-200 dev card"
  - "Learn as static deep-green cards in a 1/2/3 column grid, copy unchanged"
  - "Stock chart on a cream card: canvas theme read once from CSS tokens, single CHART_PALETTE list, autoSize with 360px/280px container, segmented period tabs, bordered toggle chips with a colored dot"
  - "tests/settings-chart.spec.ts with 4 mocked tests"
affects: [07-12]

actuals:
  tokens: 9200
  tasks: 3
  commits: 3

plan_head_before: f908ec67243e008567ace82468af008d68d2a9e0
plan_head_after: 1c16a564b965da1f7ffb41cd9e16ff745b116c72

tech-stack:
  added: []
  patterns:
    - "Canvas libraries that cannot read CSS variables read tokens once at init: getComputedStyle(document.documentElement).getPropertyValue(name).trim()"
    - "Single palette line (CHART_PALETTE) is the only colour literal list in a component file; the audit skips it"
    - "lightweight-charts autoSize: true follows a container whose height is set in SCSS (360px, 280px below 768px), replacing the width-only ResizeObserver"

key-files:
  created:
    - tests/settings-chart.spec.ts
  modified:
    - frontend/src/app/pages/settings/settings.component.html
    - frontend/src/app/pages/settings/settings.component.scss
    - frontend/src/app/pages/learn/learn.component.html
    - frontend/src/app/pages/learn/learn.component.scss
    - frontend/src/app/shared/stock-chart/stock-chart.component.ts
    - frontend/src/app/shared/stock-chart/stock-chart.component.html
    - frontend/src/app/shared/stock-chart/stock-chart.component.scss

key-decisions:
  - "Settings and Learn TS are untouched (diff against main is empty); every handler, binding and label is kept except the specified Cancel rename"
  - "The mocked sign-in error test answers HTTP 200 with success:false, because the component only shows result.message for that shape (a 4xx lands in the generic 'Connection error. Please try again.' branch, which gets the same recovery line)"
  - "Settings header and cards both sit in one 640px column so the title aligns with the card edge"
  - "Learn section h2 spacing comes from the page-wrap gap (32) instead of an extra margin-top 32, which would have doubled the gap"

patterns-established:
  - "Chart empty message is an absolute overlay inside the 360px container rather than a block below an empty canvas"

requirements-completed: [UI-A, UI-C, UI-D]

coverage:
  - id: D1
    description: "Settings shows a 640px Robinhood card with a Connected gain chip and a Disconnect button when connected"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#settings connected shows the Connected chip and Disconnect"
        status: pass
    human_judgment: false
  - id: D2
    description: "A Robinhood sign-in error shows the existing message plus 'Check your Robinhood username and password, then tap Sign In again.' in a role=alert block, and the 'Cancel Robinhood sign-in' button is visible"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#settings sign-in error shows the recovery line"
        status: pass
    human_judgment: false
  - id: D3
    description: "MFA error recovery line 'Check the code, then tap Verify again.' and the Verify-step Cancel rename"
    requirement: UI-C
    verification:
      - kind: command
        ref: "grep of settings.component.html (both strings present; Cancel Robinhood sign-in appears twice)"
        status: pass
    human_judgment: true
    rationale: "The MFA step is rendered by the same template branch but no mocked test drives the MFA error path end to end"
  - id: D4
    description: "Chart area is 360px tall at 1440 and 280px at 390, sits on a cream card, the main canvas paints rgb(255,248,236) from the --card token, and the chart follows the container width after a viewport change"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart sizes and themes @1440 and @390"
        status: pass
    human_judgment: false
  - id: D5
    description: "Period tabs expose role=tab with exactly one aria-selected=true that moves on click"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/settings-chart.spec.ts#chart period tabs expose selection"
        status: pass
    human_judgment: false
  - id: D6
    description: "/settings, /learn and /home screens, overflow (360/768/1024) and axe scans (390 and 1440) pass; the 07-06 handoff scans (/home @390, @1440, overlay watchlist-modal, overlay account-menu) pass"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/screens.spec.ts + tests/a11y.spec.ts -g '/home @|/settings @|/learn @|watchlist-modal|account-menu' (25 + 4 passed)"
        status: pass
    human_judgment: false
  - id: D7
    description: "Files hold no raw colour literal except the CHART_PALETTE line; production build exits 0"
    requirement: UI-D
    verification:
      - kind: command
        ref: "bash tests/tools/audit-k-deck.sh settings learn stock-chart (audit: clean); palette check (1 CHART_PALETTE line, 8 hex); npm --prefix frontend run build -- --configuration production (exit 0)"
        status: pass
    human_judgment: false
  - id: D8
    description: "Eight simultaneous chart series stay distinguishable on cream"
    verification: []
    human_judgment: true
    rationale: "Backstop in UI-SPEC: all 8 colours are specified at >= 4.73:1 on the card, but the mock only has 4 symbols; a screenshot with 4 series looked clear, an 8-line check belongs to the phase UI checkpoint"
---

# Phase 7 Plan 10: Settings, Learn and Stock Chart Summary

**Settings, Learn and the shared stock chart are rebuilt on the K surfaces: a 640px Robinhood card with a danger Disconnect, the specified Cancel rename and sign-in/MFA recovery lines, static deep-green Learn cards, and a cream chart whose canvas theme is read once from CSS tokens with an 8-colour CHART_PALETTE, a 360/280px autoSize area, segmented ARIA period tabs and bordered toggle chips.**

## Accomplishments

- Tracer (Settings): `.settings-card` is a `.card` in a 640px column; the status chip is `chip--gain` when connected and `chip--neutral` otherwise; Disconnect is `btn-danger`; Connect Robinhood, Sign In, Verify and the dev buttons are `btn-primary`; both Cancel buttons are `btn-ghost` reading `Cancel Robinhood sign-in`; `.form-error` is a `role="alert"` `alert--error` that keeps the message and adds an `.alert-next` line (sign-in or MFA variant by `showMfaForm()`); the dev card is a dashed 2px `--border-input` card on `--cream-200`. Login-form labels gained `for`/`id` so the fields are properly labelled. Tracer gate (auto-equivalent, no human-check in verify): the tracer verify was run green before expanding.
- Learn: `.learn-card` gains `card--deep` (static, no hover), `.cards-grid` is 1 column under 768, 2 from 768, 3 from 1280; `h3` 16/800 on-green, text 16 on-green-secondary.
- Chart: `PALETTE` replaced by the single-line `CHART_PALETTE` (the 8 approved colours) feeding `colorFor()` and series creation; `initChart()` reads `--card`, `--ink-secondary`, `--cream-200` and `--ink-muted` once through a trimmed reader; `autoSize: true` replaces the fixed `height: 320` and width-only observer; the dashed projection (`LineStyle.Dashed`) is unchanged. Template: `card card--xl`, `segmented` tablist with `role="tab"` and `aria-selected`, toggle chips with `aria-pressed` and a decorative dot, scrim overlay (`--card-scrim`) with `spinner--lg`, `.chart-empty` copy kept.
- `tests/settings-chart.spec.ts`: 4 mocked tests; every one asserts `state.unexpected` is empty. The sign-in POST is fulfilled through the mock override helper with fake credentials and Disconnect is never clicked (T-07-22).

## 07-06 Handoff Result

`MSYS_NO_PATHCONV=1 PW_PORT=4210 npx playwright test tests/a11y.spec.ts -g "/home @|watchlist-modal|account-menu"` : **4 passed** (`/home @390`, `/home @1440`, `overlay account-menu`, `overlay watchlist-modal`). The `.toggle-chip` contrast failure (`#7c4dff` on `#0d1117`, 3.93:1) is gone because chips are now on cream with ink text and the colour lives only on the dot.

## Task Commits

1. Task 1 (tracer): `562b7d30` Settings in K with Robinhood card, renamed Cancel and sign-in recovery lines
2. Task 2: `0b3acf07` Learn as static deep-green cards in a 1/2/3 column grid
3. Task 3: `1c16a564` stock chart on cream with token-read canvas theme, CHART_PALETTE and responsive height

## Deviations from Plan

**1. [Rule 2 - Missing critical functionality] Login-form labels were not associated with their inputs**
- **Found during:** Task 1
- **Issue:** the original `<label>`s had no `for`, so the username, password and code inputs had no accessible name (it was invisible to axe only because the form is hidden until Connect is clicked). The new spec also needs `getByLabel`.
- **Fix:** added `for`/`id` pairs (`rh-username`, `rh-password`, `rh-mfa`). Template only; no TS change.
- **Commit:** `562b7d30`

**2. [Plan adjustment] Sign-in error fixture uses HTTP 200 with `success: false`, not 401**
- The plan allowed shaping the override to the component's existing handling: `submitLogin` reads `result.message` only from a successful HTTP response; a 401 reaches the `error:` branch and shows "Connection error. Please try again." The test therefore answers 200 `{ success: false, ... message: 'Invalid credentials' }`.
- **Commit:** `562b7d30`

**3. [Plan adjustment] Learn h2 margin-top 32 not added on top of the page gap**
- `.page-wrap` already provides a 32px gap between sections, so an extra 32px margin would have produced 64px; spacing between sections is 32 as specified.
- **Commit:** `0b3acf07`

**4. Additive items:** `aria-pressed` on toggle chips, `aria-label="Chart period"` on the tablist, `role="status"` on the chart loading overlay and the Settings success message, `.chart-empty` is an overlay inside the 360px container so the empty state does not stack below a blank canvas, a `.settings-column` wrapper holding header and cards, and page-header title/subtitle wrapped in a div on Settings and Learn (global `.page-header` is a flex row).

**Total deviations:** 1 Rule 2, 2 plan adjustments, plus additive markup. **Impact:** none on scope.

## Verification Results

| Check | Result |
|---|---|
| `PW_PORT=4210 npx playwright test tests/settings-chart.spec.ts tests/screens.spec.ts tests/a11y.spec.ts -g "chart\|settings\|/home @\|/settings @\|/learn @"` | 25 passed |
| `-g "/learn @"` (screens, overflow, a11y) | 7 passed |
| Handoff: `tests/a11y.spec.ts -g "/home @\|watchlist-modal\|account-menu"` | 4 passed |
| `bash tests/tools/audit-k-deck.sh frontend/src/app/shared/stock-chart frontend/src/app/pages/settings frontend/src/app/pages/learn` | `audit: clean` |
| Palette check (1 `CHART_PALETTE = [` line, exactly 8 hex literals in the .ts) | pass |
| `npm --prefix frontend run build -- --configuration production` | exit 0, 500 kB budget `Warning:` only (Initial total 724.07 kB) |
| `git diff main --stat` on settings.component.ts and learn.component.ts | empty |

## Known Stubs

None.

## Threat Flags

None. T-07-22 mitigated (Settings TS untouched, tests use fulfilled mock endpoints with fake credentials and assert no unexpected request). T-07-23 accepted (Disconnect behaviour unchanged, danger style). T-07-SC: no package added.

## Observations (out of scope)

- With the mocked data the chart prints each series' last-value label three times on the price scale (for example MSFT 437.63 x3). The scale labels come from `lastValueVisible` plus the series `title` and were not changed here; worth a look at the phase UI checkpoint.

## Self-Check: PASSED

- All 7 modified files and `tests/settings-chart.spec.ts` exist.
- Commits `562b7d30`, `0b3acf07` and `1c16a564` found on `phase-07-ui-rebuild`; plan commit count measured at 3 from the ledger.
