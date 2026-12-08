---
phase: "7"
slug: "ui-rebuild"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
status: validated
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-02"
---

# Phase 7 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution. Source: `07-RESEARCH.md` § Validation Architecture.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | Playwright Test 1.62.1 (chromium) + `@axe-core/playwright` 4.14.0 (root devDependency, D-14) |
| **Config file** | `playwright.config.ts` (root; `testDir: ./tests`, `baseURL: http://localhost:4200`) |
| **Quick run command** | `npx playwright test tests/signal-deck.spec.ts` (needs `ng serve` on :4200) |
| **Full suite command** | `npx playwright test tests/signal-deck.spec.ts tests/screens.spec.ts tests/a11y.spec.ts` (mocked API, no backend) + `cd frontend && npm run build -- --configuration production` |
| **Estimated runtime** | ~90 seconds (build ~13 s + mocked specs) |

---

## Sampling Rate

- **After every task commit:** V1 production build + the spec file for the area touched + the relevant audit grep (A1–A6)
- **After every plan wave:** V1 + V2 (all mocked specs) + A1–A6
- **Before `/gsd-verify-work` and the D-10 merge checkpoint:** V1–V10 green, V3 (existing specs, live backend) green in the user's environment, 22 screenshots reviewed
- **Max feedback latency:** 120 seconds

---

## Per-Task Verification Map

Filled by the planner per task (each task's `<verify><automated>` + `<fails_when>`). Required coverage:

| Behavior | Test Type | Automated Command | File Exists | Status |
|----------|-----------|-------------------|-------------|--------|
| Production build passes under Netlify command | build | `cd frontend && npm run build -- --configuration production` | ✅ | ✅ green |
| Deck flow; no order request before Confirm; expired/empty/error/done; D-06 first-sentence pitch | e2e (mocked) | `npx playwright test tests/signal-deck.spec.ts` | ✅ | ✅ green |
| All 11 routes render at 390/1440 with no horizontal overflow; screenshots saved | e2e (mocked) | `npx playwright test tests/screens.spec.ts` | ✅ | ✅ green |
| No serious/critical axe violations on all routes | e2e (mocked) | `npx playwright test tests/a11y.spec.ts` | ✅ | ✅ green |
| Existing selectors still pass | e2e (live backend) | `npx playwright test tests/stockr-dashboard.spec.ts tests/v1-uat.spec.ts` | ✅ (user env) | ⏸ manual (live backend, user env) |
| Token-only styling (raw hex, legacy tokens, gradients/Inter, weights, sub-14px, theme leftovers) | static audit | greps A1–A6 in `07-RESEARCH.md` | ✅ | ✅ green (audit-k-deck.sh clean) |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

### Planned per-task commands (every Playwright run is prefixed `PW_PORT=42NN`, NN = plan number)

| Plan / Task | Automated command(s) | Wave 0 file created by |
|-------------|----------------------|------------------------|
| 07-01 T1 (tracer) | `npx playwright test tests/screens.spec.ts -g "foundation"`; production build; branch ref check | 07-01 T1 (mock-api, screens.spec) |
| 07-01 T2 | `npx playwright test tests/primitives.spec.ts tests/screens.spec.ts -g "primitive\|foundation"`; `bash tests/tools/audit-k-deck.sh …`; audit self-test; build; `git check-ignore` | 07-01 T2 (primitives.spec, audit script) |
| 07-02 T1-T2 | `npx playwright test tests/shell.spec.ts`; audit on app.component.*; build | 07-02 T1 (shell.spec) |
| 07-03 T0 | blocking-human package confirm | — |
| 07-03 T1-T2 | `npx playwright test tests/a11y.spec.ts -g "harness self-test"`; `--list` = 30 tests; `npm ls`; package.json script/pin check; protected-file diff | 07-03 T1 (a11y.spec) |
| 07-04 T1-T2 | `npx playwright test tests/signal-deck.spec.ts`; build; negative binding grep on deck files | 07-04 T1 (signal-deck.spec) |
| 07-05 T1-T2 | signal-deck.spec; screens + a11y `-g "/approvals @\|overlay deck"`; audit; build | — |
| 07-06 T1-T3 | `npx playwright test tests/home.spec.ts`; screens + a11y `-g "/home @\|overlay watchlist-modal"`; audit; build | 07-06 T1 (home.spec) |
| 07-07 T1-T3 | auth-pages.spec; screens + a11y for `/`, `/login`, `/register`, `overlay landing-menu`; audit; build | 07-07 T1 (auth-pages.spec) |
| 07-08 T1-T2 | data-pages.spec; screens + a11y for `/portfolio`, `/analytics`; audit; build | 07-08 T1 (data-pages.spec) |
| 07-09 T1-T2 | content-pages.spec; screens + a11y for `/news`, `/trading`; audit; build | 07-09 T1 (content-pages.spec) |
| 07-10 T1-T3 | settings-chart.spec; screens + a11y for `/settings`, `/learn`, `/home`; audit; palette count; build | 07-10 T1 (settings-chart.spec) |
| 07-11 T1-T3 | review.spec (skipped / no-pause desktop / no-pause phone); full audit; full mocked suite; 22 screenshots untracked; protected-file diff; selector greps; `gh pr view`/`gh pr checks` | 07-11 T1 (review.spec) |
| 07-12 T1-T3 | `gh pr view` OPEN MERGEABLE; branch contains main; checks; blocking-human decision; MERGED + two-parent merge commit | — |

---

## Wave 0 Requirements

- [x] Branch `phase-07-ui-rebuild` created from `main` before any code task (D-08)
- [x] `npm install -D --save-exact @axe-core/playwright@4.14.0` at repo root; `npx playwright install chromium`
- [x] `tests/helpers/mock-api.ts` — catch-all + per-endpoint mocks + fixtures
- [x] `tests/signal-deck.spec.ts`, `tests/screens.spec.ts`, `tests/a11y.spec.ts`
- [x] `.gitignore`: `tests/screenshots/`, `test-results/`, `playwright-report/`
- [x] Record baselines: build size (714.10 kB) and a V3 run on `main` in the user's environment

---

## Manual-Only Verifications

| Behavior | Why Manual | Test Instructions |
|----------|------------|-------------------|
| D-10 pre-merge review of the new look | Human judgment; merging deploys to production | See CONTEXT D-10 and the review route chosen for authenticated screens |
| Visual density / button ladder (UI-SPEC unresolved item) | Visual judgment | Review screenshots at 390/1440 |
| Backstop items: font swap CLS, sticky phone action row vs raised tab, chart legibility with 8 series | Visual | Check at 360×640, 390×844, 1440 |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 120s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** validated 2026-12-07 (validate-phase audit)

---

## Validation Audit 2026-12-07

Full mocked suite (signal-deck, screens, a11y, primitives, shell, home, auth-pages, data-pages, content-pages, settings-chart, font-fallback, review): 184 passed, 1 skipped (`review.spec.ts` opt-in harness, `STOCKR_REVIEW=1`). `audit-k-deck.sh`: clean. Production build: passes (initial bundle 726.15 kB, over the 500 kB budget warning; baseline was 714.10 kB). Backstop items (font swap, 8-series chart) closed by 07-UAT.md 2026-12-07.

| Metric | Count |
|--------|-------|
| Gaps found | 0 |
| Resolved | 0 |
| Escalated | 0 |
