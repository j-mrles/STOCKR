---
phase: 07-ui-rebuild
plan: 08
subsystem: ui
tags: [angular, scss, portfolio, analytics, tables, accessibility, playwright]
status: complete

requires:
  - phase: 07-ui-rebuild
    provides: "07-01 global primitives (table-card, kpi-card, chip, alert, card, stack), mocked Playwright harness, audit tool"
provides:
  - "Portfolio in K: three KPI cards, Holdings and Active Orders table cards, keyboard-operable sort headers, next-step empty state, recoverable error state"
  - "Analytics in K: allocation card list, Trade History table card, next-step empty state"
  - "tests/data-pages.spec.ts with 7 mocked tests"
affects: [07-12]

actuals:
  tokens: 7900
  tasks: 2
  commits: 2

plan_head_before: bfc0f2970a65b490d4acddf3ecebc9164f7302db
plan_head_after: bd018f88a5c5aafbb0010361548c4c852d2c6f7a

tech-stack:
  added: []
  patterns:
    - "Table cards: .table-card[role=region][tabindex=0][aria-label] wraps .tbl-head/.tbl-row grids; global phone rule gives 640px min width and sticky first column"
    - "Side chips sit inside the cell that keeps .buy/.sell, never on the chip itself (the global .buy/.sell colour would override the chip colour)"
    - "Sort headers are role=button spans with Enter/Space handlers plus sr-only sort text; no aria-sort"

key-files:
  created:
    - tests/data-pages.spec.ts
    - .planning/phases/07-ui-rebuild/deferred-items.md
  modified:
    - frontend/src/app/pages/portfolio/portfolio.component.html
    - frontend/src/app/pages/portfolio/portfolio.component.scss
    - frontend/src/app/pages/portfolio/portfolio.component.ts
    - frontend/src/app/pages/analytics/analytics.component.html
    - frontend/src/app/pages/analytics/analytics.component.scss
    - frontend/src/app/pages/analytics/analytics.component.ts

key-decisions:
  - "Sort state is carried by sr-only text (', sorted ascending/descending') plus an aria-hidden arrow instead of aria-sort, because aria-sort on role=button is an axe critical violation (planned deviation from UI-SPEC line 443 wording)"
  - "Connection message uses role=alert when it contains 'Failed' and role=status otherwise (template bindings only)"
  - "Phone table columns use fixed widths with 8px gaps and 14px type so header and rows align inside the 640px minimum"

requirements-completed: [UI-A, UI-C, UI-D]

coverage:
  - id: D1
    description: "Portfolio shows three KPI cards (Day Change with sign, arrow and gain/loss colour), Holdings and Active Orders table cards with solid side chips and neutral status chips"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/data-pages.spec.ts#data portfolio renders holdings"
        status: pass
    human_judgment: false
  - id: D2
    description: "Holdings headers are keyboard-operable (Enter and Space sort, Space does not scroll) and announce the sort state through sr-only text; no aria-sort attribute"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/data-pages.spec.ts#data portfolio header sorts by keyboard"
        status: pass
      - kind: command
        ref: "grep -c aria-sort portfolio.component.html prints 0"
        status: pass
    human_judgment: false
  - id: D3
    description: "Empty states show the verbatim first line then the next-step line and a Go to Approvals link that lands on /approvals (Portfolio and Analytics)"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/data-pages.spec.ts#data portfolio empty state, #data analytics empty state"
        status: pass
    human_judgment: false
  - id: D4
    description: "Portfolio load error keeps 'Failed to load positions' in a role=alert followed by the recovery line"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/data-pages.spec.ts#data portfolio error state"
        status: pass
    human_judgment: false
  - id: D5
    description: "Analytics renders the allocation list and the Trade History table with solid BUY/SELL chips"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/data-pages.spec.ts#data analytics renders allocation and trades"
        status: pass
    human_judgment: false
  - id: D6
    description: "At 390 the Holdings, Orders and Trades tables scroll inside a focusable region while the page has no horizontal overflow; no overflow from 360 to 1440"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/data-pages.spec.ts#data tables scroll inside their region @390; tests/screens.spec.ts overflow /portfolio and /analytics @360/@768/@1024"
        status: pass
    human_judgment: false
  - id: D7
    description: "/portfolio and /analytics pass axe at 390 and 1440 (default fixtures), and a one-off axe run with active orders and a sorted header at 360-1440 was clean"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/a11y.spec.ts#a11y /portfolio @390, @1440, a11y /analytics @390, @1440"
        status: pass
    human_judgment: false
  - id: D8
    description: "Both page directories are free of raw colour literals and legacy tokens; production build exits 0"
    requirement: UI-D
    verification:
      - kind: command
        ref: "bash tests/tools/audit-k-deck.sh frontend/src/app/pages/analytics frontend/src/app/pages/portfolio (audit: clean); npm --prefix frontend run build -- --configuration production (exit 0, Initial total 736.26 kB)"
        status: pass
    human_judgment: false
  - id: D9
    description: "Visual polish of the two pages at 390 and 1440 (spacing, chip proportions, sticky column look while scrolled)"
    verification: []
    human_judgment: true
    rationale: "Screenshots were reviewed once by eye and look correct; final taste review belongs to the phase UI checkpoint"
---

# Phase 7 Plan 08: Portfolio and Analytics Summary

**Portfolio and Analytics are rebuilt on the K table cards, KPI cards and alerts, with next-step empty states, a recovery line on the Portfolio error, and Holdings headers that sort from the keyboard and announce their direction without aria-sort.**

## Accomplishments

- Tracer (Portfolio): `RouterLink` added to imports (the only TS change), KPI cards with explicit sign, arrow and gain/loss colour, Holdings and Active Orders table cards with `role="region"` and `tabindex="0"`, solid BUY/SELL chips and neutral status chips, `.connection-message` as success/error/info alert by its existing text, `.connect-banner` as a stacked `card--xl`, error alert with the recovery line, empty card with `Go to Approvals`. The tracer verify (4 tests, screens, overflow, a11y, audit, production build) was re-run green before moving on.
- Analytics: allocation rows on a cream card (green-900 fill on a cream-200 pill track, tabular percent), Trade History table card with solid BUY/SELL chips, empty card with the next step and `Go to Approvals`.
- `tests/data-pages.spec.ts`: 7 tests (4 Portfolio, 2 Analytics, 1 scroll-region test at 390). Orders fixtures are used in the render and scroll tests so the Orders table is covered. All assert `state.unexpected` is empty.

## Task Commits

1. Task 1 (tracer): `1d429b09` Portfolio in K
2. Task 2: `bd018f88` Analytics in K and remaining tests

## Deviations from Plan

**1. [Rule 1 - Bug] Absolutely positioned sr-only sort text escaped the scroll region**
- **Found during:** Task 1 (overflow /portfolio @360 failed by 85px)
- **Issue:** the `.sr-only` sort text is `position: absolute`; with no positioned ancestor inside `.table-card`, it was not clipped by the region and widened the page.
- **Fix:** `.sort { position: relative }` in the Portfolio SCSS.
- **Commit:** `1d429b09`

**2. [Rule 3 - Blocking] Keyboard sort test uses Shares, not Symbol**
- **Found during:** Task 1
- **Issue:** the plan asks to assert that the order changes after Enter on the Symbol header. `sortedPositions()` subtracts values as numbers, so a string field gives NaN and the order never changes (pre-existing logic; TS logic must stay untouched). The test uses the numeric Shares header, which exercises the identical Enter/Space code path.
- **Files modified:** tests/data-pages.spec.ts
- **Logged:** `.planning/phases/07-ui-rebuild/deferred-items.md`

**3. [Rule 2 - Missing critical] Connection message role**
- The success/info message gets `role="status"` and the error message `role="alert"` (template binding only), so the message is announced.

**4. Markup additions that do not change the contract:** page header content wrapped in a `div` (the global `.page-header` is a flex row), a visible aria-hidden sort arrow beside the sr-only text, and `.empty-lead` weight on the first empty-state line. The card empty states override the global `.empty-state` horizontal padding (which is 0) in component SCSS.

**Total deviations:** 4 (1 Rule 1, 1 Rule 3, 1 Rule 2, 1 additive). **Impact:** none on scope.

## Deferred Issues

- Sorting Holdings by Symbol has no effect (pre-existing NaN comparator in `sortedPositions()`); recorded in `deferred-items.md` for a later logic fix.

## Verification Results

| Check | Result |
|---|---|
| `PW_PORT=4208 npx playwright test tests/data-pages.spec.ts tests/screens.spec.ts tests/a11y.spec.ts -g "data \|/analytics @\|/portfolio @"` | 21 passed |
| `bash tests/tools/audit-k-deck.sh frontend/src/app/pages/analytics frontend/src/app/pages/portfolio` | `audit: clean` |
| `npm --prefix frontend run build -- --configuration production` | exit 0, 500 kB budget `Warning:` only (Initial total 736.26 kB) |
| `git diff main` on both `.ts` files | only `RouterLink` import and `imports` entry added |
| `grep -c aria-sort portfolio.component.html` | 0 |

## Known Stubs

None.

## Threat Flags

None. T-07-19 mitigated: interpolation and existing pipes only, no HTML binding, TS diff limited to the RouterLink import. T-07-SC: no package added.

## Self-Check: PASSED

- All 6 component files, `tests/data-pages.spec.ts` and `deferred-items.md` exist.
- Commits `1d429b09` and `bd018f88` found on `phase-07-ui-rebuild`; plan commit count measured at 2 from the ledger.
