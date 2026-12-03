---
phase: 07-ui-rebuild
plan: 07
subsystem: ui
tags: [angular, scss, login, register, landing, playwright, a11y]

requires:
  - phase: 07-ui-rebuild
    provides: "K primitives (07-01), axe harness (07-03), app shell that hides itself on / (07-02)"
provides:
  - "Login and Register as one stacked cream card each, with role=alert errors followed by recovery lines"
  - "Landing rebuilt to LandDeck: hero, labelled sample signal card, features, showcase, metrics, CTA band, slim footer"
  - "Landing menu toggle with aria-expanded opening a cream popover"
  - "tests/auth-pages.spec.ts (9 tests)"
affects: [07-11, 07-12]

actuals:
  tokens: 21000
  tasks: 3
  commits: 3

plan_head_before: 1c88e10dd77ef86efc7c2018a9b76add1476dc43
plan_head_after: 840af98a3906fc634cfc980e2822b82c454f9bc6

tech-stack:
  added: []
  patterns:
    - "Auth card = .stack-wrap (max 480, so the card is 448) > .card.card--xl.stack.auth-card; page padding 48/24, no min-height because the shell already supplies header and footer"
    - "Sample sparkline colour comes from a class: .sample-spark { stroke: var(--gain) } and the polyline inherits it"
    - "Decorative round buttons reuse .btn-round--reject/--approve on aria-hidden spans, with the size overridden to 68/84"

key-files:
  created:
    - tests/auth-pages.spec.ts
  modified:
    - frontend/src/app/pages/login/login.component.html
    - frontend/src/app/pages/login/login.component.scss
    - frontend/src/app/pages/register/register.component.html
    - frontend/src/app/pages/register/register.component.scss
    - frontend/src/app/pages/landing/landing.component.html
    - frontend/src/app/pages/landing/landing.component.scss

key-decisions:
  - "Popover keeps the class lp-mobile-menu (plus .card), so the 07-03 overlay test selector still reaches its scan with no test change"
  - "Login submit label stays 'Enter Dashboard'; button[type=submit] satisfies the D-11 selector"
  - "No min-height on the auth pages: the shell header and footer already render around them, 100vh made the page taller than the viewport"

patterns-established:
  - "Recovery line sits inside the role=alert element after the existing message, so a substring match on either text holds"

requirements-completed: [UI-A, UI-C, UI-D]

coverage:
  - id: D1
    description: "Login renders as one stacked card with the existing fields and submit, and a failed login shows the message plus the recovery line"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/auth-pages.spec.ts#auth login card renders @390 / @1440"
        status: pass
      - kind: e2e
        ref: "tests/auth-pages.spec.ts#auth login error shows the recovery line"
        status: pass
    human_judgment: false
  - id: D2
    description: "Register uses the same card and shows its recovery line after a failed registration"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/auth-pages.spec.ts#auth register card renders @390 / @1440, auth register error shows the recovery line"
        status: pass
    human_judgment: false
  - id: D3
    description: "Landing follows LandDeck, keeps #features/#showcase/#metrics, routes every CTA to /login, title matches /stockr/i, sample card is labelled"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/auth-pages.spec.ts#auth landing anchors and CTAs"
        status: pass
    human_judgment: false
  - id: D4
    description: "Toggle menu button exposes aria-expanded and opens the popover under 768"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/auth-pages.spec.ts#auth landing menu @390"
        status: pass
    human_judgment: false
  - id: D5
    description: "/, /login, /register pass axe at 390 and 1440, the landing menu overlay passes, no horizontal overflow at 360/768/1024"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/a11y.spec.ts#a11y / /login /register @390 @1440, a11y overlay landing-menu"
        status: pass
      - kind: e2e
        ref: "tests/screens.spec.ts#screens and overflow for /, /login, /register"
        status: pass
    human_judgment: false
  - id: D6
    description: "No raw colour literals, gradients or gradient text in the three pages; component TypeScript untouched; build exits 0"
    verification:
      - kind: other
        ref: "bash tests/tools/audit-k-deck.sh landing login register -> audit: clean; git diff main --stat on the three .ts files empty; production build exit 0 (735.62 kB)"
        status: pass
    human_judgment: false
  - id: D7
    description: "Visual fidelity of the landing and the stacked auth card to the K mockups"
    verification: []
    human_judgment: true
    rationale: "Checked by eye on 390 and 1440 screenshots (layout, tilt, spacing look right); final taste review belongs to the phase UI checkpoint on the Netlify preview (D-15)"

duration: 25min
completed: 2026-12-03
status: complete
---

# Phase 7 Plan 07: Logged-out Pages Summary

**Login and Register are stacked cream K cards with recovery lines on error, and Landing is rebuilt to the LandDeck structure with a labelled sample signal card and an aria-expanded menu popover, all axe-clean at 390 and 1440**

## Accomplishments

- Login: split-screen photo and the gradient brand mark are gone; one 448px card on the stack, single-colour icon, `error-banner alert alert--error` with `role="alert"` plus "Check your username and password, then try again.", full-width 56px submit, `.auth-alt` sign-up line.
- Register: same card; `.field` wrappers keep the existing labels and bindings; error alert plus "Fix the highlighted fields, then tap Create account again."; `.login-link.auth-alt` keeps its class.
- Landing: all of the old 767 SCSS lines and the gradient text, card icons and images, hero and CTA Unsplash backgrounds, 4-column footer and hidden gradient SVG are removed. The showcase image is kept. Sample card, figcaption and decorative round buttons are as specified.
- `/register` a11y failures noted in the dispatch are fixed by the restyle (both widths pass).
- Tracer gate (end-of-phase, automated-only verify): login tests, scans and build re-run green, "Tracer verified end-to-end, expanding".

## Task Commits

1. **Task 1 (tracer): Login card, recovery line, tests** - `d4373683`
2. **Task 2: Register card, recovery line, tests** - `24c79a7c`
3. **Task 3: Landing rebuild, tests** - `840af98a`

## Verification Results

| Check | Result |
|---|---|
| `PW_PORT=4207 npx playwright test tests/auth-pages.spec.ts tests/screens.spec.ts tests/a11y.spec.ts -g "auth\|screens / @\|overflow / @\|a11y / @\|/login @\|/register @\|overlay landing-menu"` | 30 passed |
| `bash tests/tools/audit-k-deck.sh` landing, login, register | `audit: clean` |
| `npm --prefix frontend run build -- --configuration production` | exit 0, Initial total 735.62 kB (budget Warning pre-existing) |
| `git diff main --stat` on the three component `.ts` files | empty |
| `grep -c linearGradient` landing and login html | 0 |

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Auth pages had `min-height: 100vh`, making the page taller than the viewport**
- **Found during:** Task 1 (screenshot review)
- **Issue:** the shell already renders a header and footer around /login and /register, so a full-viewport wrapper forced a scroll.
- **Fix:** no min-height; 48/24 padding (32/8 under 768).
- **Files modified:** login.component.scss, register.component.scss
- **Commit:** d4373683, 24c79a7c

**2. [Rule 3 - Blocking] `.stack-wrap` carries 16px side padding, so max-width 448 would have produced a 416 card**
- **Fix:** wrapper max-width 480 so the card is 448.
- **Commit:** d4373683, 24c79a7c

Test names carry an `@390` / `@1440` suffix for the render tests; the plan's `-g "auth login"` filters still match.

**Total deviations:** 2 auto-fixed. No scope change.

## Known Stubs

None. The sample card figures are static by design and labelled "Sample card for illustration. Not a recommendation." (T-07-18).

## Threat Flags

None. T-07-17 mitigated (component TS unchanged, same bindings, fake credentials, mocked auth endpoints); T-07-18 mitigated (figcaption, aria-hidden spans not controls); T-07-SC no package added.

## Issues Encountered

- The landing legal links (`href="#"`) and the Unsplash showcase image remain external or placeholder, as the plan specifies.
- Git prints LF to CRLF warnings on commit; harmless.

## Self-Check: PASSED

Files exist (the six page files, tests/auth-pages.spec.ts); commits `d4373683`, `24c79a7c`, `840af98a` found on `phase-07-ui-rebuild`; commit count measured at 3 from the ledger.
