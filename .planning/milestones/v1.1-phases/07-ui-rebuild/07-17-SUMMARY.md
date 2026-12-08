---
phase: 07-ui-rebuild
plan: 17
subsystem: ui
tags: [angular, scss, playwright, signal-deck, tab-bar, mobile, gap-closure]

requires:
  - phase: 07-ui-rebuild
    provides: "07-14 raised Approvals tab geometry and sticky action row hit tests; 07-UI-REVIEW.md gaps G-07-UI-1 and G-07-UI-2"
provides:
  - "Approvals idle card fully above the sticky action row at 390x844 (12px clearance)"
  - "Home-embedded deck keeps its action row in normal flow on phone (card never covered)"
  - "Card-stack glyph on the raised Approvals tab, so the in-deck Approve holds the only check on screen"
  - "UI-SPEC deviation rows D14 and D15"
affects: [07-18, phase-07-verification, ui-review]

actuals:
  tokens: 3450
  tasks: 3
  commits: 7

plan_head_before: f4a2570fefb27701444c62671f8bd487ee9e7a20
plan_head_after: e0e7138eeb5d9c24c78f64cbe288169d8cdb5269

tech-stack:
  added: []
  patterns:
    - "A bottom-sticky row only clears the card when the card fits above its stuck position; otherwise the row stays in flow (Home) or the spacing shrinks (Approvals)"
    - "[class.deck--embedded] on the deck root marks the Home embed (the only host that passes showApprovalsLink)"

key-files:
  created: []
  modified:
    - frontend/src/app/shared/signal-deck/signal-deck.component.scss
    - frontend/src/app/shared/signal-deck/signal-deck.component.html
    - frontend/src/app/pages/approvals/approvals.component.scss
    - frontend/src/app/app.component.html
    - tests/signal-deck.spec.ts
    - tests/shell.spec.ts
    - .planning/phases/07-ui-rebuild/07-UI-SPEC.md

key-decisions:
  - "G-07-UI-2 uses the orchestrator default: in-deck Approve keeps the check, the raised tab gets a card-stack glyph (reversible, one SVG)"
  - "Approvals keeps its sticky row and gains clearance from three 24px-total phone spacing cuts; Home moves the row into flow instead, because spacing cannot recover 122px"
  - "Expanded card and order-error alert keep today's sticky behavior (out of scope), geometry recorded below for the next UI review"

patterns-established:
  - "Phone deck spacing on the 4/8/16 scale: deck-column gap 16, Approvals page gap 16, page top padding 8"

requirements-completed: [UI-A, UI-C, UI-D]

coverage:
  - id: D1
    description: "On /approvals at 390x844 the idle deck card ends at least 8px above the sticky action row on first paint, and the bottom-edge point and third chip hit the card"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck card sits fully above the sticky row on /approvals @390x844 (G-07-UI-1)"
        status: pass
    human_judgment: false
  - id: D2
    description: "At 360x640 and 390x844 the full card sits above the sticky row once the deck column is scrolled into place, and the row clears the raised tab"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck card clears the row once the deck column is scrolled into place @360x640 / @390x844 (G-07-UI-1)"
        status: pass
    human_judgment: false
  - id: D3
    description: "On /home at both phone sizes the action row is static and under the card; a tap where it scrolls under the tab bar lands on the bar; Approve only opens the confirmation (D-01)"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/signal-deck.spec.ts#deck on /home keeps its action row in flow under the card @360x640 / @390x844 (G-07-UI-1)"
        status: pass
    human_judgment: false
  - id: D4
    description: "Raised Approvals tab shows a card-stack glyph; exactly one check glyph is on screen on /approvals, inside button.btn-approve; circle stays 56x56"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/shell.spec.ts#shell center tab shows a deck glyph, not the Approve check @360x640 / @390x844 (G-07-UI-2)"
        status: pass
    human_judgment: false
  - id: D5
    description: "Whether the new card-stack glyph reads clearly as Approvals navigation on a real phone, and whether the Home row needing a short scroll is acceptable"
    verification: []
    human_judgment: true
    rationale: "Glyph legibility at 28px and the Home row scroll trade-off are visual and UX judgments no assertion makes"

duration: 6min
completed: 2026-12-08
status: complete
---

# Phase 07 Plan 17: Phone deck card clearance and single-check tab Summary

**Phone Signal Deck card now fully clears the sticky action row on Approvals at 390x844 (16px column and page gaps, 8px top padding), the Home embed keeps its row in flow under the card, and the raised Approvals tab shows a card-stack glyph so the in-deck Approve holds the only check.**

## Performance

- **Duration:** 6 min
- **Started:** 2026-12-08T00:35:28Z
- **Completed:** 2026-12-08T00:41:00Z
- **Tasks:** 3
- **Files modified:** 7 (4 source, 2 specs, 1 contract)

## Accomplishments

- G-07-UI-1 on /approvals: card moved up 24px so it ends 12px above the stuck row at 390x844; the 07-14 sticky offset, row padding and hit tests are untouched.
- G-07-UI-1 on /home: `.deck--embedded .action-row { position: static }` on phone puts the row under the card. At 390x844 the whole card is on screen above the tab bar on first paint.
- Mis-tap guard (T-07-40): where the in-flow Home row scrolls under the fixed tab bar (z-index 20), the bar receives the tap, not Approve. Approve only opens the confirmation (D-01); no order or reject is posted.
- G-07-UI-2: the raised tab icon is now a card-stack glyph (rect plus tilted card edge, stroke 2). Exactly one check glyph is on screen on /approvals, inside `button.btn-approve`. The 56px raised circle, accent fill and 15px lift are unchanged.
- UI-SPEC records D14 and D15 plus the matching shell, Anatomy and Phone sentences.

## Measured geometry (THREE_RECS, reduced motion, Chromium)

Boxes are top-bottom in CSS px. RED is the state before the change that fixed it.

| Route @viewport | RED card | RED row | GREEN card | GREEN row |
|---|---|---|---|---|
| /approvals @390x844 | 205-664 | sticky 652-756 | 181-640 | sticky 652-756 |
| /approvals @360x640 | 205-664 | sticky 448-552 | 181-640 | sticky 448-552 |
| /home @390x844 | 315-774 (307-766 after Task 1 gap cut) | sticky 652-756 | 307-766 | static 782-886 |
| /home @360x640 | 339-798 (331-790 after Task 1 gap cut) | sticky 448-552 | 331-790 | static 806-910 |

Tab bar top is 779 at 390x844 and 575 at 360x640; the raised circle top is 764 and 560. The /approvals RED boxes are the planning measurements (the failing test reports the row only, below). The /home RED boxes at Task 2 time were measured with the Task 1 gap cut already in place.

## RED failure lines

- `deck card sits fully above the sticky row on /approvals @390x844 (G-07-UI-1)`: `expect(row.y).toBeGreaterThanOrEqual(card.y + card.height + 8)` at signal-deck.spec.ts:359, expected >= 671.5, received 652. The two scrolled-into-place loop tests passed at RED, as designed: they are guards, not the bug reproducer.
- `deck on /home keeps its action row in flow under the card @360x640` and `@390x844`: `expect(position).toBe('static')` at signal-deck.spec.ts:417, received `"sticky"`.
- `shell center tab shows a deck glyph, not the Approve check @360x640` and `@390x844`: `expect(await tabSvg.locator('rect').count()).toBeGreaterThanOrEqual(1)` at shell.spec.ts:249, received 0.

## Observations for the next UI review (out of scope, behavior unchanged)

At 390x844 on /approvals, measured after this plan:

- **Expanded ("Tell me more") card:** card 181-772, row sticky 652-756, so the bottom 120px of the card sits under the stuck row until scrolled. Page scroll height 1501.
- **Order-error state (Approve then Confirm, mocked 500 "Insufficient buying power"):** card 177-636, row sticky 652-756, alert 652-784. The alert shares the row's band and runs 28px past the row bottom. Page scroll height 1517.

Both keep today's sticky behavior as the plan scoped.

## User heads-up

Yes, tell the user: on phone the Home deck's Reject / Tell me more / Approve row is no longer pinned. It sits directly under the card and needs a short scroll to reach at 390x844 (row 782-886, viewport 844). At 360x640 the row is 806-910 against a 640 viewport, so it is a longer scroll. This is the cost of keeping the card uncovered on Home. Approvals is unaffected (row still floats).

## Task Commits

1. **Task 1 (tracer): Approvals card above the sticky row at 390x844**
   - RED `fd2fb5a6` (test)
   - GREEN `40f6b912` (fix)
2. **Task 2: Home embed keeps the action row in flow on phone**
   - RED `184fa868` (test)
   - GREEN `92218d4e` (fix)
3. **Task 3: Raised Approvals tab deck glyph, D14 and D15**
   - RED `224b92ca` (test)
   - GREEN `5c8bbaf0` (fix)
   - Contract `e0e7138e` (docs)

**Plan metadata:** the docs commit that adds this SUMMARY and the STATE/ROADMAP updates follows this file.

## Files Created/Modified

- `frontend/src/app/shared/signal-deck/signal-deck.component.scss` - phone `.deck-column { gap: 16px }`; phone `.deck--embedded .action-row { position: static }`
- `frontend/src/app/shared/signal-deck/signal-deck.component.html` - `[class.deck--embedded]="showApprovalsLink"` on the root, with an explanatory comment
- `frontend/src/app/pages/approvals/approvals.component.scss` - phone `.page-wrap { gap: 16px; padding-top: 8px }`
- `frontend/src/app/app.component.html` - card-stack glyph in the `'approvals'` tab icon case
- `tests/signal-deck.spec.ts` - `cardBottomHit` helper plus 5 new test instances (1 first-paint, 2 scrolled-into-place, 2 Home in-flow); 07-14 loop unchanged, diff against 686b061e has zero removed lines
- `tests/shell.spec.ts` - 2 glyph test instances; one comment fix in the 07-14 raised-tab loop, no assertion changed
- `.planning/phases/07-ui-rebuild/07-UI-SPEC.md` - D14, D15 rows and three sentences

## Decisions Made

- Used the orchestrator default for G-07-UI-2 (check stays on the action, glyph on the tab). It is one SVG, so swapping is cheap if the user prefers the other assignment.
- Approvals keeps a sticky row because the deck owns that viewport; at 360x640 the 459px card can never fit above a row stuck at 448, so the row keeps floating there (07-14 guarantee) and the card is reached by scrolling.
- No bottom padding, `position: fixed`, or idle card max-height was added; none of them stops a sticky row from covering the card above its slot.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None. The production build prints the existing initial-bundle budget warning (726 kB against 500 kB), which predates this plan and is out of scope.

## Verification

- `PW_PORT=4217 npx playwright test tests/shell.spec.ts tests/signal-deck.spec.ts tests/home.spec.ts`: 53 passed, including the 7 new instances.
- `MSYS_NO_PATHCONV=1 PW_PORT=4217 npx playwright test tests/screens.spec.ts tests/a11y.spec.ts -g "/approvals @|/home @"`: 14 passed.
- `bash tests/tools/audit-k-deck.sh`: `audit: clean`.
- Production build to `dist/verify-07-17` exited 0 and the output was removed.
- Sticky offset grep (`bottom: calc(64px + 24px + env(safe-area-inset-bottom));` count 1), `padding-top: 8px;` count 1, `L21.5 7.15` count 1, `| D14 |` and `| D15 |` count 1 each.
- Protected-file diff against 686b061e is empty. `git diff --name-only 686b061e HEAD -- frontend tests` lists exactly the six planned files.

## Threat Flags

None. No new network endpoint, auth path or schema change. T-07-39, T-07-40 and T-07-41 mitigations are each pinned by a test.

## Known Stubs

None.

## Nothing pushed

No push was made. `main` is ahead of `origin/main` and stays unpushed, because `main` deploys to production through Netlify.

## Next Phase Readiness

Ready for 07-18 (G-07-UI-3 and G-07-UI-4). The expanded-card and order-error geometry above is recorded for the next UI review.

---
*Phase: 07-ui-rebuild*
*Completed: 2026-12-08*

## Self-Check: PASSED

- Modified files exist on disk (6 planned source, spec and contract files verified by `git diff --name-only 686b061e HEAD`).
- Commits fd2fb5a6, 40f6b912, 184fa868, 92218d4e, 224b92ca, 5c8bbaf0 and e0e7138e all present in `git log 686b061e..HEAD`.
- All task acceptance criteria and plan-level verification commands re-run green.
