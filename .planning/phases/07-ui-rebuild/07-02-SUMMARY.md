---
phase: 07-ui-rebuild
plan: 02
subsystem: ui
tags: [angular, scss, app-shell, tab-bar, account-menu, a11y, playwright]

requires:
  - phase: 07-ui-rebuild
    provides: "K tokens and primitives (styles.scss), mocked Playwright harness (seedAuth, mockApi), audit-k-deck.sh"
provides:
  - "K application shell: sticky glass header, desktop text nav, phone/tablet bottom tab bar with raised Approvals tab"
  - "Account menu popover (replaces hamburger and slide-in overlay) with Escape, outside-click and navigation close"
  - "Header search with a no-match status row, slim one-row footer"
  - "tests/shell.spec.ts (8 shell tests at 390, 1024, 1440)"
affects: [07-03, 07-04, 07-05, 07-06, 07-07, 07-08, 07-09, 07-10, 07-11, 07-12]

actuals:
  tokens: 6900
  tasks: 2
  commits: 2

plan_head_before: 09979a1cbb654c2d60ff6a492249154c9e954102
plan_head_after: 68a9889ac978697f267c5c34b2fea7ac62cd769a

tech-stack:
  added: []
  patterns:
    - "Exactly one Main nav is in the DOM at a time: isDesktop (matchMedia >= 1024px) switches desktop nav vs tab bar, so nav >> text=Approvals resolves to a single visible link at every width"
    - "Popover search and header search are two inputs over shared signals; CSS shows one per breakpoint (>= 1280 header, below in the menu)"
    - "Tab-bar label 12px declared on one line ending with /* tab-label-exception */ so audit A5 allows it"

key-files:
  created:
    - tests/shell.spec.ts
  modified:
    - frontend/src/app/app.component.ts
    - frontend/src/app/app.component.html
    - frontend/src/app/app.component.scss

key-decisions:
  - "isDesktop signal (matchMedia) decides which Main nav renders instead of CSS-only hiding, because Playwright's nav >> text=Approvals .first() otherwise lands on the display:none nav at phone widths"
  - "Footer gets app-footer--tabbed (bottom clearance 80px + safe-area) under 1024px so the fixed tab bar never covers the legal row"
  - "Guest Login link stays visible at every width (nav-links--guest) because the desktop nav is otherwise hidden under 1024px and a logged-out phone user would have no way to log in"
  - "Header search input got aria-label 'Search stocks' (placeholder-only fields have no accessible name); placeholder and bindings unchanged"

patterns-established:
  - "Shell specs scope the search to .header-search and the menu to [role=menu]; the popover only exists in the DOM while open"
  - "Task 1 left the old hamburger markup in place per plan; Task 2 removed it, so a Task 1 commit alone is shippable but not final"

requirements-completed: [UI-A, UI-C, UI-D]

coverage:
  - id: D1
    description: "Signed-in phone users see the bottom tab bar Home, Trading, Approvals (raised center), Portfolio, News; tabs are 48px tall; Approvals is one tap and gets aria-current"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/shell.spec.ts#shell tab bar @390"
        status: pass
    human_judgment: false
  - id: D2
    description: "Desktop (>= 1024) text nav in order Home, Approvals, Portfolio, Trading, News, Analytics, Learn with aria-current on the active link; tab bar absent"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/shell.spec.ts#shell desktop nav @1440"
        status: pass
    human_judgment: false
  - id: D3
    description: "Header fits at 1024 with all 7 links inside the viewport and no horizontal overflow"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/shell.spec.ts#shell header fits @1024"
        status: pass
    human_judgment: false
  - id: D4
    description: "Logged-out pages render the shell with a Login link and no tab bar"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/shell.spec.ts#shell logged out @390 and @1440"
        status: pass
    human_judgment: false
  - id: D5
    description: "Account menu: 44px trigger with aria-label/haspopup/expanded; closes on Escape (focus returns), outside click and navigation; Logout lands on /login"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/shell.spec.ts#shell account menu @390"
        status: pass
      - kind: e2e
        ref: "tests/shell.spec.ts#shell account menu @1440"
        status: pass
    human_judgment: false
  - id: D6
    description: "Search no-match row (role=status, interpolated query) and unchanged result list"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/shell.spec.ts#shell search no-match @1440"
        status: pass
    human_judgment: false
  - id: D7
    description: "Slim footer keeps the GalaxyLabs credit with target=_blank and rel=noopener, plus Privacy Policy, Terms of Service, Disclaimer"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/shell.spec.ts#shell footer"
        status: pass
    human_judgment: false
  - id: D8
    description: "app.component.* is token-only (no raw color, utility bar, hamburger overlay or theme switcher CSS)"
    requirement: UI-A
    verification:
      - kind: other
        ref: "bash tests/tools/audit-k-deck.sh frontend/src/app/app.component.ts frontend/src/app/app.component.html frontend/src/app/app.component.scss -> audit: clean"
        status: pass
    human_judgment: false
  - id: D9
    description: "Production build exits 0 under the Netlify command"
    requirement: UI-A
    verification:
      - kind: other
        ref: "npm --prefix frontend run build -- --configuration production (exit 0, Initial total 731.35 kB; baseline 714.10 kB, 500 kB budget Warning pre-existing)"
        status: pass
    human_judgment: false
  - id: D10
    description: "Header glass uses backdrop-filter blur(4px) over an opaque --bg-app fallback declared on the previous line"
    verification: []
    human_judgment: true
    rationale: "Backstop item: declared in CSS (verified by reading the file) but fallback rendering needs a browser without backdrop-filter support to observe"
  - id: D11
    description: "Raised Approvals circle, 12px tab labels and popover read correctly (lift, ring, spacing)"
    verification: []
    human_judgment: true
    rationale: "Checked once by eye on a 390px screenshot (circle lifted above the bar, labels aligned on one baseline); final visual review belongs to the phase UI checkpoint"

duration: 25min
completed: 2026-12-03
status: complete
---

# Phase 7 Plan 02: Application Shell Summary

**K application shell: sticky glass header with lowercase wordmark, desktop text nav with underlined active link, phone/tablet bottom tab bar with a raised yellow Approvals circle, and an account-menu popover that replaces the hamburger overlay, with a no-match search row and a one-row footer**

## Performance

- **Duration:** ~25 min
- **Tasks:** 2 (1 tracer, 1 auto)
- **Files modified:** 4 (3 modified, 1 created)

## Accomplishments

- `links()` reordered to Home, Approvals, Portfolio, Trading, News, Analytics, Learn; Settings moved to the account menu (route untouched). New `tabs` list (Home, Trading, Approvals center, Portfolio, News) with inline SVG icons.
- Header: sticky, `--bg-app` fallback then `--bg-app-glass` + `blur(4px)`, 24/800 lowercase wordmark, 44px controls, 3px accent underline plus `aria-current="page"` for the active link (not color-only).
- Tab bar (< 1024): fixed, 5-column grid, 48px items, 56px accent center circle lifted 16px above the bar with a 3px ring when active; labels 12/600 (the one documented exception).
- Account menu: 44px trigger (hamburger glyph under 1024, user glyph above), `aria-expanded` bound to the existing `mobileMenuOpen` signal, popover with Analytics and Learn (under 1024 only), Settings, divider, Logout. Closes on Escape (focus returns to the trigger), outside click and every `NavigationEnd`.
- Search: header field from 1280px, same field inside the menu below; non-interactive `role="status"` row `No stocks match “{query}”.`. Search calls, results, `selectStock` and the 200ms blur delay unchanged (only `searchFocused` reset added inside the timeout).
- Footer reduced to one row; GalaxyLabs href, `target="_blank"` and `rel="noopener"` kept.
- Deleted utility bar, hamburger, overlay, mobile menu, mobile search, theme-toggle CSS and the 4-column footer. Audit clean.

## Task Commits

1. **Task 1 (tracer): header, desktop nav, phone tab bar** - `72c31649` (feat)
2. **Task 2: account menu, search no-match, slim footer, cleanup** - `68a9889a` (feat)

Tracer gate (`HUMAN_VERIFY_MODE` end-of-phase, automated-only verify): shell tests and the production build re-run green, "Tracer verified end-to-end, expanding".

## Files Created/Modified

- `frontend/src/app/app.component.ts` - tabs, reordered links, isDesktop, searchFocused/searchNoMatch/onSearchFocus, Escape and document-click HostListeners, NavigationEnd close
- `frontend/src/app/app.component.html` - header, desktop nav, tab bar, account menu, search, footer
- `frontend/src/app/app.component.scss` - token-only styles for all of the above
- `tests/shell.spec.ts` - 8 tests

## Decisions Made

See `key-decisions` in the frontmatter. The main one: which Main nav exists is driven by a `matchMedia` signal, not CSS alone.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] `nav >> text=Approvals` resolved to a hidden nav at phone widths**
- **Found during:** Task 1 (first test run)
- **Issue:** with the desktop nav and the tab bar both in the DOM and one hidden by CSS, `page.locator('nav >> text=Approvals').first()` picks the DOM-first nav, which is `display:none` at 390. The plan requires the selector to keep matching a visible link at every width (D-11).
- **Fix:** added an `isDesktop` signal from `matchMedia('(min-width: 1024px)')` (listener removed on destroy); the desktop nav renders only when `isDesktop()` (or for guests) and the tab bar only when `!isDesktop()`. The CSS hiding rules stay as a fallback.
- **Files modified:** app.component.ts, app.component.html
- **Verification:** `shell tab bar @390` and `shell desktop nav @1440` pass
- **Commit:** 72c31649

**2. [Rule 1 - Bug] Header overflowed at 1024 in Task 1**
- **Found during:** Task 1 (`shell header fits @1024`)
- **Issue:** Task 1 intentionally kept the old 220px search and Logout button in the header, which overflowed 1024px.
- **Fix:** header search shows only from 1280px (as the spec requires anyway); Task 2 then replaced Logout with the account menu.
- **Commit:** 72c31649, 68a9889a

**3. [Rule 2 - Missing critical] Logged-out phone users had no Login link**
- **Found during:** Task 1 (planning the guest case)
- **Issue:** the desktop nav is hidden under 1024px, which would leave `/login` and `/register` on a phone with no header Login link.
- **Fix:** `.nav-links--guest` keeps the single Login link visible at every width.
- **Commit:** 72c31649

**4. [Rule 2 - Missing critical] Footer hidden behind the fixed tab bar**
- **Found during:** Task 2
- **Issue:** the page's 128px bottom padding sits inside `main`, so the footer (after `main`) would be covered by the tab bar.
- **Fix:** `.app-footer--tabbed` adds bottom clearance (80px + safe-area inset) under 1024px for signed-in users.
- **Commit:** 68a9889a

**5. [Rule 2 - Missing critical] Search inputs had no accessible name**
- **Issue:** placeholder-only inputs.
- **Fix:** `aria-label="Search stocks"` on both search inputs (placeholder and bindings unchanged).
- **Commit:** 68a9889a

**Total deviations:** 5 auto-fixed (2 bugs, 3 missing critical). **Impact:** all needed for correctness or accessibility; no scope creep and no architectural change.

## Issues Encountered

- Python is not installed in this environment, so edits used the Edit tool instead of scripted rewrites.
- The production build keeps the pre-existing 500 kB budget `Warning:`; no `Error:` lines. Initial total grew from 725.68 kB (after 07-01) to 731.35 kB (+5.67 kB, shell markup/styles); later plans delete per-page primitive copies.

## Verification Results

| Check | Result |
|---|---|
| `PW_PORT=4202 npx playwright test tests/shell.spec.ts` | 8 passed |
| `bash tests/tools/audit-k-deck.sh` on the three shell files | `audit: clean` |
| `npm --prefix frontend run build -- --configuration production` | exit 0, Initial total 731.35 kB |
| `git diff main --stat -- frontend/src/app/app.routes.ts frontend/src/app/core` | empty (Behavior Rule 1) |
| `grep -c tab-label-exception app.component.scss` | 1 |
| `grep -cE 'class="(hamburger\|mobile-menu-overlay)' app.component.html` | 0 |
| `innerHTML` / `bypassSecurityTrust` in app.component.* | none (T-07-04) |
| Edits inside `selectStock`, `onSearchInput`, `toggleMobileMenu`, `closeMobileMenu`, `logout` | none; `onSearchBlur` still 200ms |

## Known Stubs

None.

## Threat Flags

None. T-07-04 (query rendered only via `{{ }}`), T-07-05 (footer link keeps `target="_blank"` and `rel="noopener"`, asserted by `shell footer`) mitigated; T-07-06 accepted; T-07-SC no package added.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Every signed-in page now sits inside the K shell; pages still on legacy tokens render unstyled until their plan restyles them. The 128px bottom page padding (`.page-wrap`) is already global from 07-01, so later plans adopt it for tab-bar clearance.
- Later specs should select the menu with `[role="menu"]`, the header search with `.header-search input`, and the tab bar with `nav.tab-bar`.

---
*Phase: 07-ui-rebuild*
*Completed: 2026-12-03*

## Self-Check: PASSED

Files exist (app.component.ts, .html, .scss, tests/shell.spec.ts); commits `72c31649` and `68a9889a` found on `phase-07-ui-rebuild`; plan commit count measured at 2 from the ledger.
