---
phase: 07-ui-rebuild
plan: 05
subsystem: ui
tags: [angular, scss, signal-deck, approvals, playwright, motion, accessibility]

requires:
  - phase: 07-ui-rebuild
    provides: "07-01 global primitives (.card, .card--deep, .btn-round, .chip, .alert, .spinner, .stack), 07-02 tab bar, 07-03 axe gate, 07-04 SignalDeckComponent markup and 15 deck tests"
provides:
  - "signal-deck.component.scss: deck band, stacked cream card, Hero ticker, tally column, phone layout, D-02 keyframes"
  - "Restyled Approvals page (header, Analyze bar, recovery alert) with only layout rules in its scss"
  - "8 added deck tests (23 total): sticky action row at 360x640 and 390x844, keyboard (D-03), drag (D-01), motion-allowed advance (2), Analyze reload, Analyze error"
affects: [07-06]

actuals:
  tokens: 5300
  tasks: 2
  commits: 2

plan_head_before: 974c556fc5199ae993502cdce237e88969732ddd
plan_head_after: c01bfa0c1c9301f1106ad2c911bacb2a03d74561

tech-stack:
  added: []
  patterns:
    - "Stack layers and D-02 motion live on a wrapper (.deck-card-wrap.stack), never on the card: a transform or overflow on the card would paint the z-index:-1 layers over its own background or clip them"
    - "Signal grid columns reflow by card width via a container query (2 / 3 / 4)"
    - "Phone action row: position sticky, bottom calc(64px + 24px + env(safe-area-inset-bottom)), green fill; .deck uses overflow-x: clip so no ancestor is a scroll container"

key-files:
  created:
    - frontend/src/app/shared/signal-deck/signal-deck.component.scss
  modified:
    - frontend/src/app/shared/signal-deck/signal-deck.component.ts
    - frontend/src/app/shared/signal-deck/signal-deck.component.html
    - frontend/src/app/pages/approvals/approvals.component.html
    - frontend/src/app/pages/approvals/approvals.component.scss
    - tests/signal-deck.spec.ts

key-decisions:
  - "Stack layers moved off the article onto a wrapper div, and the settle/leave animation runs on that wrapper; the article keeps deck-card--leaving as a marker (pointer-events none) so tests and the plan key link still see it on the card"
  - "Approve/confirm logic in signal-deck.component.ts untouched: the only .ts change is the styleUrls line"
  - "Card min-height stays 440: the sticky-row bounding-box test passes at 360x640 without the 400 fallback"

patterns-established:
  - "Run named -g patterns that start with a slash as MSYS_NO_PATHCONV=1 PW_PORT=4205 npx playwright test ... -g \"/approvals @\" in Git Bash (otherwise the slash pattern is path-converted and 'No tests found')"
  - "Angular scopes keyframe names, so assert animationName with /deckLeave$/"

requirements-completed: [UI-A, UI-B, UI-D]

coverage:
  - id: D1
    description: "Approvals at 1440 is the K deck: 520px deck column beside a 300px tally, stacked cream card, Hero ticker, round buttons; no horizontal overflow at 360, 768, 1024 (the 3px overflow at 768 from 07-04 is fixed)"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/screens.spec.ts#screens /approvals @390, @1440 and overflow /approvals @360, @768, @1024 (5 passed)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Approvals and deck states have no serious or critical axe violation at 390 and 1440, including the expanded, confirming and done overlays"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/a11y.spec.ts#a11y /approvals @390, @1440, a11y overlay deck-expanded, deck-confirming, deck-done (5 passed)"
        status: pass
    human_judgment: false
  - id: D3
    description: "The sticky phone action row clears the raised Approvals tab at 360x640 and 390x844, both round buttons sit inside the viewport, the header is clipped to 1px with the h1 still in the DOM, and Approve only opens the confirmation"
    requirement: UI-B
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck sticky action row clears the raised tab @360x640 and @390x844"
        status: pass
    human_judgment: false
  - id: D4
    description: "Arrow, Enter, Space and letter keys with nothing focused, and mouse drags across the card on a touch viewport, change nothing and send nothing (D-03, D-01)"
    requirement: UI-B
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck keyboard shortcuts do nothing (D-03)"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck drag across the card does nothing (D-01)"
        status: pass
    human_judgment: false
  - id: D5
    description: "The 250ms leave path (reduced motion NOT emulated): deck-card--leaving appears, the wrapper runs the deckLeave animation, the advance lands on the next card, and the animation itself sends no request (a confirmed reject stays at exactly one; an expired-card advance records zero requests)"
    requirement: UI-B
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck advance animates when motion is allowed (D-02)"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck leave animation on an expired card sends no request at all (D-02)"
        status: pass
    human_judgment: false
  - id: D6
    description: "Analyze Now reloads the deck and resets the eyebrow to Signal 1 of M; an analyze failure shows 'Analysis failed. Please try again.' and 'Tap Analyze Now to try again.' in a role=alert"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck Analyze Now reloads and resets to Signal 1"
        status: pass
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck analyze error shows the recovery line"
        status: pass
    human_judgment: false
  - id: D7
    description: "Visual fidelity to Deck.dc.html and PhoneDeck.dc.html (stack layers behind the card, spacing, long-ticker wrap) and the on-device feel of the 250ms motion"
    verification: []
    human_judgment: true
    rationale: "Screenshots at 360, 390, 768 and 1440 (collapsed and expanded) were read during execution and looked right, but there is no pixel-diff test; the motion itself is asserted only by class and animation name, not by frame content"

duration: 25min
completed: 2026-12-03
status: complete
---

# Phase 7 Plan 05: Deck Styling and Phone Layout Summary

**The Signal Deck and Approvals page now carry the full K look: a 520px stacked cream card beside a 300px tally at 1440, a D-02 250ms leave/settle animation, and a phone layout whose sticky action row provably clears the raised Approvals tab, backed by 8 new tests (23 deck tests, all passing).**

## Performance

- **Duration:** ~25 min
- **Tasks:** 2 (1 tracer, 1 auto)
- **Files:** 6 (1 created, 5 modified)

## Accomplishments

- **Task 1 (tracer):** `signal-deck.component.scss` created (band, eyebrow row, card anatomy, Hero ticker 112/88/72, strength dots, pitch clamp 3, indicator chips, expanded block, action row and panels, empty, done, tally with 360px scroll region, `@keyframes deckSettle`/`deckLeave`, reduced-motion `animation: none`). Approvals html gets the header (`approvals-header`), a compact Analyze bar, and the analyze error as `alert alert--error` with the `Tap Analyze Now to try again.` line. Approvals scss shrank from ~490 lines to layout only (dead card rules and the per-page `.spinner` copy removed, handoff item 3). Tracer verified end to end (screens/overflow/axe approvals, 15 deck tests, audit, production build) before expanding.
- **Task 2:** phone rules (radius 28, padding 24, min-height 440, ticker 88/72, Done 64, sticky action row with `space-between`), Approvals header visually hidden under 768 with the h1 in the DOM, and the 8 new tests.
- **Handoff from 07-04:** (1) `overflow /approvals @768` now passes (deck layout removed the 3px overflow); (2) the 250ms leave path is covered by two tests that run without reduced motion; (3) dead card rules and duplicate spinner removed.

## Task Commits

1. **Task 1 (tracer): deck band, stacked card, D-02 motion, tally, Approvals chrome** - `1c0594cf` (feat)
2. **Task 2: phone deck, sticky action row, D-01/D-02/D-03 safety tests** - `c01bfa0c` (feat)

## Verification

- `tests/signal-deck.spec.ts`: 23 passed.
- `tests/screens.spec.ts` + `tests/a11y.spec.ts` with `-g "/approvals @|overlay deck"`: 10 passed.
- `bash tests/tools/audit-k-deck.sh frontend/src/app/shared/signal-deck frontend/src/app/pages/approvals`: `audit: clean`.
- Production build exits 0 (only the expected 500 kB budget `Warning:`).
- Full `shell`, `primitives`, `screens`, `a11y` sweep: 103 passed, 6 failed (`a11y /register @390/@1440`, `a11y /home @390/@1440`, `a11y overlay account-menu`, `a11y overlay watchlist-modal`). None involve Approvals or the deck; they are pages restyled by later plans (Home is 07-06) and are unchanged by this plan.

## Deviations from Plan

**1. [Rule 1 - Bug avoided] Stack layers and motion moved to a wrapper**
- **Found during:** Task 1 design
- **Issue:** the global `.stack` layers are `z-index:-1` pseudo-elements of the card. Putting `deckSettle`/`deckLeave` (transform/opacity) on the card makes the card its own stacking context, painting the layers over the cream background (the comment in `styles.scss` warns of this). The planned expanded state (`overflow-y:auto` on the card) would also clip the layers and add a horizontal scrollbar.
- **Fix:** `<div class="deck-card-wrap stack">` around the article; `stack` removed from the article; the animation runs on the wrapper (`.deck-card-wrap--leaving`); the article keeps `deck-card--leaving` as a pointer-events-none marker, plus a new `deck-card--expanded` class for the `min(70dvh, 640px)` scroll. `.deck` carries `isolation: isolate` so the empty-state `.card.stack` layers also stay behind their card.
- **Files modified:** signal-deck.component.html, signal-deck.component.scss
- **Commit:** 1c0594cf

**2. [Rule 3 - Wrong layout would result] Approvals header keeps an inner `<div>`**
- **Issue:** the global `.page-header` is a flex row (`space-between`); `h1` and `p` as direct children would sit at opposite ends.
- **Fix:** `<header class="page-header approvals-header"><div><h1>…</h1><p class="page-header__sub">…</p></div></header>`. Text unchanged.
- **Commit:** 1c0594cf

**3. [Rule 3 - Layout fit] Smaller scope calls inside the plan's discretion**
- The Analyze button is `btn-primary btn-primary--sm` (44px) so the phone Analyze bar is one compact row.
- Signal grid columns (2/3/4) reflow by card width with container queries rather than viewport media queries, because the card is never wider than 520px.
- The phone action row has a `--bg-app` fill so card text does not show between the buttons when it floats over the card, and `Tell me more` is `nowrap` with 8px padding so it stays on one line at 360 wide.
- **Commit:** 1c0594cf, c01bfa0c

**4. [Tooling] `-g` patterns starting with `/` fail in Git Bash**
- `-g "/approvals @1440|overlay deck"` returned "No tests found" because MSYS converts a leading-slash argument to a Windows path. Ran with `MSYS_NO_PATHCONV=1`; test names themselves were not changed.

**Total deviations:** 4 (1 Rule 1, 2 Rule 3, 1 tooling). **Impact:** none on order logic; `signal-deck.component.ts` changed by one `styleUrls` line only.

## Issues Encountered

- First draft of the motion test compared the animation name to `deckLeave`; Angular scopes keyframes (`_ngcontent-…_deckLeave`). Test now matches `/deckLeave$/`.
- On very short phones (360x640) the pinned action row, by design, covers the lower part of the 440px card until the page is scrolled; the plan's bounding-box requirement (row clears the raised tab) holds, and the card still scrolls above it. The 400px fallback was not needed to pass but would not remove this overlap.
- `tests/screenshots/` is gitignored; screenshots written by `screens.spec.ts` are not committed.

## Known Stubs

None.

## Threat Flags

None. T-07-12 mitigated by the two sticky-row bounding-box tests (row bottom is at or above the raised tab top at 360x640 and 390x844, Approve only opens the confirmation). T-07-13 mitigated by the keyboard, drag and motion tests (no request recorded in any of them beyond the one explicit confirmed reject). T-07-SC: no package added.

## User Setup Required

None.

## Next Phase Readiness

Ready for 07-06 (Home embeds `<app-signal-deck [showApprovalsLink]="true">`; the eyebrow row already right-aligns the "Go to Approvals" link). Note for 07-06: the deck's `.deck` band applies a negative inline margin with matching padding under 1024 to give the stack layers room inside its `overflow-x: clip` box, so the host page should not add its own horizontal clip around it.

## Self-Check: PASSED

Created and modified files exist (deck scss, deck html/ts, approvals html/scss, spec, this summary); commits `1c0594cf` and `c01bfa0c` found on `phase-07-ui-rebuild`; plan commit count measured at 2 from the ledger (`974c556f..c01bfa0c`); 23/23 deck tests, 10/10 approvals screens/overflow/a11y/overlay tests, audit clean, production build exit 0.
