---
phase: 07-ui-rebuild
plan: 15
subsystem: ui
tags: [fonts, size-adjust, font-face, bricolage, layout-shift, playwright]

requires:
  - phase: 07-ui-rebuild
    provides: "Bricolage Grotesque loaded from Google Fonts with display=swap (07-01), .deck-ticker (07-04), landing .sample-ticker"
provides:
  - "Metric-matched local fallback faces 'Bricolage Fallback' (400/600/800) and 'Bricolage Fallback Display' (800)"
  - "--font-display token used by the hero tickers"
  - "tests/font-fallback.spec.ts regression test that proves it measured the fallback state before the swap"
affects: [phase-07-verification, 07-UAT G-07-1]

actuals:
  tokens: 3500
  tasks: 2
  commits: 4

plan_head_before: 09d783adfa60438a1f63f0e94d15fee3b37053ea
plan_head_after: cdc91833dc916e9dd2f7fb2522580e61116f3a0b

tech-stack:
  added: []
  patterns:
    - "Metric-matched local() @font-face fallback with size-adjust and ascent/descent/line-gap overrides (override = target / size-adjust)"
    - "Swap regression test: hold fonts.gstatic.com, assert the web face is still loading, measure fallback, release, measure web font"

key-files:
  created:
    - tests/font-fallback.spec.ts
  modified:
    - frontend/src/styles.scss
    - frontend/src/app/shared/signal-deck/signal-deck.component.scss
    - frontend/src/app/pages/landing/landing.component.scss

key-decisions:
  - "Kept index.html and its display=swap link unchanged; fixed the swap by making the fallback metric-compatible (debug resolution option (a))"
  - "Two fallback families (text and display) because font-optical-sizing makes Bricolage 800 at 112px about 12% narrower than 16px text"
  - "Landing .sample-ticker also uses --font-display (plan discretion): same uppercase 800 ticker, logged-out first visit always has a cold cache"
  - "No tuning of the display size-adjust was needed; it stays at 88% (ascent 105.68%, descent 30.68%)"

patterns-established:
  - "Display-size 800 tickers take font-family: var(--font-display); all other text keeps var(--font-sans)"

requirements-completed: [UI-A, UI-D, UI-E]

coverage:
  - id: D1
    description: "On /approvals at 1440, the NVDA deck ticker keeps width (<=5%), baseline (<=2px) and box height (<=0.5px) when Bricolage swaps in, and the desktop nav moves <=2px"
    requirement: "UI-A"
    verification:
      - kind: automated_ui
        ref: "tests/font-fallback.spec.ts#font swap keeps the deck ticker and nav still @1440 (G-07-1)"
        status: pass
    human_judgment: false
  - id: D2
    description: "On /approvals at 390 (88px ticker) the same width, baseline and box limits hold"
    requirement: "UI-D"
    verification:
      - kind: automated_ui
        ref: "tests/font-fallback.spec.ts#font swap keeps the deck ticker still @390 (G-07-1)"
        status: pass
    human_judgment: false
  - id: D3
    description: "The landing page sample ticker (88px, 800) meets the same width, baseline and box limits at 1440"
    requirement: "UI-E"
    verification:
      - kind: automated_ui
        ref: "tests/font-fallback.spec.ts#font swap keeps the landing sample ticker still @1440 (G-07-1)"
        status: pass
    human_judgment: false
  - id: D4
    description: "Bricolage Grotesque stays the first family; only weights 400/600/800 are used; foundation-token, screens, axe, primitives, shell and signal-deck specs plus audit-k-deck and the production build stay green"
    requirement: "UI-A"
    verification:
      - kind: automated_ui
        ref: "npx playwright test tests/screens.spec.ts tests/a11y.spec.ts tests/primitives.spec.ts tests/shell.spec.ts tests/signal-deck.spec.ts (23 + 50 passed)"
        status: pass
      - kind: other
        ref: "bash tests/tools/audit-k-deck.sh (audit: clean)"
        status: pass
      - kind: other
        ref: "npm --prefix frontend run build -- --configuration production --output-path dist/verify-07-15 (exit 0)"
        status: pass
    human_judgment: false
  - id: D5
    description: "The swap no longer looks jarring to a person on a cold load (cap-height residual of about 3px and per-ticker width spread remain)"
    verification: []
    human_judgment: true
    rationale: "Perceived visual stability of a font swap is a human judgment; the automated limits only bound width, baseline and nav movement on Chromium/Windows"

duration: 40min
completed: 2026-12-07
status: complete
---

# Phase 7 Plan 15: Font-swap layout shift (G-07-1) Summary

**Metric-matched local Arial fallback faces (text 400/600/800 plus a display 800 face with size-adjust 88%) cut the Bricolage swap on the hero tickers from about +19% width / 9px baseline jump / 27px nav slide to within -4.2% / 0px / 0.3px, pinned by a swap regression test that proves it measured the fallback first.**

## Performance

- **Duration:** about 40 min
- **Completed:** 2026-12-07T19:05Z
- **Tasks:** 2 (TDD: RED, GREEN, RED, GREEN)
- **Files modified:** 4 (1 created, 3 modified)

## Accomplishments

- Four `@font-face` rules in `frontend/src/styles.scss`: `'Bricolage Fallback'` at 400/600/800 and `'Bricolage Fallback Display'` at 800, all local Arial / Arial Bold with `size-adjust` and ascent/descent/line-gap overrides (override = 93% / 27% / 0 divided by size-adjust).
- `--font-sans` gains `'Bricolage Fallback'` right after `'Bricolage Grotesque'`; new `--font-display` token; `.deck-ticker` and `.sample-ticker` use it.
- `tests/font-fallback.spec.ts`: holds `fonts.gstatic.com`, asserts a Bricolage FontFace is `loading` and none `loaded` while the fallback is measured (non-vacuous), releases, waits for load, measures again, asserts 5% width / 2px baseline / 0.5px box / 2px nav. It skips with a stated reason when Arial or the font host is unavailable (no skips occurred here).

## Swap metrics (Chromium / Windows 11, fallback state minus Bricolage state)

| Case | Phase | widthPct | baselineDelta | boxHDelta | navDx | fb width | Bricolage width |
|---|---|---|---|---|---|---|---|
| Deck NVDA @1440 (112px) | RED (unfixed) | +18.94% | -9 px | 0 | -26.91 px | 320.66 | 269.59 |
| Deck NVDA @1440 (112px) | GREEN | -3.05% | 0 px | 0 | -0.23 to -0.31 px | 261.36 | 269.59 |
| Deck NVDA @390 (88px) | RED (unfixed) | +17.55% | -8 px | 0 | n/a (nav hidden) | 251.95 | 214.33 |
| Deck NVDA @390 (88px) | GREEN | -4.18% | 0 px | 0 | n/a | 205.36 | 214.33 |
| Landing NVDA @1440 (88px) | RED (unfixed) | +17.55% | -8 px | 0 | null | 251.95 | 214.33 |
| Landing NVDA @1440 (88px) | RED (display face on deck only, `.sample-ticker` still on text fallback) | +7.44% | 0 px | 0 | null | 230.28 | 214.33 |
| Landing NVDA @1440 (88px) | GREEN | -4.18% | 0 px | 0 | null | 205.36 | 214.33 |

Final display face: `size-adjust: 88%`, `ascent-override: 105.68%`, `descent-override: 30.68%`, `line-gap-override: 0%`. The bounded tuning rule (87-90%) was not needed. The GREEN numbers reproduce the debug session's "split Arial" candidate (-3.1% / -4.2%, baseline 0, nav 0.24px).

## Task Commits

1. **Task 1 (tracer): RED** - `3598a949` (test) failing @1440 swap test
2. **Task 1 (tracer): GREEN** - `b61a97d4` (feat) text and display fallback faces, `--font-display`, `.deck-ticker`
3. **Task 2: RED** - `bca71c0e` (test) @390 and landing cases (landing red at +7.44%)
4. **Task 2: GREEN** - `cdc91833` (feat) `.sample-ticker` uses `--font-display`

**Plan metadata:** docs commit follows this SUMMARY.

## Files Created/Modified

- `tests/font-fallback.spec.ts` - three swap regression tests with the shared `measureSwap` helper
- `frontend/src/styles.scss` - four fallback `@font-face` rules, `--font-sans` update, `--font-display`
- `frontend/src/app/shared/signal-deck/signal-deck.component.scss` - `.deck-ticker` font-family
- `frontend/src/app/pages/landing/landing.component.scss` - `.sample-ticker` font-family

## Decisions Made

See key-decisions in the frontmatter. `index.html` was not touched.

## Deviations from Plan

### Observations (no code deviation)

**1. Landing page has no `nav.nav-links.desktop-nav`.** The header (and that nav) renders only when `!isLandingPage()`, and the landing page has its own `nav.lp-nav`. `navDx` is therefore null for the landing case, and the test (as the plan wrote it, "when navDx is not null") does not assert a nav limit there. The nav limit is covered by the deck @1440 case. The plan's must-have truth "meets the same ... nav limits at 1440" is satisfied only for the width and baseline limits on the landing page.

**2. Task 2's second test (@390) and landing test were first written and run together with Task 1's test** to capture all RED numbers against unfixed CSS, then split into the two RED commits as the plan sequences them.

**Total deviations:** 0 auto-fixed. **Impact on plan:** none.

## Accepted residuals (from the debug session)

- Cap height stays about 3px short at 112px: size-adjust cannot match Bricolage's taller opsz-96 caps.
- Per-ticker width spread is about +/-8% across tickers; NVDA is the measured case (40-ticker range -7.6% to +8.6% at 112px).
- The lowercase 800 logo and the uppercase 14px eyebrow shift slightly more than they do unmatched, about 5-8% of a short word.
- Chromium on Windows only; macOS, Linux and Android fallbacks were not measured. No cross-platform exactness is claimed.

## Issues Encountered

None. Regression gates all green: screens + a11y (foundation tokens, `/`, `/approvals`, `/home` at all widths, 23 passed); primitives + shell + signal-deck (50 passed); `audit-k-deck.sh` clean; production build to `dist/verify-07-15` exit 0 with only the expected 500 kB budget warning.

## Threat Flags

None. The new `local('Arial')` / `local('Arial Bold')` sources are covered by T-07-34 (accepted) and T-07-36 (test skips with a reason if Arial is absent).

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

G-07-1 is closed on Chromium/Windows. This was the last gap-closure plan in phase 07; the phase is ready for re-verification (`/gsd-verify-work 07`).

---
*Phase: 07-ui-rebuild*
*Completed: 2026-12-07*

## Self-Check: PASSED

- tests/font-fallback.spec.ts, frontend/src/styles.scss, signal-deck.component.scss, landing.component.scss all present
- Commits 3598a949, b61a97d4, bca71c0e, cdc91833 present in git log
