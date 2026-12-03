---
phase: "7"
slug: "ui-rebuild"
# status lifecycle: draft (seeded by plan-phase) → validated (set by validate-phase §6)
status: draft
nyquist_compliant: false
wave_0_complete: false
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
| Production build passes under Netlify command | build | `cd frontend && npm run build -- --configuration production` | ✅ | ⬜ pending |
| Deck flow; no order request before Confirm; expired/empty/error/done; D-06 first-sentence pitch | e2e (mocked) | `npx playwright test tests/signal-deck.spec.ts` | ❌ W0 | ⬜ pending |
| All 11 routes render at 390/1440 with no horizontal overflow; screenshots saved | e2e (mocked) | `npx playwright test tests/screens.spec.ts` | ❌ W0 | ⬜ pending |
| No serious/critical axe violations on all routes | e2e (mocked) | `npx playwright test tests/a11y.spec.ts` | ❌ W0 | ⬜ pending |
| Existing selectors still pass | e2e (live backend) | `npx playwright test tests/stockr-dashboard.spec.ts tests/v1-uat.spec.ts` | ✅ (user env) | ⬜ pending |
| Token-only styling (raw hex, legacy tokens, gradients/Inter, weights, sub-14px, theme leftovers) | static audit | greps A1–A6 in `07-RESEARCH.md` | ✅ | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] Branch `phase-07-ui-rebuild` created from `main` before any code task (D-08)
- [ ] `npm install -D --save-exact @axe-core/playwright@4.14.0` at repo root; `npx playwright install chromium`
- [ ] `tests/helpers/mock-api.ts` — catch-all + per-endpoint mocks + fixtures
- [ ] `tests/signal-deck.spec.ts`, `tests/screens.spec.ts`, `tests/a11y.spec.ts`
- [ ] `.gitignore`: `tests/screenshots/`, `test-results/`, `playwright-report/`
- [ ] Record baselines: build size (714.10 kB) and a V3 run on `main` in the user's environment

---

## Manual-Only Verifications

| Behavior | Why Manual | Test Instructions |
|----------|------------|-------------------|
| D-10 pre-merge review of the new look | Human judgment; merging deploys to production | See CONTEXT D-10 and the review route chosen for authenticated screens |
| Visual density / button ladder (UI-SPEC unresolved item) | Visual judgment | Review screenshots at 390/1440 |
| Backstop items: font swap CLS, sticky phone action row vs raised tab, chart legibility with 8 series | Visual | Check at 360×640, 390×844, 1440 |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 120s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
