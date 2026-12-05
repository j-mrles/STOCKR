---
phase: 07-ui-rebuild
verified: 2026-12-04T00:00:00Z
status: human_needed
score: 12/12 must-have groups verified (all non-backstop truths); 5 backstop truths and 1 unresolved UI-SPEC item routed to human
covered_files:
  - .planning/phases/07-ui-rebuild/07-01-PLAN.md
  - .planning/phases/07-ui-rebuild/07-01-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-02-PLAN.md
  - .planning/phases/07-ui-rebuild/07-02-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-03-PLAN.md
  - .planning/phases/07-ui-rebuild/07-03-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-04-PLAN.md
  - .planning/phases/07-ui-rebuild/07-04-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-05-PLAN.md
  - .planning/phases/07-ui-rebuild/07-05-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-06-PLAN.md
  - .planning/phases/07-ui-rebuild/07-06-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-07-PLAN.md
  - .planning/phases/07-ui-rebuild/07-07-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-08-PLAN.md
  - .planning/phases/07-ui-rebuild/07-08-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-09-PLAN.md
  - .planning/phases/07-ui-rebuild/07-09-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-10-PLAN.md
  - .planning/phases/07-ui-rebuild/07-10-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-11-PLAN.md
  - .planning/phases/07-ui-rebuild/07-11-SUMMARY.md
  - .planning/phases/07-ui-rebuild/07-12-PLAN.md
  - .planning/phases/07-ui-rebuild/07-12-SUMMARY.md
  - frontend/src/app/app.component.html
  - frontend/src/app/shared/signal-deck/signal-deck.component.ts
  - frontend/src/styles.scss
  - tests/signal-deck.spec.ts
covered_digest: "v2:sha256:df1f2adf18375092c9ae111fe06f2efd798159830dc4b690ff463da0f328fda9"
behavior_unverified: 0
overrides_applied: 0
re_verification: null
gaps: []
deferred: []
human_verification:
  - test: "Font swap shift on the 112px deck ticker (07-01 backstop, UI-SPEC 'font loading')"
    expected: "On /approvals at 1440 and 390 with a cold cache and throttled network, the Bricolage ticker does not visibly jump when the web font swaps in. If it does, add size-adjust fallback metrics."
    why_human: "Layout shift on font swap is a perceptual judgment; the Playwright run waits for fonts before measuring, so it cannot see it."
  - test: "Sticky phone action row vs the raised Approvals tab (07-05 backstop)"
    expected: "At 360x640 and 390x844 the sticky Reject/Approve row never overlaps or is hidden by the raised yellow Approvals tab or the tab bar, including with the card expanded. If it does, reduce the card min-height from 440 to 400."
    why_human: "Automated 'sticky action row clears the raised tab' tests pass at both sizes, but the plan marks this verification: backstop (visual overlap judgment) and no recorded human sign-off exists."
  - test: "Header glass (07-02 backstop)"
    expected: "The sticky header shows the blurred translucent green over scrolled content in current Chrome/Safari/Firefox, and falls back to opaque green where backdrop-filter is unsupported."
    why_human: "Rendering of backdrop-filter cannot be asserted from computed styles."
  - test: "Chart legibility with 8 series on cream (07-10 backstop)"
    expected: "With 8 watchlist symbols on Home, all 8 lines (palette in CHART_PALETTE) are distinguishable, the dashed trend projection is still readable, and toggles match line colors."
    why_human: "Distinguishability of 8 simultaneous lines is a visual judgment; the contrast ratios (>= 4.73:1) are only a proxy."
  - test: "Visual-density ladder (UI-SPEC UI Considerations 'visual density', 07-12 planner assumption)"
    expected: "On desktop the 44px small pills, 56px landing CTAs and 92px round Approve feel balanced. Any change becomes a follow-up, not an edit."
    why_human: "Explicitly marked unresolved in UI-SPEC and assigned to the human checkpoint; 07-12-SUMMARY records only the 'merge' decision, not a recorded visual sign-off on these five items."
  - test: "Overall K look at 360, 390, 768, 1024, 1440 (07-12 backstop)"
    expected: "Signed-in screens read as K Deck (forest green, cream cards, butter-yellow actions, Bricolage) against the mockups in .planning/phases/07-ui-rebuild/mockups. Optionally run the headed review harness: STOCKR_REVIEW=1 PW_PORT=4214 npx playwright test tests/review.spec.ts --headed."
    why_human: "Fidelity to a design direction is a visual judgment. Screenshots exist under tests/screenshots/phase-07 (gitignored) for this review."
---

# Phase 7: UI Rebuild Verification Report

**Phase Goal:** Restyle every page and component of the Angular frontend to follow the "K · Deck" design direction (forest-green app, cream cards, butter-yellow actions, Bricolage Grotesque, 32px radii, one theme; signal deck as the Approvals layout and top of Home) without changing app behavior. Contract: 07-UI-SPEC.md.
**Verified:** 2026-12-04
**Status:** human_needed
**Re-verification:** No, initial verification (local `main` at 09324c86, which contains merge fc2f0e1a and hotfix merge e510d911).

## Summary

The code on `main` delivers the phase. Every automatically checkable truth holds, and nothing was found to fail. The mocked Playwright suite passed 171 of 172 (the one skip is the `STOCKR_REVIEW`-gated review harness). The production build exits 0. The token audit is clean. No protected file was touched. Status is `human_needed` rather than `passed` only because the plans themselves tag five truths `verification: backstop`, and UI-SPEC leaves "visual density" unresolved. Backstop truths require human judgment. 07-12-SUMMARY records only the "merge" decision, not a visual sign-off on those items.

## Evidence run in this verification

| Check | Command | Result |
|-------|---------|--------|
| Token audit (A1-A6) | `bash tests/tools/audit-k-deck.sh` | `audit: clean`, exit 0 |
| Production build | `npm --prefix frontend run build -- --configuration production` | exit 0. Initial total 724.36 kB raw / 179.09 kB transfer. Budget warning only (500 kB warn), same class as the baseline warning (baseline 714.10 kB; +10.26 kB from the phase and the CR-01 hotfix) |
| Mocked Playwright | `PW_PORT=4214 npx playwright test tests/{screens,a11y,primitives,shell,signal-deck,home,auth-pages,data-pages,content-pages,settings-chart,review}.spec.ts` | 171 passed, 1 skipped (review harness), 0 failed, 1.0m |
| Protected files vs pre-phase `4c709bbf` | `git diff --stat 4c709bbf HEAD -- netlify.toml backend frontend/package.json frontend/package-lock.json frontend/src/app/app.routes.ts frontend/src/app/core` | empty (no change) |
| Root `package.json` | `git diff 4c709bbf HEAD -- package.json` | only `@axe-core/playwright` 4.14.0 added to devDependencies (D-14), no build script |
| Debt markers | grep TBD/FIXME/XXX in `frontend/src`, `tests` | none |
| Gitignore (D-13) | `.gitignore` lines 57-59; `git ls-files` | `test-results/`, `playwright-report/`, `tests/screenshots/` ignored; zero screenshots tracked |

Not run (by decision D-17): `tests/stockr-dashboard.spec.ts` and `tests/v1-uat.spec.ts` need a live backend. Their selectors were checked by reading the templates (see Truth 3).

## Goal Achievement: Observable Truths

| # | Truth (source) | Status | Evidence |
|---|----------------|--------|----------|
| 1 | One K theme across all 11 routes, shell, chart and static assets; tokens only; no gradients, no Inter, no theme service (UI-A, 07-01, 07-02, 07-07..07-10; UI-SPEC "Theme", "Legacy token migration") | VERIFIED | Audit clean. Grep for `ThemeService`, `theme-toggle`, `data-theme`, `prefers-color-scheme`, `gradient-text`, `gradientFlow`, `Inter`, `--text-primary`, `--accent-green` across `frontend/src` finds nothing. `index.html` has the exact Bricolage Grotesque URL and `theme-color #0B3D2E`. The only hex literals outside `styles.scss` are the permitted `CHART_PALETTE` line (`stock-chart.component.ts:34`). `screens.spec.ts` foundation and `primitives.spec.ts` computed-style tests pass |
| 2 | Signal deck is the Approvals layout and the top of Home, one shared component (UI-B, 07-04, 07-05, 07-06) | VERIFIED | `SignalDeckComponent` exists (332 TS / 264 HTML / 547 SCSS lines). Home embeds `<app-signal-deck *ngIf="showDeck()" [showApprovalsLink]="true" />` (`home.component.html:14`); `showDeck` is set once per load (`home.component.ts:227`). `approvals.component.ts` is 60 lines and holds only the page header and Analyze bar, reloading via the deck. 25 tests in `signal-deck.spec.ts` plus `home.spec.ts` pass |
| 3 | Behavior unchanged: routes, services, API calls, test-facing selectors (UI-C; Behavior Rules 1, 2, 5) | VERIFIED | `app.routes.ts` and `core/**` have zero diff vs `4c709bbf`; no `netlify.toml`, `backend/`, `frontend/package.json` or lockfile change. Only `frontend/src` app files, `styles.scss`, `index.html`, favicon changed on the product side. Live-spec selectors present: `.account-summary`, `h2 Holdings`, `No positions found.`, `No trade history found.`, `.dashboard` on Home root, `button` with hidden text "Approve", `Analyze Now`, `Confirm`, "Approvals" link inside `<nav>`, `Cancel Robinhood sign-in` only in Settings. Moved deck logic is confirmed against the service calls: `approve(id)` and `reject(id)` are unchanged |
| 4 | Approving takes two explicit presses; no order request before Confirm; Reject needs Confirm; Go Back sends nothing (07-04) | VERIFIED | `startConfirm` only sets state; only `confirmAction` calls `recommendationsService.approve`. Tests: "approve happy path: no order before Confirm, one after", "Go Back after Approve sends nothing", "Reject then Confirm posts once", "keyboard shortcuts do nothing (D-03)", "drag across the card does nothing (D-01)" all pass. `mock-api.ts` aborts and records any unhandled non-GET and any production-host request, so the suite cannot place a real order |
| 5 | CR-01 hotfix holds: held Enter on Approve cannot confirm (PR #44) | VERIFIED | `signal-deck.component.ts` focuses the confirm sentence (`@ViewChild('confirmText')`), not the Confirm button. Test "held Enter on Approve cannot confirm an order (CR-01)" passes against the current code. Disposition file's claim that it fails on the old code was not re-run (old code is not checked out) |
| 6 | Confirm cannot double-send; expired or finished cards cannot act (07-04, WR-01) | VERIFIED | `confirmAction` returns early on `submitting`, non-null `outcome`, `rejectInFlight`, missing rec, or `isExpired`. Tests "Confirm is disabled while submitting", "double Confirm on Reject sends one reject (WR-01)", "leave animation on an expired card sends no request" pass |
| 7 | Deck states: loading, load error, empty, expanded, confirming, submitting, approved/rejected outcome, order error with retry, expired, last card Finish, Done with Review signals; advance only on explicit press (07-04, 07-05) | VERIFIED | One passing test per state in `signal-deck.spec.ts`. `advance()` is only reachable from the Next signal / Finish button; the reload sets `deckIndex` to 0. D-02 animation test and reduced-motion branch pass |
| 8 | Shell: desktop links with 3px active underline and `aria-current`, bottom tab bar with raised Approvals, account menu, search no-match row, one-row footer, logged-out Login-only shell (07-02) | VERIFIED | `shell.spec.ts` passes at 390, 1024, 1440. `app.component.html` has `aria-label="Account menu"` and `role="status"` "No stocks match" rows (lines 45, 85). Escape handler and `searchNoMatch` present in `app.component.ts` |
| 9 | Home: KPI row, AI brief, chart, restacking watchlist, Latest news (3 cards, hidden on failure), modal dialog semantics with Escape and focus return (07-06) | VERIFIED | `home.spec.ts` passes. `getLatestNews(3)` present; "Latest news" and "See all news" present; `HostListener('document:keydown.escape')`; modal no-match row (`home.component.html:173`) |
| 10 | Landing, Login, Register per mockup and spec; `#features/#showcase/#metrics` kept; all CTAs to `/login` (07-07) | VERIFIED | `auth-pages.spec.ts` passes; landing contains "Trading, one card at a time."; overflow checks at 360-1440 pass |
| 11 | Portfolio, Analytics, News, Trading, Settings, Learn, Chart restyled with the spec'd empty/error/next-step states, keyboard-operable sortable headers, tablist semantics, token-driven chart (07-08, 07-09, 07-10) | VERIFIED | `data-pages`, `content-pages`, `settings-chart` specs pass. "Go to Approvals" buttons exist on Portfolio and Analytics; sortable headers have Enter/Space bindings and `sortBy`; News tabs carry `role="tablist"`/`role="tab"`; chart reads tokens via `getComputedStyle(document.documentElement)` and uses a single `CHART_PALETTE`. Portfolio Symbol sort still does not reorder (pre-existing, see WR-04) |
| 12 | Accessibility and layout gates: no serious/critical axe violations on 11 routes at 390/1440 and overlay states; no horizontal overflow 360-1440 (07-03, D-14) | VERIFIED | `a11y.spec.ts` (harness self-tests, route scans, overlay scans) and `screens.spec.ts` overflow tests at 360/768/1024 pass. Caveat: the axe gate filters to serious/critical, so moderate-impact rules (for example nested `main`, WR-05) are not gated |
| 13 | Release: single revertable merge, human D-10 gate, protected files untouched, build passes (UI-E, 07-11, 07-12) | VERIFIED | Merge `fc2f0e1a` is a two-parent merge on `main`; 07-12-SUMMARY records the user's explicit "merge" decision; production build passes (above). Netlify production deploy was never confirmed through an API (07-12-SUMMARY says so itself); not re-checked here |
| B1 | Font swap does not visibly shift the 112px ticker at 1440 and 390 (07-01, backstop) | UNCERTAIN, human | See human_verification 1 |
| B2 | Sticky phone action row never overlaps the raised Approvals tab at 360x640 and 390x844 (07-05, backstop) | UNCERTAIN, human | Tests pass at both sizes; backstop tag requires human confirmation (human_verification 2) |
| B3 | Header glass blur with opaque fallback (07-02, backstop) | UNCERTAIN, human | CSS present (opaque `--bg-app` line precedes the glass line per plan); rendering needs eyes (human_verification 3) |
| B4 | 8 chart series distinguishable on cream (07-10, backstop) | UNCERTAIN, human | Palette contrast verified numerically in the plan; distinguishability is visual (human_verification 4) |
| B5 | Visual confirmation of B1-B4 and the 44/48/56/92px density ladder at the D-10 checkpoint (07-12, backstop; UI-SPEC unresolved) | UNCERTAIN, human | No recorded sign-off on these items (human_verification 5, 6) |

Score: 13 of 13 non-backstop truths VERIFIED; 5 backstop truths awaiting human judgment. `behavior_unverified`: 0. Every behavior-dependent truth (two-press confirm, no auto-advance, cancellation of leave on expired, double-confirm guards, focus handling) has a named test that exercises it and passed in the full mocked run.

## Required Artifacts

| Artifact | Status | Details |
|----------|--------|---------|
| `frontend/src/styles.scss` (tokens + primitives) | VERIFIED | Exists, substantive, consumed by every component; audit clean |
| `frontend/src/index.html`, `assets/favicon.svg` | VERIFIED | Bricolage URL and theme-color match the spec |
| `frontend/src/app/shared/signal-deck/*` | VERIFIED | Wired from Approvals and Home; data flows from `RecommendationsService.getRecommendations()` |
| `frontend/src/app/pages/approvals/approvals.component.ts` | VERIFIED | Page header + Analyze bar; reloads the deck |
| `frontend/src/app/shared/stock-chart/stock-chart.component.ts` | VERIFIED | Token read at init; `CHART_PALETTE` is the one literal list |
| `playwright.config.ts` (`PW_PORT`, `webServer`, `reuseExistingServer`) | VERIFIED | Used successfully for this run on port 4214 |
| `tests/helpers/mock-api.ts` | VERIFIED | Aborts production host and any unhandled non-GET |
| `tests/{screens,primitives,a11y,shell,signal-deck,home,auth-pages,data-pages,content-pages,settings-chart,review}.spec.ts`, `tests/tools/audit-k-deck.sh` | VERIFIED | All present; all ran green except the gated review harness |

## Key Links

| From | To | Status |
|------|----|--------|
| `approvals.component.ts` | `SignalDeckComponent.loadRecommendations()` | WIRED |
| `signal-deck.component.ts` | `recommendationsService.approve/reject` | WIRED (only via `confirmAction`) |
| `home.component.html` | `<app-signal-deck [showApprovalsLink]>` | WIRED |
| `home.component.ts` | `NewsService.getLatestNews(3)` | WIRED, errors hide the block |
| `stock-chart.component.ts` | `:root` tokens via `getComputedStyle` | WIRED |
| `tests/*.spec.ts` | `tests/helpers/mock-api.ts` | WIRED |
| Landing CTAs | `/login` | WIRED (landing spec) |

## Requirements Coverage

REQUIREMENTS.md contains no IDs for this phase; ROADMAP lists `Requirements: TBD`. The plans use the derived IDs from 07-RESEARCH.md. All five are accounted for and none is orphaned.

| ID | Meaning | Plans | Status | Evidence |
|----|---------|-------|--------|----------|
| UI-A | All routes, shell, chart, assets restyled to K, one theme, tokens only | 01, 02, 05-11 | SATISFIED (visual fidelity pending human) | Truths 1, 8-11; audit clean |
| UI-B | `SignalDeckComponent` hosts moved Approvals logic; Approvals and Home render it identically | 04, 05, 06 | SATISFIED | Truths 2, 4-7 |
| UI-C | Behavior unchanged | 01, 02, 04, 06-11 | SATISFIED | Truth 3; protected-file diff empty. Live-backend specs not run (D-17, documented decision, not a gap) |
| UI-D | Mocked deck tests, screenshots, axe pass exist and pass | 01, 02, 03, 04-11 | SATISFIED | 171 passing tests; screenshots dir populated and untracked |
| UI-E | Production build passes; one-merge rollout with human checkpoint | 01, 11, 12 | SATISFIED | Build exit 0; merge `fc2f0e1a`; recorded human "merge" decision |

## Anti-Patterns and Open Review Findings

No TBD/FIXME/XXX markers. No stub, hollow-prop or disconnected data found in the touched components. The deck's data source is the real `RecommendationsService`.

12 findings from 07-REVIEW.md are open by design (07-REVIEW-DISPOSITION.md). None contradicts a must-have truth; none is a blocker. I read the code behind the ones that bear on phase truths.

| ID | Severity | Effect on this verification |
|----|----------|------------------------------|
| WR-03 | Warning | Real. `loadRecommendations` has no switchMap or in-flight guard, so a slow earlier load can overwrite a newer one after Analyze Now. Order safety is unaffected (approve is id-based and confirmation-gated). Can show a stale deck. Not covered by a test |
| WR-04 | Warning | Real, pre-existing (also in `deferred-items.md`). Portfolio Symbol sort never reorders. The must-have only requires the header be keyboard-operable and announce sort state, and that is met. Note that it announces a sort that does not happen |
| WR-05 | Warning | Nested `<main>` on Landing. The axe gate filters to serious/critical, so this passes the gate by construction |
| WR-06 | Warning | Footer `href="#"` resolves against `<base href="/">` and navigates away, dropping deck state. The spec explicitly kept those placeholder hrefs, so this matches the contract but is a real UX defect |
| WR-07 | Warning | Chart period control has tab roles without tab behavior |
| WR-08 | Warning | Test-only (mock override bypasses the order counter) |
| IN-01..IN-06 | Info | `console.log` left in shell (`app.component.ts:154`), duplicate MFA prompt, redundant ARIA, sentence-split on abbreviations, audit false positives, unsourced landing claims |

Fixed and verified here: CR-01, WR-01, WR-02 (tests named in the disposition exist and pass).

## Gaps Summary

None. No truth failed and no artifact is missing, stubbed or unwired.

Human decision needed, in priority order:
1. The five backstop truths and visual density (see `human_verification`). The plans define these as human-judged. The sticky-action-row item already has passing automated tests at both required viewports, so it is the lowest risk of the five.
2. Optionally schedule the 12 open review findings. WR-03 is the only one that can show a user wrong data on a safety-critical screen; WR-06 can drop deck state mid-session.

---

_Verified: 2026-12-04_
_Verifier: Claude (gsd-verifier)_
