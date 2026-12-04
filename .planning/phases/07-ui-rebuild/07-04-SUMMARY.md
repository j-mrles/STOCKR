---
phase: 07-ui-rebuild
plan: 04
subsystem: ui
tags: [angular, signals, signal-deck, approvals, playwright, safety]

requires:
  - phase: 07-ui-rebuild
    provides: "07-01 global primitives (.card, .btn-round, .chip, .alert, .card--deep, .spinner, .sr-only), 07-02 shell, 07-03 axe gate, tests/helpers/mock-api.ts"
provides:
  - "SignalDeckComponent (app-signal-deck) with the Approvals logic moved verbatim plus deckIndex, leaving, actionError, advance, firstSentence"
  - "ApprovalsComponent reduced to page header, Analyze bar and deck reload hook"
  - "tests/signal-deck.spec.ts: 15 mocked D-12 deck tests"
affects: [07-05, 07-06]

actuals:
  tokens: 9480
  tasks: 2
  commits: 2

plan_head_before: 66c2d1c147a0216f43838683fe6da48c90b287f1
plan_head_after: e67cad9a2c26cb4ade759d6327e288820f832088

tech-stack:
  added: []
  patterns:
    - "One-element currentCard array + ngFor trackBy id so the card node is recreated per card"
    - "D-02 advance: matchMedia reduced-motion check, else 250ms timer with a leaving signal that ignores presses"
    - "ViewChild setters (confirmBtn, deckTicker, doneHeading) move focus; a private flag gates the ticker focus to post-advance only"
    - "Expanded block always rendered with [hidden] so aria-controls resolves"

key-files:
  created:
    - frontend/src/app/shared/signal-deck/signal-deck.component.ts
    - frontend/src/app/shared/signal-deck/signal-deck.component.html
    - tests/signal-deck.spec.ts
  modified:
    - frontend/src/app/pages/approvals/approvals.component.ts
    - frontend/src/app/pages/approvals/approvals.component.html

key-decisions:
  - "Order logic moved verbatim: approve is reachable only from the Confirm button's confirmAction(rec.id); a card in the submitting state removes the Confirm button from the DOM so a second press is impossible"
  - "Reject failure re-homed to deck-level actionError with the identical text 'Rejection failed. Please try again.'"
  - "No touch, pointer or key bindings and no HostListener anywhere in the deck (negative grep gate prints nothing)"
  - "approvals.component.scss left untouched: it still styles the page Analyze bar; its old card rules are dead and 07-05 owns the cleanup"

patterns-established:
  - "Deck tests run with PW_PORT=4204 npx playwright test tests/signal-deck.spec.ts; deck a11y with tests/a11y.spec.ts -g 'deck|approvals'"

requirements-completed: [UI-B, UI-C, UI-D]

coverage:
  - id: D1
    description: "Approving needs two presses: Approve opens the confirmation sentence, only Confirm sends the one order request; none before Confirm, none on Go Back"
    requirement: UI-B
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck approve happy path: no order before Confirm, one after"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck Go Back after Approve sends nothing"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck Confirm is disabled while submitting"
        status: pass
    human_judgment: false
  - id: D2
    description: "Reject needs Confirm and posts once; a failed reject shows the deck alert; order errors show the verbatim backend message with the retry line and the Approve row returns"
    requirement: UI-B
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck Reject then Confirm posts once"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck reject failure shows the deck alert"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck order error shows the verbatim message and allows retry"
        status: pass
    human_judgment: false
  - id: D3
    description: "One card at a time with Signal N of M, explicit Next signal / Finish only, Done and Review signals, tally statuses"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck progress advances and the last card reads Finish"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck Done and Review signals"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck tally statuses"
        status: pass
    human_judgment: false
  - id: D4
    description: "Pitch is the first sentence (D-06), full reasoning and 11 signal cells under Tell me more"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck pitch is the first sentence (D-06)"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck Tell me more toggles details"
        status: pass
    human_judgment: false
  - id: D5
    description: "Loading, empty, load error and expired states render with the existing copy"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck empty state"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck load error"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck expired card"
        status: pass
    human_judgment: false
  - id: D6
    description: "Focus moves to Confirm when it opens and to the new card heading after advancing"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck focus moves to Confirm, then to the next card heading"
        status: pass
    human_judgment: false
  - id: D7
    description: "Deck has no axe serious/critical violations on /approvals (390, 1440) and the expanded, confirming and done overlays"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/a11y.spec.ts -g 'deck|approvals' (5 passed)"
        status: pass
    human_judgment: false
  - id: D8
    description: "No touch, pointer, key or HostListener bindings and no innerHTML in the deck"
    requirement: UI-B
    verification:
      - kind: other
        ref: "! grep -nE 'touchstart|touchmove|touchend|pointerdown|pointermove|keydown|keyup|keypress|HostListener|innerHTML' on both deck files (prints nothing)"
        status: pass
    human_judgment: false
  - id: D9
    description: "The D-02 250ms leave animation timing path (non-reduced motion) and the absence of the 3px overflow at 768 are not asserted by a test"
    verification: []
    human_judgment: true
    rationale: "All deck tests run under emulated reduced motion (immediate advance). The 250ms timer branch is reviewed by reading; deck styling and keyframes belong to 07-05"

duration: 20min
completed: 2026-12-03
status: complete
---

# Phase 7 Plan 04: Signal Deck Summary

**SignalDeckComponent now owns the verbatim-moved Approvals approval logic and every UI-SPEC deck state; Approvals hosts it, and 15 mocked Playwright tests prove no order request exists before Confirm and exactly one after.**

## Performance

- **Duration:** ~20 min (2026-12-03T16:23Z to 16:32Z, plus reading)
- **Tasks:** 2 (1 tracer, 1 auto)
- **Files:** 5 (3 created, 2 modified)

## Accomplishments

- **Task 1 (tracer):** `SignalDeckComponent` (standalone, OnPush, `app-signal-deck`) created. `recommendations`, `loading`, `loadError`, `cardState`, `loadRecommendations`, `toggleExpand`, `startConfirm`, `cancelConfirm`, `confirmAction`, `getAge`, `getTimeRemaining`, `isExpired`, `getCardState`, `getConfirmText`, `formatSignalValue` moved with identical bodies and copy. `ApprovalsComponent` keeps only `analyzing`, `analyzeError`, `lastRunAt`, `triggerAnalysis`, `getLastRunLabel` and calls `this.deck?.loadRecommendations()` after a successful Analyze. Round Reject/Approve buttons keep `btn-reject`/`btn-approve`, their aria-labels and hidden "Reject"/"Approve" text.
- **Task 2:** loading spinner, load-error alert with recovery line, empty card, risk/expiry/age sub-row, strength word plus three decorative dots, indicator chips (omitted per null value), always-rendered expanded block (full reasoning only when it adds to the pitch, 11 signal cells or "Signal data unavailable"), order-error alert with retry line, rejected/approved outcome panels, expired Next signal, Done and Review signals, tally with `aria-current` and footnote, focus management, D-02 advance timing.
- **Tracer gate:** Task 1 `<verify>` (2 deck tests, production build, negative binding grep) re-confirmed before expansion; "Tracer verified end-to-end, expanding".
- **Safety proof:** `orderPosts` is asserted 0 after Approve, 0 after Go Back, and 1 after Confirm; the submitting panel removes the Confirm button (count 0) and a forced click on the panel leaves `orderPosts` at 1; every test ends with `unexpected` equal to `[]`. No test can reach a real host (mock aborts and records unexpected non-GETs and the production host).

## Task Commits

1. **Task 1 (tracer): deck with moved logic, Approvals host wiring, request-count tests** - `4ed47308` (feat)
2. **Task 2: every deck state, tally, focus, D-02 timing, full D-12 inventory** - `e67cad9a` (feat)

## Files Created/Modified

- `frontend/src/app/shared/signal-deck/signal-deck.component.ts` - deck logic, `firstSentence`, advance timing, focus setters
- `frontend/src/app/shared/signal-deck/signal-deck.component.html` - deck template, all states, tally
- `frontend/src/app/pages/approvals/approvals.component.ts` - page host (slimmed)
- `frontend/src/app/pages/approvals/approvals.component.html` - header, Analyze bar, `<app-signal-deck />`
- `tests/signal-deck.spec.ts` - 15 tests (title prefix `deck`)

## Decisions Made

See `key-decisions` in the frontmatter.

## Deviations from Plan

**1. [Rule 2 - Missing critical] Clear stale reject error before a new reject**
- **Found during:** Task 1
- **Issue:** with `actionError` now a persistent deck signal, an old "Rejection failed" alert would stay after a later successful reject.
- **Fix:** `this.actionError.set(null)` at the start of the reject branch of `confirmAction` (approve branch untouched), and cleared in `advance()`/`reviewSignals()`.
- **Files modified:** signal-deck.component.ts
- **Commit:** 4ed47308

**2. [Rule 1 - Bug] Reload during the 250ms leave window**
- **Found during:** Task 2
- **Issue:** Analyze Now reloading the deck while the leave timer is pending would advance `deckIndex` after the reload reset it to 0.
- **Fix:** `loadRecommendations` clears the timer and `leaving` first.
- **Files modified:** signal-deck.component.ts
- **Commit:** e67cad9a

**3. [Rule 3 - Acceptance wording] Tally status words rendered literally in the template**
- **Found during:** Task 2 acceptance check
- **Issue:** acceptance requires "Now showing" and "Up next" in the template, but they only existed in `tallyStatus()`.
- **Fix:** an `ngSwitch` renders both words literally; `tallyStatus()` still returns the words as specified.
- **Commit:** e67cad9a

**Total deviations:** 3 auto-fixed (1 Rule 1, 1 Rule 2, 1 Rule 3). **Impact:** none on order logic; the two moved-code additions sit outside the approve path.

## Issues Encountered

- `tests/screens.spec.ts` `overflow /approvals @768` reports 3px horizontal overflow (scrollWidth 771 vs 768; the deck article's content measures 751 vs 728 client width). The deck has no layout styles until 07-05 (this plan adds none by design; the spec header says route tests go green as later plans restyle). The other approvals screens/shell tests, the 5 axe approvals/deck scans and all 15 deck tests pass. Deferred to 07-05.
- `approvals.component.scss` still holds dead card rules and a per-page `.spinner` copy; cleanup belongs to 07-05 (UI-SPEC Rule 7).
- `git diff main -- frontend/src/app/core frontend/src/app/app.routes.ts` is empty.

## Known Stubs

None.

## Threat Flags

None. T-07-08 to T-07-11 mitigated as planned (verbatim `confirmAction`, tests for request counts, no input bindings, interpolation only, re-homed reject alert); T-07-SC no package added.

## User Setup Required

None.

## Next Phase Readiness

Ready for 07-05 (deck styling, keyframes, phone layout, scss cleanup, 768 overflow). CSS hooks are in the markup: `.deck-eyebrow`, `.deck-card`, `.deck-card--leaving`, `.deck-ticker`, `.deck-ticker--long`, `.deck-pitch`, `.deck-chips`, `.strength-dots`, `.card-expanded`, `.deck-full-reasoning`, `.action-row`, `.confirmation-row`, `.deck-empty`, `.deck-done-word`, `.deck-done-copy`, `.deck-tally`, `.tally-scroll`, `.tally-row`, `.tally-status`, `.tally-note`, plus `.deck`, `.deck-column`, `.deck-eyebrow-row`, `.deck-meta`, `.deck-strength`, `.submitting-row`, `.outcome-row`, `.deck-done`, `.deck-alert`. Home (plan 07-06) embeds with `[showApprovalsLink]="true"`.

## Self-Check: PASSED

Created files exist (deck ts/html, spec, this summary); commits `4ed47308` and `e67cad9a` found on `phase-07-ui-rebuild`; plan commit count measured at 2 from the ledger; 15/15 deck tests, 5/5 a11y approvals/deck scans, production build exit 0, negative binding grep clean.
