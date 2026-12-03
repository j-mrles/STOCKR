---
phase: 07-ui-rebuild
plan: 03
subsystem: testing
tags: [playwright, axe-core, accessibility, wcag, devDependency]

requires:
  - phase: 07-ui-rebuild
    provides: "tests/helpers/mock-api.ts (seedAuth, mockApi, THREE_RECS, ONE_REC), 07-02 shell with account menu"
provides:
  - "@axe-core/playwright 4.14.0 exact-pinned root devDependency (D-14)"
  - "tests/a11y.spec.ts: scan(page) helper, 2 harness self-tests, 22 route scans, 6 overlay scans"
affects: [07-04, 07-05, 07-06, 07-07, 07-08, 07-09, 07-10, 07-11, 07-12]

actuals:
  tokens: 2400
  tasks: 3
  commits: 2

plan_head_before: ed1141e463b6e59994304b114a1fac50ce0dd2f1
plan_head_after: f0014cb92182fc62441055dac67023ff612bccdb

tech-stack:
  added: ["@axe-core/playwright@4.14.0 (root devDependency, exact pin)"]
  patterns:
    - "scan(page) waits networkidle + document.fonts.ready under emulated reduced motion, runs AxeBuilder with wcag2a/wcag2aa/wcag21a/wcag21aa, returns serious/critical as `${id}:${nodes}`"
    - "Stable titles for -g filters: `a11y <route> @390|@1440` and `a11y overlay <name>`"

key-files:
  created:
    - tests/a11y.spec.ts
  modified:
    - package.json
    - package-lock.json

key-decisions:
  - "Pinned 4.14.0 with --save-exact (not the 8-day-old 4.14.1) after a blocking human confirmation"
  - "No axe rule disabled and no element excluded; no lightweight-charts exclusion added because nothing needed it yet"
  - "Each test also calls page.emulateMedia({ reducedMotion: 'reduce' }) because test.use reducedMotion does not reach matchMedia on Playwright 1.62.1 (prior-wave finding)"
  - "landing-menu waits for `.lp-mobile-menu, [role=\"menu\"]` (current markup or the UI-SPEC popover) instead of aria-expanded, which the landing toggle does not yet have"

patterns-established:
  - "Later plans run `PW_PORT=<port> npx playwright test tests/a11y.spec.ts -g \"<title>\"` to turn their screens green"

requirements-completed: [UI-D]

coverage:
  - id: D1
    description: "@axe-core/playwright installed only after human approval, exact-pinned 4.14.0 as root devDependency; no build script; frontend package files and netlify.toml unchanged"
    requirement: UI-D
    verification:
      - kind: other
        ref: "npm ls @axe-core/playwright -> @axe-core/playwright@4.14.0"
        status: pass
      - kind: other
        ref: "node -e check: no scripts.build, devDependencies['@axe-core/playwright'] === '4.14.0' (exit 0)"
        status: pass
      - kind: other
        ref: "git diff --exit-code main -- frontend/package.json frontend/package-lock.json netlify.toml (exit 0)"
        status: pass
    human_judgment: false
  - id: D2
    description: "Scan helper fails on serious/critical violations and passes a clean page"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/a11y.spec.ts#a11y harness self-test: detects violations"
        status: pass
      - kind: e2e
        ref: "tests/a11y.spec.ts#a11y harness self-test: clean page passes"
        status: pass
    human_judgment: false
  - id: D3
    description: "22 route scans and 6 overlay scans registered with stable titles"
    requirement: UI-D
    verification:
      - kind: other
        ref: "PW_PORT=4203 npx playwright test tests/a11y.spec.ts --list -> Total: 30 tests in 1 file"
        status: pass
    human_judgment: false
  - id: D4
    description: "Route and overlay scans pass against the restyled screens"
    verification: []
    human_judgment: true
    rationale: "Intentionally not run here: they go green as each page is restyled by later plans, which run them with -g filters"

duration: 12min
completed: 2026-12-03
status: complete
---

# Phase 7 Plan 03: Axe Accessibility Gate Summary

**Human-approved, exact-pinned `@axe-core/playwright@4.14.0` root devDependency plus `tests/a11y.spec.ts`: a WCAG 2.0/2.1 A+AA scan helper proven by two self-tests, with 22 route scans (11 routes at 390 and 1440) and 6 overlay scans registered for later plans to turn green**

## Performance

- **Duration:** ~12 min
- **Tasks:** 3 (1 checkpoint pre-resolved, 1 tracer, 1 auto)
- **Files:** 3 (1 created, 2 modified)

## Package Legitimacy Gate (Task 0, T-07-SC)

The blocking-human checkpoint was resolved by the human before this dispatch via the orchestrator.

- **Human reply:** "approved" — the user chose "Approve 4.14.0" for `@axe-core/playwright@4.14.0` as an exact-pinned root devDependency (2026-12-03).
- **Evidence shown to the user** (`npm view @axe-core/playwright@4.14.0 name version maintainers repository.url scripts dist.integrity time.modified`):
  - name `@axe-core/playwright`, version `4.14.0`
  - maintainers dqlabs <labs@deque.com>, wilcofiers, dylanb, npmdeque <axe@deque.com>, stephendeque
  - repository.url `git+https://github.com/dequelabs/axe-core-npm.git`
  - scripts: test, build, prepare (`pnpm exec playwright install && pnpm run build`, repo-dev only, not run on registry install), test:ts, coverage, prebuild, test:esm, pack:lint, lint:types, test:export, lint:package, test:commonjs. No install, postinstall or preinstall.
  - dist.integrity `sha512-SGUhG5PIHd2eMdpgBF2PyQLOhX+qyDR2PT4cmoS4Qk2ak+jX/rrSvst9l0PGv5WTHolKpUMvVmoHpr4cZgf1RQ==`
  - time.modified `2026-11-24T16:23:31.191Z`
- **Executor re-check before install:** the same `npm view` was re-run; name, version, maintainers, repository, scripts, integrity and modified time were identical, so install proceeded. The lockfile entry `node_modules/@axe-core/playwright` records version 4.14.0 and the same integrity hash.

## Accomplishments

- `npm install -D --save-exact @axe-core/playwright@4.14.0` at the repo root; package.json gains `"@axe-core/playwright": "4.14.0"` (no caret), lockfile +27 lines, no build script, `frontend/package.json`, its lockfile and `netlify.toml` unchanged vs main.
- `scan(page)` helper: emulated reduced motion, `networkidle`, `document.fonts.ready`, AxeBuilder with `wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`, returns serious/critical violations as `${id}:${nodes.length}`.
- Self-tests: a page with an empty button and an alt-less image yields `button-name` and `image-alt`; a minimal clean page yields `[]`.
- 22 route scans (`/`, `/login`, `/register` without token; `/home`, `/approvals`, `/analytics`, `/news`, `/trading`, `/portfolio`, `/settings`, `/learn` with `seedAuth`) each also assert `state.unexpected` is empty.
- 6 overlay scans: `account-menu`, `watchlist-modal`, `deck-expanded`, `deck-confirming` (Confirm never clicked), `deck-done` (mocked reject, ONE_REC), `landing-menu`.

## Task Commits

1. **Task 0: package legitimacy checkpoint** - resolved by the human before dispatch (no commit)
2. **Task 1 (tracer): install, scan helper, self-tests** - `8bb3e87e` (feat)
3. **Task 2: route and overlay scans** - `f0014cb9` (test)

Tracer gate (`HUMAN_VERIFY_MODE` end-of-phase, automated-only verify): the `harness self-test` run, `npm ls`, build-script/pin check and protected-file diff all passed ("Tracer verified end-to-end, expanding").

## Files Created/Modified

- `package.json` - devDependency `@axe-core/playwright` 4.14.0
- `package-lock.json` - lockfile entry with integrity hash
- `tests/a11y.spec.ts` - helper, 2 self-tests, 22 route scans, 6 overlay scans

## Decisions Made

See `key-decisions` in the frontmatter.

## Deviations from Plan

**1. [Rule 3 - Blocking] Landing menu wait does not use aria-expanded**
- **Found during:** Task 2
- **Issue:** the first draft waited for `aria-expanded="true"` on the landing toggle, but the existing toggle has no such attribute, so the test could never reach the scan until the landing plan restyles it.
- **Fix:** wait for `.lp-mobile-menu, [role="menu"]` (current markup or UI-SPEC popover card).
- **Files modified:** tests/a11y.spec.ts
- **Commit:** f0014cb9

**Total deviations:** 1 auto-fixed (blocking). **Impact:** none on scope.

## Issues Encountered

- The 28 route and overlay scans were not run (by design); the plan only requires they register and compile. Whether they pass today is unknown and is each later plan's job to turn green.
- Git prints an LF to CRLF warning for `tests/a11y.spec.ts`; harmless.

## Verification Results

| Check | Result |
|---|---|
| `PW_PORT=4203 npx playwright test tests/a11y.spec.ts -g "harness self-test"` | 2 passed (run before and after Task 2) |
| `PW_PORT=4203 npx playwright test tests/a11y.spec.ts --list` | `Total: 30 tests in 1 file` |
| `npm ls @axe-core/playwright` | `@axe-core/playwright@4.14.0` |
| build-script / exact-pin node check | exit 0 |
| `git diff --exit-code main -- frontend/package.json frontend/package-lock.json netlify.toml` | exit 0 |
| `grep -n "disableRules\|\.exclude(" tests/a11y.spec.ts` | no output |

## Known Stubs

None.

## Threat Flags

None. T-07-SC mitigated (blocking human gate, exact pin, no install scripts, integrity hash recorded); T-07-07 mitigated (no build script, protected files unchanged).

## User Setup Required

None.

## Next Phase Readiness

- Later plans filter with `-g "a11y /home @390"`, `-g "a11y overlay deck-expanded"` etc. and must keep every selector the overlay tests use (`button[aria-label="Account menu"]`, `[role="menu"]`, `[role="dialog"]`, `button:has-text("Configure Watchlist")`, "Tell me more", "Show less", `button.btn-approve`, `button.btn-reject`, "Confirm", "Finish", "Done.", `button[aria-label="Toggle menu"]`).
- Ready for 07-04.

---
*Phase: 07-ui-rebuild*
*Completed: 2026-12-03*

## Self-Check: PASSED

`tests/a11y.spec.ts`, `package.json`, `package-lock.json` exist; commits `8bb3e87e` and `f0014cb9` found on `phase-07-ui-rebuild`; plan commit count measured at 2 from the ledger.
