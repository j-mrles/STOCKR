---
phase: 07-ui-rebuild
plan: 01
subsystem: ui
tags: [angular, scss, design-tokens, playwright, bricolage-grotesque, a11y]

requires:
  - phase: 06-agent-trading
    provides: existing Angular app, routes, services and API shapes the mock mirrors
provides:
  - "Branch phase-07-ui-rebuild (D-08), all Phase 7 code lives here"
  - "Backend-free Playwright harness: seedAuth, mockApi (abort-on-unexpected), fixtures"
  - "K design tokens, Bricolage Grotesque, global primitive layer in styles.scss"
  - "Token audit tool tests/tools/audit-k-deck.sh (A1-A6, A5b)"
affects: [07-02, 07-03, 07-04, 07-05, 07-06, 07-07, 07-08, 07-09, 07-10, 07-11, 07-12]

actuals:
  tokens: 11800
  tasks: 2
  commits: 3

plan_head_before: 6edc6d5336913d280884cc00dc0e7accad457a62
plan_head_after: 1ee3b66b05621ca8c2dc58a6bba331dee5e41de1

tech-stack:
  added: []
  patterns:
    - "Surface-context custom properties (--fg, --fg-2, --focus, --link ...) flip between green (:root, .card--deep) and cream (.card)"
    - "One Playwright route dispatcher on the API host; every unhandled non-GET and the production host are aborted and recorded in state.unexpected"
    - "Stack depth layers via ::before/::after with isolation on .stack-wrap, not on the card"

key-files:
  created:
    - tests/helpers/mock-api.ts
    - tests/screens.spec.ts
    - tests/primitives.spec.ts
    - tests/tools/audit-k-deck.sh
    - .gitattributes
  modified:
    - playwright.config.ts
    - frontend/src/index.html
    - frontend/src/styles.scss
    - frontend/src/assets/favicon.svg
    - .gitignore

key-decisions:
  - "Stacking context for .stack layers is .stack-wrap (isolation: isolate); putting isolation on the card paints the layers over the card background (verified visually)"
  - "Added --wash-on-green token so the green-context hover wash has no raw rgba outside :root"
  - "Audit A2 uses (?![\\w-]) instead of \\b, otherwise --bg-app is flagged as the legacy --bg"
  - "Reduced motion is emulated with page.emulateMedia in each spec because the reducedMotion context option did not reach matchMedia in Playwright 1.62"

patterns-established:
  - "Specs name files explicitly and run with PW_PORT=<unique port>; never a bare playwright test"
  - "Every mocked spec asserts state.unexpected equals []"

requirements-completed: [UI-A, UI-C, UI-D, UI-E]

coverage:
  - id: D1
    description: "Phase 7 work is on branch phase-07-ui-rebuild, created from main, nothing merged to main"
    verification:
      - kind: other
        ref: "git rev-parse --verify --quiet refs/heads/phase-07-ui-rebuild; git branch --contains HEAD lists only phase-07-ui-rebuild"
        status: pass
    human_judgment: false
  - id: D2
    description: "A signed-in route renders in K tokens (green body, cream text, Bricolage) with zero backend and no unexpected requests"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/screens.spec.ts#foundation tokens on a signed-in page"
        status: pass
      - kind: e2e
        ref: "tests/screens.spec.ts#foundation tokens on a public page"
        status: pass
    human_judgment: false
  - id: D3
    description: "Mock can never reach an order endpoint: unhandled non-GETs and the production host are aborted and recorded"
    verification:
      - kind: other
        ref: "throwaway probe spec: approve counted (200), POST/DELETE watchlist aborted, prod GET and POST aborted, unknown GET 404; all recorded in unexpected"
        status: pass
    human_judgment: false
  - id: D4
    description: "Global primitive layer follows the UI-SPEC Shared Primitives contract (sizes, D4 border, focus rings, round buttons, disabled, reduced motion, no stack overflow)"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/primitives.spec.ts (14 primitive tests)"
        status: pass
    human_judgment: false
  - id: D5
    description: "Token audit tool reports findings and exits non-zero; clean on styles.scss and index.html"
    verification:
      - kind: other
        ref: "bash tests/tools/audit-k-deck.sh frontend/src/styles.scss frontend/src/index.html (clean); seeded probe exits 1 with [A1] and [A4]"
        status: pass
    human_judgment: false
  - id: D6
    description: "Production build exits 0 under the Netlify command"
    requirement: UI-E
    verification:
      - kind: other
        ref: "npm --prefix frontend run build -- --configuration production (exit 0, Initial total 725.68 kB)"
        status: pass
    human_judgment: false
  - id: D7
    description: "112px Bricolage ticker does not visibly shift on font swap at 1440 and 390"
    verification: []
    human_judgment: true
    rationale: "Backstop item: needs a human to watch the swap; the deck ticker does not exist yet (later plan)"
  - id: D8
    description: "Stack depth layers read correctly behind the card"
    verification: []
    human_judgment: true
    rationale: "Paint order cannot be asserted from computed styles; checked once by eye on a screenshot, final review belongs to the phase UI checkpoint"

duration: 10min
completed: 2026-12-03
status: complete
---

# Phase 7 Plan 01: Foundation Summary

**K design tokens, Bricolage Grotesque and a complete global primitive layer in styles.scss, proven by a backend-free Playwright harness whose mock aborts any request that could place a real order**

## Performance

- **Duration:** ~10 min
- **Started:** 2026-12-03T15:17:00Z
- **Completed:** 2026-12-03T15:27:00Z
- **Tasks:** 2 (1 tracer, 1 auto)
- **Files modified:** 10

## Baseline (Pitfall 3)

Production build on the untouched branch, recorded before any frontend edit:

| | Raw | Estimated transfer |
|---|---|---|
| **Initial total (baseline)** | **714.10 kB** | **174.57 kB** |
| Initial total after this plan | 725.68 kB (+11.58 kB) | 176.63 kB |

The 500 kB budget `Warning:` is pre-existing and not a failure; no `Error:` line, exit 0. Growth is far below the +100 kB flag threshold. Later plans delete per-page primitive copies, so it should drop.

## Accomplishments

- Branch `phase-07-ui-rebuild` was already checked out by the orchestrator (D-08); no branch created or switched.
- Playwright now starts `ng serve` itself (`webServer`, `reuseExistingServer: true`, `PW_PORT`, default 4200), so the live-backend specs keep working unchanged.
- `tests/helpers/mock-api.ts`: one dispatcher, fake token, fixtures for every GET, `THREE_RECS` / `ONE_REC` / `EXPIRED_REC`. Probe confirmed: approve is counted locally, all other non-GETs and every production-host request are aborted and land in `state.unexpected`.
- `index.html` loads Bricolage Grotesque from the exact UI-SPEC URL, theme-color `#0B3D2E`, title/viewport/base/favicon untouched.
- `styles.scss`: full K palette, radii, surface-context variables, and the primitives (buttons, round buttons, cards, stack, KPI, table, chips, alerts, fields, segmented, spinner, page layout, utilities, reduced motion). Legacy gradient classes, keyframes, tokens and the bare 44px `button, a` rule are gone.
- Favicon redrawn (green tile, yellow line, cream dot); `test-results/`, `playwright-report/`, `tests/screenshots/` gitignored.
- `tests/tools/audit-k-deck.sh` for every later plan: prints `[A<n>] path:line: text`, exits 1 on findings.

## Task Commits

1. **Task 1 (tracer): branch, mocked harness, webServer, tokens, font** - `c1f9174d` (feat)
2. **Task 2: global primitive layer, favicon, gitignore, audit tool, primitive tests** - `60c86128` (feat)
3. **Auxiliary: `.gitattributes` keeping `*.sh` on LF** - `1ee3b66b` (chore)

Tracer gate (`HUMAN_VERIFY_MODE` end-of-phase, automated-only verify): foundation tests and the production build were re-run green, so "Tracer verified end-to-end, expanding".

## Files Created/Modified

- `playwright.config.ts` - webServer entry, PW_PORT knob
- `tests/helpers/mock-api.ts` - seedAuth, mockApi, makeRec, fixtures, API_HOST_GLOB / PROD_API_GLOB
- `tests/screens.spec.ts` - 2 foundation tests, 22 screenshot tests (11 routes x 390/1440), 33 overflow tests (11 routes x 360/768/1024)
- `tests/primitives.spec.ts` - 14 computed-style tests
- `tests/tools/audit-k-deck.sh` - A1-A6 + A5b
- `frontend/src/styles.scss`, `index.html`, `assets/favicon.svg`, `.gitignore`, `.gitattributes`

## Decisions Made

- `.stack` layers need the stacking context on `.stack-wrap`, not on the card. With `isolation: isolate` on the card itself the green layers paint over the card background. Rule for later plans: never put `.fade-in-up` on the `.stack` element, put it on the wrapper.
- Added token `--wash-on-green` so the green-context hover wash needs no raw rgba outside `:root`.
- `.kpi-label` and `.kpi-value` child classes were not named in the spec; they are defined here and later plans can reuse them.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Audit A2 regex flagged the new token --bg-app as the legacy --bg**
- **Found during:** Task 2
- **Issue:** the research regex ends with `\b`; `var(--bg-app)` matches `--bg` followed by a word boundary at the hyphen, so body would fail the audit forever
- **Fix:** `(?![\w-])` instead of `\b`
- **Files modified:** tests/tools/audit-k-deck.sh
- **Committed in:** 60c86128

**2. [Rule 1 - Bug] Audit tool printed no filename for a single-file argument and misread CRLF**
- **Found during:** Task 2 (probe run)
- **Issue:** `grep -r` on one file omits the path (broke the `:root` skip and the `[A1] path:line` format); awk `:root` range missed `}` when the file has CRLF endings (autocrlf=true here)
- **Fix:** `grep -H`, strip `\r` in awk
- **Files modified:** tests/tools/audit-k-deck.sh
- **Committed in:** 60c86128

**3. [Rule 1 - Bug] `test.use({ reducedMotion: 'reduce' })` did not reach matchMedia**
- **Found during:** Task 2 (fade-in duration still 0.4s)
- **Issue:** measured on Playwright 1.62.1 with this config: the context option left `prefers-reduced-motion` false; `page.emulateMedia` works
- **Fix:** kept `test.use` as specified and added `test.beforeEach(page.emulateMedia({ reducedMotion: 'reduce' }))` in screens.spec.ts and primitives.spec.ts. Later specs that need reduced motion (a11y, signal-deck) should do the same, and the one that wants `no-preference` must call `emulateMedia({ reducedMotion: 'no-preference' })`.
- **Files modified:** tests/screens.spec.ts, tests/primitives.spec.ts
- **Committed in:** 60c86128

**4. [Rule 3 - Blocking] Shell script would break on a CRLF checkout**
- **Found during:** Task 2
- **Issue:** `core.autocrlf=true` and no `.gitattributes`; a fresh checkout would give `audit-k-deck.sh` CRLF endings and bash would fail
- **Fix:** `.gitattributes` with `*.sh text eol=lf` (one file outside the plan's list)
- **Committed in:** 1ee3b66b

**5. [Rule 1 - Bug] Plan interface block lists short GET paths**
- **Issue:** `/positions`, `/orders`, `/history`, `/auth/status` are really `/api/robinhood/...` in the services
- **Fix:** fixtures keyed by the real paths read from the services
- **Committed in:** c1f9174d

**Total deviations:** 5 auto-fixed (4 bugs, 1 blocking). **Impact:** all necessary for correctness; no scope creep.

## Issues Encountered

- Plan note for the planner: the primitives test for the stack asserts only that there is no horizontal overflow. Paint order was checked by eye on a screenshot (layers sit behind the card) and is recorded as a human-judgment item above.
- The full 55 route tests in `screens.spec.ts` were intentionally not run: per the plan only the two foundation tests are expected green now; the route tests turn green as later plans restyle each page.

## Verification Results

| Check | Result |
|---|---|
| `PW_PORT=4201 npx playwright test tests/primitives.spec.ts tests/screens.spec.ts -g "primitive\|foundation"` | 16 passed (14 primitive + 2 foundation) |
| `bash tests/tools/audit-k-deck.sh frontend/src/styles.scss frontend/src/index.html` | `audit: clean` |
| Seeded probe (`#123abc`, `font-weight: 700`) | exit 1, `[A1]` and `[A4]` printed |
| `npm --prefix frontend run build -- --configuration production` | exit 0, Initial total 725.68 kB (baseline 714.10 kB) |
| `git check-ignore` on screenshots, test-results, playwright-report | all ignored |
| `git diff main --stat -- netlify.toml backend frontend/package.json frontend/package-lock.json` | empty |
| `git branch --contains HEAD` | only `phase-07-ui-rebuild` |

## Known Stubs

None. (The sticky first column and `min-width: 640px` table rules and the `.kpi-*` child classes are styling contracts with no consumer yet; later plans adopt them.)

## Threat Flags

None. T-07-01 (mock tampering) and T-07-02 (artifact leakage) mitigations implemented and verified; T-07-03 accepted; T-07-SC no package installed.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Every later plan can verify through `seedAuth` + `mockApi` and the audit tool; pages that still reference removed legacy tokens (`--bg`, `--surface`, gradients, `--border`) render unstyled until their plan restyles them. The branch is not deployed in between.
- `--border` was dropped with the other legacy tokens even though it is not in the UI-SPEC migration table; pages still using it need `--line` / `--border-input`.

---
*Phase: 07-ui-rebuild*
*Completed: 2026-12-03*

## Self-Check: PASSED

All created files exist (mock-api.ts, screens.spec.ts, primitives.spec.ts, audit-k-deck.sh, .gitattributes); commits `c1f9174d`, `60c86128`, `1ee3b66b` found on `phase-07-ui-rebuild`; plan commit count measured at 3 from the ledger.
