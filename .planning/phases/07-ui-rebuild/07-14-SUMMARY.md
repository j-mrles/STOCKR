---
phase: 07-ui-rebuild
plan: 14
subsystem: ui
tags: [angular, scss, flexbox, playwright, gap-closure]
status: complete
gap_closure: true
gap_ids: [G-07-2]

requires:
  - phase: 07-ui-rebuild
    provides: "07-02 bottom tab bar with raised Approvals center tab; 07-05 sticky deck action row"
provides:
  - "Approvals center tab icon stays a 56x56 circle (flex-shrink: 0), overflowing the 48px tab item upward so its top sits 15px above the bar"
  - "Non-vacuous geometry + elementFromPoint hit tests on /approvals (signal-deck.spec.ts) and /home (shell.spec.ts) at 360x640 and 390x844"
affects: []

actuals:
  tokens: 1500
  tasks: 2
  commits: 3

plan_head_before: dec31f4ca61fd21f9e36041c32d2da2f2a07fd3c
plan_head_after: 68e8a53348fe1f3e0144a192e8333296c69e22db

tech-stack:
  added: []
  patterns:
    - "Raised element via flex-end overflow of an unshrunk child instead of negative margin or transform"

key-files:
  created: []
  modified:
    - frontend/src/app/app.component.scss
    - tests/signal-deck.spec.ts
    - tests/shell.spec.ts

key-decisions:
  - "One property (flex-shrink: 0) is the whole fix; no margin, transform, item height, bar padding, label rule or sticky row change"
  - "frontend/src/app/shared untouched; the UI-SPEC 400px card fallback is not needed"

requirements-completed: [UI-A, UI-D]
---

# Phase 7 Plan 14: Raised Approvals Center Tab Summary

**`flex-shrink: 0` on the Approvals center tab icon restores the 56px circle lifted 15px above the tab bar, pinned by geometry and hit tests on both deck routes.**

## Geometry (RED vs GREEN)

| Viewport | State | Icon w x h | Icon top | Bar top | Bar h | Row clearance |
|----------|-------|-----------|----------|---------|-------|---------------|
| 360x640 | RED | 56 x 32 | below bar top (about 9px, per plan) | 575 | 65 | vacuous |
| 390x844 | RED | 56 x 32 | below bar top (about 9px, per plan) | 779 | 65 | vacuous |
| 360x640 | GREEN | 56 x 56 | 560 (15px above bar) | 575 | 65 | 8px (row bottom 552, per debug session) |
| 390x844 | GREEN | 56 x 56 | 764 (15px above bar) | 779 | 65 | 8px (row bottom 756, per debug session) |

RED was observed as `Received: 32` against `toBeCloseTo(56, 0)` at both sizes. GREEN values measured by the new /home test: label tops share 620 at 360x640 (824 at 390x844), bar stays 65px, links stay >= 48px.

## Accomplishments

- Task 1 (tracer): extended the existing sticky-row test with 56x56 size, lift (icon top <= bar top - 14.5), real row-bottom <= icon-top, and elementFromPoint checks (circle 4px below its top resolves to `a[href="/approvals"]`; Reject and Approve resolve to themselves). Failed on the old SCSS, passed after `flex-shrink: 0`.
- Task 2: added `shell raised Approvals tab @360x640` and `@390x844` on /home covering size, lift, hit test, shared label top, 48px links, conditional row clearance and no unexpected requests.

## Verification

- `tests/shell.spec.ts tests/signal-deck.spec.ts tests/home.spec.ts`: 46 passed.
- `tests/screens.spec.ts tests/a11y.spec.ts -g "/approvals @|/home @"`: 14 passed.
- `bash tests/tools/audit-k-deck.sh frontend/src/app/app.component.scss`: audit clean.
- Acceptance: `flex-shrink: 0` count in `.tab-bar__center` rule is 1; `tab-label-exception` count unchanged at 1; no commit touches `frontend/src/app/shared`.

## Commits

- 03bd67e8 test(07-14): add failing raised-tab geometry and hit tests (RED)
- a460eaf9 feat(07-14): keep Approvals center tab a 56px raised circle (GREEN)
- 68e8a533 test(07-14): pin raised Approvals tab geometry on /home

## TDD Gate Compliance

RED `test(07-14)` precedes GREEN `feat(07-14)`. RED failed on the targeted assertion (icon height 32 vs 56), not on a syntax or discovery error. No refactor commit needed.

## Deviations from Plan

None - plan executed exactly as written.

## Threat Flags

None. T-07-32 and T-07-33 mitigated by the row-clearance and elementFromPoint tests.

## Known Stubs

None.

## Next

Ready for 07-15.

## Self-Check: PASSED

Files modified exist; commits 03bd67e8, a460eaf9, 68e8a533 present.
