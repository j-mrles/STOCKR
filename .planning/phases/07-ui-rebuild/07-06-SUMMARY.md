---
phase: 07-ui-rebuild
plan: 06
subsystem: ui
tags: [angular, scss, home, signal-deck, news, modal, accessibility, playwright]
status: complete

requires:
  - phase: 07-ui-rebuild
    provides: "07-01 global primitives, 07-02 shell, 07-04/07-05 SignalDeckComponent (showApprovalsLink input)"
provides:
  - "Home leads with the embedded Signal Deck when a non-expired signal is pending at load, otherwise with the KPI row at Display 40"
  - "Home dashboard sections in K tokens: KPI row, highlight metrics, AI brief (card--deep), 5-column watchlist that restacks under 768, empty-watchlist line"
  - "Latest news block (up to 3 cream cards, noopener, See all news) hidden on error"
  - "Accessible Configure Watchlist modal (role=dialog, labelled, 44px Close, Escape, focus in/out) with a no-match status row"
  - "tests/home.spec.ts with 10 tests"
affects: [07-10, 07-12]

actuals:
  tokens: 11000
  tasks: 3
  commits: 4

plan_head_before: b0329fe6f5682af3dc18cbbebf386bac00dc46c4
plan_head_after: 632fb166ed2da42e908b680292a0bb031d88d5ab

tech-stack:
  added: []
  patterns:
    - "Six-track KPI grid: every card spans 2; the lead Portfolio Value card takes the full row below 1024 so the Display 40 figure never wraps mid-number"
    - "Global .tbl-head/.tbl-row phone rules (min-width 640, sticky first column) are overridden in the Home component so the watchlist restacks into two grid-area lines instead of scrolling"
    - "Modal focus: @ViewChild setter on the Close button focuses it when it renders; closeModal() refocuses the Configure Watchlist button"

key-files:
  created:
    - tests/home.spec.ts
  modified:
    - frontend/src/app/pages/home/home.component.ts
    - frontend/src/app/pages/home/home.component.html
    - frontend/src/app/pages/home/home.component.scss
    - frontend/src/app/app.component.html

key-decisions:
  - "showDeck is set once inside the existing getRecommendations next handler; the deck's own fetch is kept (accepted duplicate GET, RESEARCH Pattern 2)"
  - "Empty watchlist renders the line directly on green (Body on-green-secondary per UI-SPEC) instead of inside the cream table card, where that colour would fail contrast"
  - "Add Stock search input is wrapped in div.field.field--pill: the global .field rules are descendant selectors and do nothing when the class sits on the input itself"

requirements-completed: [UI-A, UI-B, UI-C, UI-D]

coverage:
  - id: D1
    description: "Home shows the deck with tally and Go to Approvals above the KPI row when signals are pending; with none (or only expired) the deck is absent and the KPI row is the first element after the header"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/home.spec.ts#home shows the deck above the KPI row when signals are pending, #home without pending signals has no deck and the KPI row leads"
        status: pass
    human_judgment: false
  - id: D2
    description: "Approving on Home follows the two-step flow: zero order requests before Confirm, one after; Done stays visible after 1s because pending is evaluated once per load"
    requirement: UI-B
    verification:
      - kind: e2e
        ref: "tests/home.spec.ts#home approve on the last pending card keeps Done visible"
        status: pass
    human_judgment: false
  - id: D3
    description: "Dashboard sections render in K tokens with no horizontal overflow at 360, 390, 768, 1024, 1440; audit is clean for pages/home"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/screens.spec.ts#screens /home @390, @1440 and overflow /home @360, @768, @1024 (5 passed)"
        status: pass
      - kind: command
        ref: "bash tests/tools/audit-k-deck.sh frontend/src/app/pages/home"
        status: pass
    human_judgment: false
  - id: D4
    description: "Latest news shows 3 safe-linking cards plus See all news, hides on a 500; modal is a labelled dialog with focus in, Escape out and focus return; no-match status row; empty watchlist line and 0 stocks"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/home.spec.ts (5 tests: latest news, news failure, accessible dialog, no-match status, empty watchlist line)"
        status: pass
    human_judgment: false
  - id: D5
    description: "Axe scans of /home at 390 and 1440, the watchlist-modal overlay and the account-menu overlay are clean"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/a11y.spec.ts#a11y /home @390, @1440, overlay watchlist-modal, overlay account-menu"
        status: fail
    human_judgment: true
    rationale: "All four fail on ONE node outside this plan: StockChartComponent .toggle-chip (AAPL, #7c4dff on #0d1117, 3.93:1), restyled in 07-10. Every Home-owned and shell node is axe-clean (verified by dumping node targets). Re-run these four after 07-10."
---

# Phase 7 Plan 06: Home Rebuild Summary

**Home leads with the embedded Signal Deck when signals are pending (once-per-load check), otherwise a Display 40 KPI row; the dashboard, a Latest news block and a fully keyboard-accessible Configure Watchlist modal are all in K tokens.**

## Performance

- **Tasks:** 3 (1 tracer, 2 auto)
- **Commits:** 4 (3 task commits + 1 deviation fix)
- **Files:** 4 modified, 1 created

## Accomplishments

- Tracer: `showDeck = signal(false)` set once in the existing recommendations handler; `<app-signal-deck *ngIf="showDeck()" [showApprovalsLink]="true">` sits under the header; root is `page-wrap dashboard`. The tracer verify (5 tests + production build) was re-run green before expansion.
- Dashboard: `kpi-card` KPI row (Today shows ▲/▼ and an explicit sign), lead card at Display 40 (32 under 768) when no deck is shown, gradient text removed from metrics, AI brief as `card--deep` with cream chips, watchlist as `table-card` with sentiment chips, 96px score bars and a two-line restack under 768. Dead `sentimentPalette` property deleted. SCSS rewritten as layout-only (audit clean).
- Latest news: `getLatestNews(3)`, up to 3 `card card-hover news-card` links with `target="_blank" rel="noopener"`, 3-line title clamp, See all news to `/news`; any error leaves the block hidden.
- Modal: `role="dialog" aria-modal="true" aria-labelledby`, 44px Close with `aria-label`, Escape handler, focus into Close on open and back to Configure Watchlist on close, `role="status"` no-match row, `aria-label` on Remove, scrollable body is a focusable labelled region.

## Task Commits

1. Task 1 (tracer): `fb4b7d3d` deck embed + 5 tests
2. Task 2: `605ae472` dashboard sections in K tokens
3. Task 3: `b7335d32` Latest news + accessible modal + 5 tests
4. Deviation: `632fb166` account menu role fix

## Deviations from Plan

**1. [Rule 3 - Blocking] Test query for the no-match row is `ZZ99`, not `ZZZZ`**
- **Found during:** Task 3
- **Issue:** `onModalSearchInput` deliberately offers any `^[A-Z]{1,10}$` query as a custom ticker, so `ZZZZ` yields one result and the no-match row can never show. Changing that logic would alter existing behaviour (Rule 1 of Behavior Preservation).
- **Fix:** The test types `ZZ99` (not a ticker shape, so zero results) and then `apple` to confirm the row disappears when hits exist. `modalSearchNoMatch` is exactly as specified.
- **Files modified:** tests/home.spec.ts

**2. [Rule 2 - Missing critical] Search hits made keyboard-operable**
- **Issue:** `.search-hit` divs were click-only, so a keyboard user could open the modal but not add a stock, contradicting the UI-SPEC keyboard row.
- **Fix:** `role="button" tabindex="0"` plus Enter/Space handler (`onHitKey`) calling the unchanged `addStockToWatchlist`.

**3. [Rule 3 - Blocking] Add Stock input wrapped in `div.field.field--pill`**
- **Issue:** Plan puts `field field--pill` on the input; the global rules are descendant selectors (`.field input`), so the classes would have no effect. A wrapper gives the intended Field spec; the input keeps `search-input` and gains an `aria-label`.

**4. [Rule 1 - Bug] Account menu axe violation (handoff item), shell file touched**
- **Found during:** Task 3 a11y run
- **Issue:** `aria-required-children`: the search input sat inside `role="menu"` in `app.component.html` (07-02).
- **Fix:** Removed `role="menu"` from the popover and wrapped only the menuitems/separator in `<div role="menu">`. Shell tests (`tests/shell.spec.ts`, all account-menu cases) still pass. Beyond a token-only change, as anticipated in the handoff.
- **Files modified:** frontend/src/app/app.component.html
- **Commit:** `632fb166`

**5. Empty watchlist line placed outside the cream card** (see key-decisions). The 5-column header and table card are not rendered when the list is empty.

**Total deviations:** 5 (3 Rule 3, 1 Rule 2, 1 Rule 1). **Impact:** none on scope; all additive or markup-only.

## Deferred Issues

- **Axe on `/home` (@390, @1440), `overlay watchlist-modal`, `overlay account-menu`:** each fails on a single `color-contrast` node, `.toggle-chip` AAPL in `StockChartComponent` (`#7c4dff` on `#0d1117`, 3.93:1). The plan explicitly leaves the chart to 07-10 ("leave its placement"); touching it here would collide with that plan. After 07-10 restyles the chart these four tests should pass with no further Home work. Recorded in the coverage block as D5 (fail, human_judgment).
- Note for 07-07: `/register` a11y failure remains owned by that plan.

## Verification Results

- `tests/home.spec.ts`: 10/10 pass
- `screens /home @390|@1440`, `overflow /home @360|@768|@1024`: 5/5 pass
- `tests/shell.spec.ts` and `tests/signal-deck.spec.ts` (deck/shell patterns), combined run with the above: 46 passed
- `bash tests/tools/audit-k-deck.sh frontend/src/app/pages/home`: `audit: clean`
- Production build: exit 0 (500 kB budget `Warning:` only)
- `git diff main -- frontend/src/app/core`: empty
- a11y: see Deferred Issues

## Known Stubs

None.

## Threat Flags

None. T-07-14 (single deck component, zero orders before Confirm), T-07-15 (noopener asserted on every card) and T-07-16 (interpolation and `[href]` only) are mitigated and tested.

## Self-Check: PASSED

- tests/home.spec.ts and 07-06 source files exist; commits fb4b7d3d, 605ae472, b7335d32, 632fb166 found in `git log`.
- Acceptance greps: `showDeck = signal(false)`, `showDeck.set(recs.some(`, `class="page-wrap dashboard"`, `<app-signal-deck *ngIf="showDeck()" [showApprovalsLink]="true"`, `role="dialog"`, `aria-modal="true"`, `aria-label="Close"`, `rel="noopener"`, `getLatestNews(3)`, `modalSearchNoMatch` all present.
