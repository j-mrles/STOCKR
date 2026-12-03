# Phase 7: UI Rebuild - Research

**Researched:** 2026-12-02
**Domain:** Angular 17 standalone-component restyle (CSS tokens + global primitives), one new shared component (`SignalDeckComponent`), Playwright mocked-API + axe + screenshot test tooling
**Confidence:** HIGH (code state, build, test tooling all verified by running them this session); MEDIUM on Netlify/iOS items flagged below

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**Deck interaction**
- **D-01:** Buttons only. No swipe gestures on phone: approving places a real market order, so no accidental swipes. Matches UI-SPEC.
- **D-02:** Advancing (Next signal / Finish) animates as a short slide-off of the front card plus the next card settling from the stack, about 250ms. Fully disabled under `prefers-reduced-motion: reduce` (instant swap).
- **D-03:** No keyboard shortcuts on desktop. Tab + Enter/Space on real buttons only, to avoid an accidental keypress starting a real order. Matches UI-SPEC.
- **D-04:** Home with no pending signals: the deck is simply absent and the account KPI row leads. No "all caught up" card. Matches UI-SPEC.

**Signal card content**
- **D-05:** Ship the thin card. Phase 7 stays frontend-only; the card shows only fields the recommendations API already returns (ticker, action, strength, risk, expiry, age, reasoning, up to 3 indicator chips). Company name, price, confidence and price history are NOT added in this phase (see Deferred).
- **D-06:** The large 24px pitch line shows the **first sentence** of `rec.reasoning` (split on the first `. `, `! ` or `? `; whole text if there is no sentence break). The full reasoning appears in the expanded "Tell me more" block. This replaces the UI-SPEC's "full reasoning clamped to 4/6 lines" rule; keep a 3-line clamp on the first sentence as a safety net for very long sentences.
- **D-07:** Card top-right shows the strength word plus the 3 dots (from `rec.strength`). Matches UI-SPEC.

**Rollout and shipping**
- **D-08:** All Phase 7 work goes on one feature branch (`phase-07-ui-rebuild`) created from `main` before the first code task. Nothing is merged to `main` page by page; production (Netlify, deploys from `main`) switches to the new look in one merge. — **Reversibility:** reversible — a single merge commit can be reverted.
- **D-09:** Build order: (1) foundation: tokens, Bricolage font, global primitives in `styles.scss`, shell (header, tab bar, account menu), favicon/index.html; (2) Approvals with `SignalDeckComponent` end to end (safety-critical, real orders); (3) Home including the deck embed; (4) remaining pages (Landing, Login, Register, Portfolio, Analytics, News, Trading, Settings, Learn, chart).
- **D-10:** Before merging, execution stops at a human checkpoint: push the branch, the user clicks through the Netlify deploy preview at phone and desktop sizes, and merges only after approving. — **Reversibility:** one-way — merging to `main` deploys to production for real users; the checkpoint is the gate.

**Verification**
- **D-11:** All existing Playwright specs (`tests/stockr-dashboard.spec.ts`, `tests/v1-uat.spec.ts`) must stay green.
- **D-12:** Add new Playwright tests for the deck flow with the API mocked via `page.route` (no real orders): progress "Signal N of M", Tell me more toggle, Approve → confirmation text → Confirm → outcome + order ID, Reject → confirm, Next signal / Finish, "Done." and Review signals, expired card, empty state, and that no order request is sent before Confirm.
- **D-13:** Add a screenshot pass: every route captured at 390px and 1440px widths, saved to a review folder (e.g. `tests/screenshots/phase-07/`, gitignored), NOT compared against baselines (no `toHaveScreenshot` failures during the rebuild).
- **D-14:** Add an automated accessibility check with `@axe-core/playwright` on every route; tests fail on `serious` or `critical` violations. This needs `@axe-core/playwright` as a **root** `package.json` devDependency (test tooling only). This is a user-approved exception to UI-SPEC Behavior Rule 5 ("no edit to root package.json"): CLAUDE.md's constraint is that the root package.json has no `build` script, which stays true. `frontend/package.json` dependencies stay unchanged.

### Claude's Discretion
- Exact easing curves and stagger for the D-02 animation (within ~250ms, reduced-motion off).
- How the deck test mocks are organized (fixtures file vs inline routes).
- Screenshot file naming and the folder layout under the review directory.

### Deferred Ideas (OUT OF SCOPE)
- Add company name, current price, confidence score and recent price history to the recommendations API so deck cards can match the mockup fully (backend .NET + Python follow-up phase).
- Confirmations for Remove from watchlist, Disconnect Robinhood and Logout (recorded in the UI-SPEC as a follow-up; adding them would change behavior).
- Baseline screenshot diffing (`toHaveScreenshot`) once the new look settles.
</user_constraints>

<phase_requirements>
## Phase Requirements

No requirement IDs are assigned to this phase (ROADMAP: `**Requirements**: TBD`). Must-haves are derived from the ROADMAP goal, UI-SPEC and CONTEXT:

| Derived ID | Must-have | Research Support |
|-----------|-----------|------------------|
| UI-A | Every one of the 11 routes + shell + chart + static assets restyled to K · Deck, one theme, tokens only (zero raw hex outside `:root` + chart palette) | Sections: Current State Inventory, Validation (audit greps) |
| UI-B | `SignalDeckComponent` hosts the moved Approvals logic; Approvals and top of Home render it identically | Architecture Patterns 1-3 |
| UI-C | Behavior unchanged: routes, services, API calls, test-facing selectors | Pitfalls 4, 5, 12; Validation (existing specs) |
| UI-D | D-12 mocked deck tests, D-13 screenshots, D-14 axe pass exist and pass | Test Tooling Findings, Validation Architecture |
| UI-E | Production build passes with the Netlify command; one-merge rollout with a human checkpoint | Build/Deploy Findings, Pitfall 9 |
</phase_requirements>

## Project Constraints (from CLAUDE.md)

- `netlify.toml` (repo root): build command MUST stay `cd frontend && npm install && npm run build -- --configuration production`; NO `base` directive; publish dir MUST stay `frontend/dist/stockr`. [VERIFIED: netlify.toml:1-3, quoted: `command = "cd frontend && npm install && npm run build -- --configuration production"`, `publish = "frontend/dist/stockr"`]
- `backend/Dockerfile` must keep `dotnet/sdk:10.0` / `dotnet/aspnet:10.0` (not touched by this phase).
- Root `package.json`: has NO `build` script, do not add one. Adding `@axe-core/playwright` as a devDependency is the user-approved D-14 exception.
- Do not edit `frontend/netlify.toml` / `frontend/vercel.json` (second Netlify-style file with `base = "."`, `NODE_VERSION = "18"`; root file is the governing one). [VERIFIED: read this session]
- Frontend-only phase: changes under `frontend/src/**`, plus test files, plus `.gitignore` (needed for D-13) and the `package.json`/lock devDependency (D-14).

## Summary

The frontend today is 7.7k lines across 11 pages, the shell, one shared chart and `styles.scss`, with heavily duplicated per-page primitives (spinner, page-wrap, card, btn-*) and 181 raw color literals under `frontend/src/app` (counts match the UI-SPEC audit table exactly, plus 2 in `home.component.ts` that the UI-SPEC missed: a dead `sentimentPalette` property). The build is a plain `@angular-devkit/build-angular:browser` build with a single `initial` bundle budget; the current production initial bundle is **714.10 kB raw / 174.57 kB transfer**, so the 500kb *warning* already fires on `main` and the 1mb *error* is the only hard limit (about 290 kB of headroom). Component SCSS is inlined into `main.js`, so it counts, but a consolidated `styles.scss` should shrink the total rather than grow it. `ng build` without `--configuration production` ignores budgets, so budget checks must use the production flag.

`@angular/animations` 17.3.12 is installed and `provideAnimations()` is already registered in `main.ts`, but no component uses `trigger()`. Recommendation: do NOT use it for D-02. Use CSS keyframes + a signal-driven `leaving` flag + a 250ms timer (0ms when `matchMedia('(prefers-reduced-motion: reduce)')` matches), and render the single front card through `*ngFor` + `trackBy` so the DOM node is recreated and the "settle" keyframe replays (an `*ngIf="x as rec"` would reuse the node and not replay it).

Test tooling was exercised end to end this session: `page.route` mocking + a seeded `stockr_token` in `localStorage` renders authenticated pages with no backend, `@axe-core/playwright@4.14.0` runs on Playwright 1.62.1, and it already flags real `color-contrast` serious violations on the old Approvals (9 nodes) and Login (1 node) pages. Two environment findings matter for planning: (1) this machine has no `dotnet` and nothing listening on 4200/5100, so the existing live specs (D-11) cannot be verified here and need the user's running backend; (2) the backend's production CORS allow-list is hardcoded, so a **Netlify deploy preview origin will be blocked from calling the API** unless the user adds it to the Render `ALLOWED_ORIGINS` env var; a preview also targets the production API (real orders). The D-10 checkpoint must account for both.

**Primary recommendation:** Build foundation tokens/primitives first with a `ng build --configuration production` gate after every task; move Approvals logic into `SignalDeckComponent` (re-homing the reject-failure error that currently writes to the page-level `analyzeError`); drive all verification from mocked-API Playwright specs run with `reducedMotion: 'reduce'`; make the D-10 checkpoint a LAN-based phone check against the local backend (safe) plus a deploy-preview check of logged-out pages, after the user whitelists the preview origin.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Design tokens, primitives, theme (one theme) | Browser / Client (global `styles.scss`) | CDN / Static (`index.html` font link, favicon, theme-color) | Pure CSS; no server involvement |
| Signal deck state (`deckIndex`, `cardState`, confirm flow) | Browser / Client (`SignalDeckComponent` signals) | API / Backend (approve/reject/list endpoints, unchanged) | UI-only state never persisted; orders are placed by the API |
| Approve / Reject / order placement | API / Backend | Browser (explicit two-step confirm) | Real market orders; frontend only gates with the confirm step |
| Auth gating of routes | Browser (`authGuard` token presence) | API (JWT validation) | Unchanged |
| Chart theming (canvas colors) | Browser (`StockChartComponent` reads tokens once) | — | lightweight-charts cannot read CSS variables |
| Font delivery | CDN (Google Fonts stylesheet link) | Browser (`font-display: swap`, system fallback) | Already used for Inter from the same host |
| Deploy preview / CORS | CDN host (Netlify) + API (Render CORS allow-list) | — | Preview origin must be allow-listed server-side |

## Standard Stack

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| Angular (core/common/router/forms) | 17.3.12 | App framework (standalone + signals) | Already installed [VERIFIED: frontend/package-lock.json `node_modules/@angular/core` version 17.3.12] |
| @angular/animations | 17.3.12 (installed, unused) | Present, `provideAnimations()` in `main.ts` | Not used for D-02; see Pattern 3 [VERIFIED: grep `trigger(` in `frontend/src` returned no matches] |
| lightweight-charts | 5.3.0 | Home price chart | Already installed; theme via `createChart` options [VERIFIED: frontend/package-lock.json] |
| Bricolage Grotesque (Google Fonts) | variable, opsz 12..96, wght 400/600/800 | Only typeface | UI-SPEC locked. URL returns HTTP 200 and per-weight `@font-face` blocks pointing at the variable woff2 [VERIFIED: curl of the exact UI-SPEC URL this session] |
| @playwright/test + playwright | 1.62.1 (lock) | E2E | Already root devDeps [VERIFIED: package-lock.json] |

### Supporting
| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| @axe-core/playwright | **4.14.0** (pin; latest is 4.14.1) | a11y scan on every route, fail on serious/critical | New root devDependency per D-14. Peer `playwright-core >= 1.0.0`; engines `node >= 22.12.0` (local Node 24.19 OK; Netlify Node 22 never installs root deps) [VERIFIED: npm view this session] |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| CSS keyframes + timer (D-02) | `@angular/animations` `trigger/transition(':leave')` | Already loaded via `provideAnimations()`, but it does not honour `prefers-reduced-motion` automatically (needs `@.disabled` wiring) and keeps the leaving node in the DOM via its own machinery; CSS is simpler to disable and to test with `reducedMotion: 'reduce'` |
| Google Fonts `<link>` | Self-hosted woff2 | UI-SPEC locks the link; self-hosting would add assets and is not required |
| `@axe-core/playwright@4.14.1` (latest) | pin `4.14.0` | 4.14.1 was published 2026-11-24 (8 days before this research) and trips the legitimacy gate's `too-new` signal; 4.14.0 (2026-10-15) has identical deps (`axe-core ~4.14.0`) |

**Installation (root, D-14):**
```bash
npm install -D --save-exact @axe-core/playwright@4.14.0
npx playwright install chromium   # Playwright 1.62.1 needs chromium_headless_shell-1234; only -1248 was present
```

**Version verification:** `npm view @axe-core/playwright version` returned `4.14.1` (latest), `npm view @axe-core/playwright@4.14.0 engines` returned `{ node: '>=22.12.0' }`; Playwright 1.62.1 confirmed via `npx playwright --version`. `@playwright/test` latest on the registry is 1.65.2 but the lockfile pins 1.62.1; do not upgrade in this phase.

## Package Legitimacy Audit

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| @axe-core/playwright | npm | 5.5 yrs (created 2021-06-02; maintainers incl. `npmdeque <axe@deque.com>`) | ~27M/wk | github.com/dequelabs/axe-core-npm | **SUS** (seam reason: `too-new`, latest release only 8 days old; package itself long established, official Deque) | User-approved by name in CONTEXT D-14. Pin the older `4.14.0`. Planner still inserts one `checkpoint:human-verify` before the install task (a one-line confirm, because the seam verdict is SUS) |

**Packages removed due to SLOP verdict:** none
**Packages flagged SUS:** `@axe-core/playwright` (see above). `postinstall`: none [VERIFIED: seam output `"postinstall": null`].
No other package is added. `frontend/package.json` dependencies stay unchanged.

## Architecture Patterns

### System Architecture Diagram

```
                       Browser (Angular 17 SPA, one theme K)
 index.html ──► Google Fonts <link> (Bricolage) + theme-color #0B3D2E + favicon.svg
     │
     ▼
 styles.scss  :root tokens ─► surface-context vars (--fg/--fg-2/--focus flip on .card / .card--deep)
     │        global primitives (.btn-*, .card, .chip, .alert, .field, .spinner, .page-wrap, .stack ...)
     ▼
 AppComponent (shell; not on "/")
   header ─ wordmark / desktop nav / search / account menu (signal mobileMenuOpen)
   <nav> bottom tab bar (<1024, authed only)
   <router-outlet> ──────────────────────────────────────────────────────────┐
   footer                                                                     │
                                                                              ▼
   ┌──────────────── /approvals ───────────────┐      ┌───────────── /home ─────────────┐
   │ ApprovalsComponent                         │      │ HomeComponent                    │
   │  page header, Analyze bar (analyzing,      │      │  getRecommendations() (existing) │
   │  analyzeError, lastRunAt, triggerAnalysis) │      │   └─ once: showDeck = any non-   │
   │  @ViewChild(SignalDeckComponent)           │      │      expired rec                 │
   │     └─ after analyze OK → deck.load...()   │      │  <app-signal-deck *ngIf=showDeck>│
   │  <app-signal-deck/>                        │      │  then KPI row, metrics, brief,   │
   └───────────────┬────────────────────────────┘      │  chart, watchlist, latest news   │
                   │                                    └───────────────┬─────────────────┘
                   └──────────────┬─────────────────────────────────────┘
                                  ▼
                     SignalDeckComponent (shared, OnPush)
          recommendations / loading / loadError / cardState(Map) / deckIndex / leaving / actionError
          idle ─► Approve|Reject (startConfirm) ─► Confirm (confirmAction) ─► submitting ─► outcome
          Next signal|Finish ─(250ms leave anim, 0 if reduced motion)─► deckIndex++ ─► Done. / Review signals
                                  │
                                  ▼ RecommendationsService (unchanged)
       GET  {apiUrl}/api/recommendations          POST .../api/recommendations/analyze
       POST {apiUrl}/api/recommendations/{id}/approve | /reject        (market-summary on Home)
                                  │
                                  ▼ apiUrl = http://localhost:5100 on localhost, else Render production

 Tests (root, Playwright, chromium): page.route mocks ──► deck specs (D-12), screenshots (D-13), axe (D-14)
```

### Recommended Project Structure
```
frontend/src/
├── index.html                       # Bricolage link, theme-color #0B3D2E (no theme script)
├── styles.scss                      # :root tokens + ALL shared primitives + global reduced-motion block
├── assets/favicon.svg               # K favicon
└── app/
    ├── app.component.{ts,html,scss} # shell: header, tab bar, account menu, footer
    ├── shared/
    │   ├── signal-deck/             # NEW: signal-deck.component.{ts,html,scss}
    │   └── stock-chart/             # restyled; token reader + palette array
    └── pages/*/                     # layout-only SCSS (no duplicated primitives)
tests/
├── helpers/mock-api.ts              # NEW shared route mocks + fixtures (not a *.spec.ts, never run directly)
├── signal-deck.spec.ts              # NEW D-12
├── screens.spec.ts                  # NEW D-13 (screenshots)
├── a11y.spec.ts                     # NEW D-14
└── screenshots/phase-07/            # gitignored output
```

### Pattern 1: SignalDeckComponent split of ApprovalsComponent (verbatim move)

**What moves (verbatim) into the deck:** `recommendations`, `loading`, `loadError`, `cardState`, `ngOnInit`/`ngOnDestroy` + `destroy$`, `loadRecommendations`, `toggleExpand`, `startConfirm`, `cancelConfirm`, `confirmAction`, `getAge`, `getTimeRemaining`, `isExpired`, `getCardState`, `getConfirmText`, `formatSignalValue`. [VERIFIED: read approvals.component.ts in full]
**What stays in `ApprovalsComponent`:** `analyzing`, `analyzeError`, `lastRunAt`, `triggerAnalysis`, `getLastRunLabel`, the page header and Analyze bar.

**Wiring:**
- Selector `app-signal-deck`, standalone, `ChangeDetectionStrategy.OnPush`, `imports: [CommonModule]` (codebase uses `*ngIf/*ngFor`; keep for consistency).
- Approvals template: `<app-signal-deck />`; class gets `@ViewChild(SignalDeckComponent) private deck?: SignalDeckComponent;` and `triggerAnalysis().next` replaces `this.loadRecommendations()` with `this.deck?.loadRecommendations()`. (`@ViewChild` is used elsewhere in the codebase; signal `viewChild()` is available in 17.2+ but not needed.) The deck is always rendered (it owns its own empty/loading/error states), so no `*ngIf` timing issue with the query.
- One optional `@Input() showApprovalsLink = false;` so the Home embed renders the `.btn-link` "Go to Approvals" (routerLink `/approvals`) on the eyebrow row; the deck then imports `RouterLink`. Home passes `true`, Approvals passes nothing.
- `deckIndex = signal(0)`; `loadRecommendations().next` additionally calls `this.deckIndex.set(0)` (UI-SPEC: a reload resets it to 0). `cardState` preservation by id (`existing ?? {...}`) stays verbatim.
- **Re-home the reject-failure message.** Today `confirmAction` reject error does `this.analyzeError.set('Rejection failed. Please try again.')` (approvals.component.ts, reject branch of `confirmAction`). `analyzeError` stays in the page, so the deck needs its own `actionError = signal<string | null>(null)` rendered as `.alert--error role="alert"` with the identical text, otherwise a failed reject silently shows nothing. Keep the text verbatim.
- Current card = `recommendations()[deckIndex()]`. Done state = `deckIndex() >= recommendations().length` and length > 0. Eyebrow N = `Math.min(deckIndex()+1, M)`.
- Pitch (D-06): `firstSentence(text)`: `const m = text.trim().match(/^[\s\S]*?[.!?](?=\s)/); return m ? m[0] : text.trim();` then CSS 3-line clamp (`display:-webkit-box; -webkit-box-orient:vertical; -webkit-line-clamp:3; overflow:hidden`). Decimals like `61.2` are safe (`.` not followed by whitespace); abbreviations such as `U.S. markets` will split early, an accepted limitation of the D-06 rule. Keep `.card-reasoning` on the pitch. The expanded block must ADD the full reasoning (UI-SPEC's expanded block does not list it; D-06 requires it): render it only when `rec.reasoning.trim() !== pitch` to avoid showing the same sentence twice.
- Round buttons keep `class="btn-approve"` / `btn-reject`, existing `[attr.aria-label]`, and a visually hidden `<span class="sr-only">Approve</span>` so Playwright `button:has-text("Approve")` still matches (UI-SPEC rule 2).

### Pattern 2: Home embed (evaluate once, no service change)
`HomeComponent` already calls `recommendationsService.getRecommendations()` once in `ngOnInit` (the 15s `interval` only refreshes prices) [VERIFIED: home.component.ts ngOnInit]. Add `readonly showDeck = signal(false)` and in that existing `next` handler: `this.showDeck.set(recs.some(r => new Date(r.expiresAt) > new Date()))`. Render `<app-signal-deck *ngIf="showDeck()" [showApprovalsLink]="true" />` directly under the page header. Because it is set once, outcome panels and "Done." persist after the last approval (UI-SPEC).
Cost: the deck performs its own `GET /api/recommendations`, so Home issues two identical GETs. Services in `core/` must not change (Rule 1) so accept the duplicate (cheap, idempotent). Do not add an `@Input` that skips the fetch (would violate the "verbatim" move).
Also delete the dead `sentimentPalette` property in `home.component.ts` (only its declaration references it; it holds `'#bfbfbf'`, `'#ff6a8a'` and trips the raw-hex audit). [VERIFIED: grep shows no template/other usage]

### Pattern 3: D-02 advance animation without @angular/animations
```ts
// signal-deck.component.ts (sketch; names are the planner's call)
readonly leaving = signal(false);
private advanceTimer?: ReturnType<typeof setTimeout>;

advance(): void {                       // bound to "Next signal" / "Finish"
  if (this.leaving()) return;           // ignore double-press during the 250ms window
  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  if (reduced) { this.deckIndex.update(i => i + 1); return; }
  this.leaving.set(true);
  this.advanceTimer = setTimeout(() => {
    this.deckIndex.update(i => i + 1);
    this.leaving.set(false);
  }, 250);
}
ngOnDestroy(): void { clearTimeout(this.advanceTimer); /* + existing destroy$ */ }
```
```html
<!-- one-element array + trackBy => node is recreated per card, so the enter keyframe replays -->
<article *ngFor="let rec of currentCard(); trackBy: trackById"
         class="card deck-card stack" [class.deck-card--leaving]="leaving()" ...>
```
```scss
.deck-card { animation: deckSettle .25s ease-out both; }                 // new node plays this
.deck-card--leaving { animation: deckLeave .25s ease-in forwards; pointer-events: none; }
@keyframes deckLeave  { to { transform: translateX(48px) rotate(6deg); opacity: 0; } }
@keyframes deckSettle { from { transform: translateY(14px) rotate(2deg) scale(.97); opacity: .6; } }
@media (prefers-reduced-motion: reduce) { .deck-card, .deck-card--leaving { animation: none; } }
```
`currentCard()` is a `computed` returning `[recommendations()[deckIndex()]]` (or `[]`). Disable the action buttons while `leaving()`. Use the JS `matchMedia` check, not `animationend`, because `animation: none` never fires `animationend`.

### Pattern 4: Chart theming (lightweight-charts 5.3.0)
`createChart` options accept hex/rgb strings only (not `var()`). Read tokens once in `ngAfterViewInit`/`initChart`: `const css = getComputedStyle(document.documentElement); const v = (n: string) => css.getPropertyValue(n).trim();` (the `.trim()` is required: custom-property values keep leading whitespace). Replace `#0d1117/#8b949e/#1c2128/#444c56` (current `initChart`) with `v('--card')`, `v('--ink-secondary')`, `v('--cream-200')`, `v('--ink-muted')`. Keep the 8-value palette array as the single permitted literal list (UI-SPEC). Option `layout.attributionLogo` exists in 5.3 typings (TradingView attribution): leave at its default. Chart height is hard-coded `height: 320` and the `ResizeObserver` only updates width; UI-SPEC wants 360/280, so set the container height in CSS and either enable `autoSize: true` (typings: when set, `width`/`height` are ignored) or have the observer call `applyOptions({ width: el.clientWidth, height: el.clientHeight })`. [VERIFIED: node_modules/lightweight-charts/dist/typings.d.ts lines 938-948 `autoSize`, line 3186 `attributionLogo`]

### Anti-Patterns to Avoid
- **Leaving per-page copies of primitives.** Angular's default emulated encapsulation compiles component rules to `.cls[_ngcontent-x]`, which out-specifies the global `.cls`; any leftover `.btn-primary`/`.card`/`.spinner` in a page SCSS silently overrides the new global primitive. Delete them (UI-SPEC Rule 7), keep only layout rules.
- **`*ngIf="current() as rec"` for the front card** (node reused, enter animation does not replay).
- **Keeping the global `button, a { min-height:44px; min-width:44px }` rule** in `styles.scss` [VERIFIED: read styles.scss]. It forces 44px on every inline link and footer anchor, contradicting UI-SPEC ("inline text links exempt"). Scope the 44px floor to the control classes instead.
- **A blanket reduced-motion rule that kills the spinner.** UI-SPEC keeps `.spinner` animating; use `*:not(.spinner)` or re-declare the spinner animation after the block. Prefer `animation-duration: .001ms` + `iteration-count: 1` over `animation: none` for generic elements.
- **`overflow-x: hidden` on the `.stack` wrapper.** It makes the wrapper a scroll container and breaks the sticky phone action row. Use `overflow-x: clip` (UI-SPEC) which does not create a scroll container. [ASSUMED: browser support Chrome 90 / Firefox 81 / Safari 16]

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Contrast / label / name / role checks | A custom contrast script or manual ARIA lint | `@axe-core/playwright` (`AxeBuilder`) | Covers WCAG rules, per-node reports, tag filtering |
| Backend stubbing for tests | A mock HTTP server or a test-only app mode | `page.route` + `route.fulfill({ json })` | Zero app changes; request counting proves "no order before Confirm" |
| Slide/stack animation | A JS animation loop or an animation library | CSS keyframes + one timer | 250ms, trivially disabled for reduced motion |
| Swipe handling | (not allowed, D-01) | — | Buttons only |
| Keyboard shortcuts | (not allowed, D-03) | — | Real buttons only |
| Icons | An icon package | Inline SVG with the exact paths in UI-SPEC | No new dependency |
| Sentence splitting | `Intl.Segmenter` or NLP | The D-06 regex rule | D-06 defines the exact rule; a smarter splitter would diverge from the decision |
| Tabular figures | JS number padding | `font-variant-numeric: tabular-nums` | Verified supported by Bricolage (see Pitfall 8) |

**Key insight:** this phase adds no runtime dependency. Everything is CSS, markup, one component, and test tooling.

## Common Pitfalls

### Pitfall 1: Netlify deploy previews cannot call the API (CORS) and hit production data
**What goes wrong:** D-10 asks the user to click through a Netlify deploy preview. `APP_CONFIG` resolves `apiUrl` to `https://stockr-sc3a.onrender.com` for any non-localhost/non-LAN hostname [VERIFIED: app.config.ts:11-22 `const productionApiUrl = 'https://stockr-sc3a.onrender.com';` and the `hostname !== 'localhost'` branch]. The backend's production CORS policy is a hardcoded allow-list [VERIFIED: Program.cs:161-163 quoted: `"https://stockr.trade"`, `"https://www.stockr.trade"`, `"https://gilded-druid-af962c.netlify.app"`], extended only by `FRONTEND_URL` and a comma-separated `ALLOWED_ORIGINS` env var. A preview origin is not on it, so login and every API call fail in the browser. If the user does allow-list it, the preview then talks to the **production** API and a Confirm click places a **real** order.
**How to avoid:** make the checkpoint instructions explicit: (a) for authenticated screens, review on the phone over the LAN against the local backend: `cd frontend && npm start -- --configuration network` (angular.json `serve.configurations.network` = host `0.0.0.0`, port 4200; `app.config.ts` auto-targets `http://<lan-ip>:5100`; the Development CORS policy allows `http://192.168.*` and `http://10.*` [VERIFIED: Program.cs:138-153 via read]); (b) use the deploy preview for logged-out pages (landing, login, register) and visual/build sanity; (c) only if the user wants authenticated previews: add the exact preview origin to Render `ALLOWED_ORIGINS` and tell them not to press Confirm on a real signal. These are user actions outside the repo.
**Warning signs:** login on the preview shows a network/CORS error in the console.

### Pitfall 2: Deploy previews may not be enabled at all (unknown)
No Netlify status/check or bot comment exists on merged PR #34 (`gh pr view 34 --json statusCheckRollup,comments` returned empty arrays). That is an absence, not proof [ASSUMED]. The user must verify in Netlify: Site configuration > Build & deploy > Continuous deployment > Branches and deploy previews (enable Deploy Previews for PRs or Branch deploys for `phase-07-ui-rebuild`). The preview hostname patterns (`deploy-preview-<N>--<site>.netlify.app`, `<branch>--<site>.netlify.app`) and the site name `gilded-druid-af962c` (inferred from the CORS list) are [ASSUMED]. Fallback that needs no Netlify setup: Pitfall 1 option (a).

### Pitfall 3: Budget gate only exists in the production configuration
`ng build` (no flag) printed no budget warning and exits 0; `ng build --configuration production` printed `Warning: bundle initial exceeded maximum budget. Budget 500.00 kB was not met by 214.10 kB with a total of 714.10 kB.` and exits 0 [VERIFIED: ran both this session]. angular.json defines only `{ "type": "initial", "maximumWarning": "500kb", "maximumError": "1mb" }` [VERIFIED: angular.json:27-31]; there is no `anyComponentStyle` budget. Failure = a line starting `Error:` about the budget (initial total > 1mb) or any non-zero exit. A pre-existing warning is NOT a regression; compare the `Initial total` number against 714.10 kB baseline and flag growth above roughly +100 kB. Netlify uses `npm install` with `NPM_FLAGS=--legacy-peer-deps`; GitHub CI (`.github/workflows/ci.yml`, PR to `main`) runs `npm ci` + the production build on Node 20, so the lockfile must stay consistent (frontend lock is untouched by this phase).

### Pitfall 4: Behavior-bound selectors in the existing specs
The existing specs select on: `input`, `button[type="submit"]`, `button:has-text("Login"/"Sign")`, `h1:has-text("Portfolio"/"Analytics"/"News")`, `h2:has-text("Holdings")`, text `Loading portfolio`/`No positions`/`.account-summary`/`Failed`/`Loading analytics`/`Trade History`/`Portfolio Allocation`/`No trade history`, `text=NVDA`, `.dashboard, .watchlist, [class*="dash"]`, `nav >> text=Approvals`, `[class*="card"]`/`.card`, `button:has-text("Analyze")`, `button:has-text("Approve")`, `button:has-text("Confirm")`, `[class*="expired"]`, `text=Expired`, and `toHaveTitle(/stockr/i)` on `/` [VERIFIED: read both spec files]. `text=Buy/Hold/Sell` inside the first card also must keep matching (Playwright `text=` is case-insensitive over textContent, so CSS uppercase is fine). Keep `<title>STOCKR — Sentiment Intelligence</title>`.

### Pitfall 5: Focus is lost when the focused control is removed
"Next signal", "Confirm", and "Go Back" are destroyed when the state changes. Without explicit focus handling keyboard/screen-reader users land on `<body>`. Move focus to the new card heading (`h2` with `tabindex="-1"`) after advancing and to **Confirm** when the confirmation panel opens (UI-SPEC requires the latter). Do it with a `@ViewChild` setter or `queueMicrotask(() => el.focus())`; native `autofocus` on dynamically inserted nodes is unreliable.

### Pitfall 6: Phone sticky action row vs raised center tab and iOS safe area
Numbers from UI-SPEC: tab bar 64px + inset, center tab lifted 16px so its top is 80px above the viewport bottom; the sticky row is `bottom: calc(64px + 24px + env(safe-area-inset-bottom))`, so its lower edge is 88px up: about 8px clearance only. Check at 360x640 and 390x844 with a card taller than the viewport. `env(safe-area-inset-bottom)` is `0` when the viewport has no occupying features [CITED: developer.mozilla.org/en-US/docs/Web/CSS/env]; the current `index.html` viewport meta has no `viewport-fit=cover`, and UI-SPEC says keep the viewport tag, so on iOS Safari the value stays 0 and `max(env(...), 8px)` yields 8px [ASSUMED: iOS behavior]. Do not add `viewport-fit=cover` unless the user wants a standalone PWA look (Open Question 2). Sticky only works if no ancestor between the row and the page is a scroll container (see Anti-Patterns) and the row's parent spans the whole card height.

### Pitfall 7: axe false positives and structural violations
- **Mid-animation contrast.** `fadeInUp` (opacity from 0) and the deck keyframes make `color-contrast` read blended colors. Run axe and screenshots in a context with `reducedMotion: 'reduce'`, and wait for fonts.
- **`scrollable-region-focusable` (serious).** Any `overflow:auto` region without focusable content: the data-table wrapper (`overflow-x:auto`), the tally list (`max-height:360px; overflow-y:auto`), the expanded deck card (`overflow-y:auto`), `.chat-messages`. Give each `tabindex="0"`, `role="region"` and an `aria-label` (additive attributes, allowed by Rule 4).
- **`aria-labelledby` beats `aria-label`.** The deck card keeps `aria-label="Expired recommendation"` but also gets `aria-labelledby`, so the label is ignored; harmless for the tests (none select it) but do not rely on it for assistive output.
- **Cards that contain links** (`.article-card` with `tabindex="0"`) must not get `role="button"` (axe `nested-interactive`).
- Pseudo-element stack layers and `backdrop-filter` headers make axe return `incomplete`, not violations. The fail criterion is violations with impact `serious`/`critical` only.
- Observed baseline on the OLD UI (mocked, 1280 default viewport): Approvals `color-contrast:serious` x9 nodes, Login `color-contrast:serious` x1, Landing and Home 0. [VERIFIED: spike run this session]

### Pitfall 8: Fonts
- The UI-SPEC URL is valid (HTTP 200) and delivers one variable file with `opsz` (the 400 and 600 `@font-face` blocks share the same woff2 URL per subset) [VERIFIED: curl].
- `font-variant-numeric: tabular-nums` works with Bricolage Grotesque: in Chromium, ten `1`s measured 84.97px vs ten `0`s 158.70px with default figures, and 149.53px for both with `tabular-nums` at weight 800 (143.28px for both at weight 400). [VERIFIED: playwright measurement this session]
- Only the font files for the characters actually used load (subset `unicode-range`); in an offline CI or sandbox the fallback stack renders, so screenshot/axe runs need network or will show `system-ui`.
- Hero text (112px ticker) shifting on swap is a UI-SPEC backstop item: check CLS at 1440 and 390; keep `<link rel="preconnect">` tags (already present for Inter) when swapping the stylesheet URL.

### Pitfall 9: Existing live specs cannot be verified on this machine
`tests/v1-uat.spec.ts` and `tests/stockr-dashboard.spec.ts` log in against the real API at `http://localhost:5100` (users `jmrles` with password `admin123` in one file and `123` in the other) and hit API endpoints directly. This machine has no `dotnet` on PATH and nothing listens on 4200/5100 [VERIFIED: probes this session]. D-11 therefore needs the user's environment (backend + `ng serve`). Plan it as a user-run gate; automated tasks should rely on the new mocked specs.

### Pitfall 10: Playwright route matching
- Handlers run in reverse registration order; register the catch-all FIRST and specific routes after [VERIFIED: playwright-core types.d.ts:22413 "they run in the order opposite to their registration"].
- Glob must match the whole URL (`**/api/recommendations` does NOT match `/analyze`, `/{id}/approve` or `market-summary`; give each its own route) [CITED: playwright.dev/docs/network]. `?` in a glob is a literal `?`; for URLs with query strings use a regex such as `/\/api\/news(\?|$)/` or a trailing `**`.
- A blanket `[]` response breaks object endpoints (`/api/robinhood/portfolio` expects an object; `/api/prices/batch` expects `{ results: {...} }`); give every endpoint a realistic fixture.
- Safety net: the catch-all should record and **abort every non-GET** that no specific route handles, and each spec should assert that list is empty, so a mocked test can never reach a real order endpoint.

### Pitfall 11: Repo hygiene for test output
Root `.gitignore` has no entry for `test-results/`, `playwright-report/` or `tests/screenshots/` [VERIFIED: read .gitignore]. `screenshot: 'only-on-failure'` already writes `test-results/` on failures. Add all three (this is the only non-`frontend/src` edit besides the D-14 devDependency and the optional `webServer`).

### Pitfall 12: A second place that writes theme-ish leftovers
`.theme-toggle` / `.mobile-theme` blocks still exist in `app.component.scss:220,349` and `landing.component.scss:104` though no `ThemeService` exists; delete them with the shell/landing rewrite. `--color-accent` (with `#00e5ff` fallback) is used in `home.component.scss:4,17`.

## Current State Inventory (what the rebuild touches)

| File | Lines | Raw color literals (grep) | Notes |
|------|-------|---------------------------|-------|
| `frontend/src/styles.scss` | 206 | 28 | Legacy tokens (`--bg`, `--surface`, gradients...), `gradientFlow/Shift`, `dotPulse`, `.gradient-text`, `.btn-primary/secondary/ghost`, `.card`, global `button,a {min-height}` |
| `frontend/src/index.html` | 20 | 1 | Inter link; `theme-color #232f3e` |
| `frontend/src/assets/favicon.svg` | 18 | 4 | neon gradient tile |
| `app/app.component.{ts,html,scss}` | 105/124/477 | 39 | utility bar, hamburger, mobile overlay, 4-col footer, dead theme CSS; `links()` order and `Settings` entry change |
| `pages/landing` (html/scss/ts) | 181/767/14 | 45 + 2 (gradient `<stop>`) | full rewrite to LandDeck structure |
| `pages/login`, `pages/register` | 67/162, 60/92 | 7+2, 1 | split screen -> stacked cream card |
| `pages/home` | 151/603/338 | 19 + 2 in `.ts` | needs `.dashboard` root class, deck embed, latest-news block, modal a11y; delete dead `sentimentPalette` |
| `pages/approvals` | 218/457/212 | 11 | becomes thin host of the deck |
| `pages/analytics` / `news` / `trading` / `portfolio` / `settings` / `learn` | 56/221, 97/393, 96/297, 106/282, 108/304, 26/114 | 1 / 1 (svg stroke `#e5534b`) / 11 / 6 / 9 / 0 | restyle + additive empty-state/alert lines |
| `shared/stock-chart` (html/scss/ts) | 40/130/224 | 15 + 10 in `.ts` | token reader + palette array |
| NEW `shared/signal-deck/` | — | — | component, template, SCSS |

Baseline audit counts on `main` (all must reach 0 except the noted exceptions): raw color literals under `frontend/src/app`: **181**; legacy token references (`var(--bg…)` etc.): **276**; gradient/`dotPulse`/Inter references: **72**; `font-weight` 500/700/900: **47**; `font-size` under 14px declarations: **74** (one allowed exception: 12px tab-bar labels); `class="gradient-text"` in templates: **7**. [VERIFIED: grep runs this session]

## Code Examples

### Index.html font swap
```html
<!-- Source: UI-SPEC "Design System > Fonts"; URL verified HTTP 200 -->
<link rel="preconnect" href="https://fonts.googleapis.com" />
<link rel="preconnect" href="https://fonts.gstatic.com" crossorigin />
<link href="https://fonts.googleapis.com/css2?family=Bricolage+Grotesque:opsz,wght@12..96,400;12..96,600;12..96,800&display=swap" rel="stylesheet" />
<meta name="theme-color" content="#0B3D2E" />
```

### Shared mock helper (pattern verified by a spike this session)
```ts
// tests/helpers/mock-api.ts
import { Page, Route } from '@playwright/test';

export const API_ALL = '**/localhost:5100/**';
export interface MockState { orderPosts: string[]; rejectPosts: string[]; unexpected: string[]; }

export async function seedAuth(page: Page) {            // authGuard only checks token presence
  await page.addInitScript(() => localStorage.setItem('stockr_token', 'test.jwt.token'));
}

export async function mockApi(page: Page, opts: { recs: unknown[] | (() => unknown[]); approve?: (r: Route) => void } ): Promise<MockState> {
  const s: MockState = { orderPosts: [], rejectPosts: [], unexpected: [] };
  // 1) catch-all FIRST: GET -> realistic empty-ish fixture by path, anything else -> record + abort
  await page.route(API_ALL, route => {
    const req = route.request();
    if (req.method() !== 'GET') { s.unexpected.push(`${req.method()} ${req.url()}`); return route.abort(); }
    return route.fulfill({ json: defaultFixtureFor(new URL(req.url()).pathname) });
  });
  // 2) specific routes AFTER (last registered wins)
  await page.route('**/api/recommendations', r => r.fulfill({ json: typeof opts.recs === 'function' ? opts.recs() : opts.recs }));
  await page.route('**/api/recommendations/analyze', r => r.fulfill({ status: 202, json: { count: 1 } }));
  await page.route('**/api/recommendations/*/approve', r => opts.approve ? opts.approve(r) : (s.orderPosts.push(r.request().url()), r.fulfill({ json: { orderId: 'ord-123' } })));
  await page.route('**/api/recommendations/*/reject', r => { s.rejectPosts.push(r.request().url()); return r.fulfill({ status: 200, body: '' }); });
  return s;
}
// defaultFixtureFor(): switch on pathname -> { totalValue,buyingPower,dayChange,dayChangePercent } for
// /api/robinhood/portfolio, [] for positions/orders/history/watchlist/agent/suggestions, { status:'ok',count:0,articles:[] }
// for /api/news*, { results:{} } for /api/prices/batch, { connected:false } for /api/robinhood/auth/status, etc.
```
Exact request paths from the services [VERIFIED: grep of `frontend/src/app/core`]: `/api/recommendations` (GET), `/api/recommendations/analyze` (POST), `/api/recommendations/{id}/approve|reject` (POST), `/api/recommendations/market-summary` (GET), `/api/watchlist` (GET/POST), `/api/watchlist/{symbol}` (DELETE), `/api/stock/multiple?symbols=` and `/api/stock/{symbol}`, `/api/news?limit=` and `/api/news/portfolio?symbols=&limit=`, `/api/robinhood/portfolio|positions|orders|history|auth/status` (GET), `/api/robinhood/auth/login|mfa` (POST), `/api/robinhood/auth/disconnect` (DELETE), `/api/dev/sync/status`, `/api/dev/request-sync`, `/api/agent/suggestions` (GET), `/api/agent/chat`, `/api/agent/execute-trade` (POST), `/api/prices/batch?symbols=&period=` returning `{ results: Record<string, PriceHistory> }`, `/api/prices/{symbol}/history`, `/api/auth/login|register`. Response shapes: `RecommendationResponse`, `ApproveResponse { orderId: string | null; idempotent?: boolean }`, `RobinhoodPortfolio { totalValue, buyingPower, dayChange, dayChangePercent }`, `RobinhoodPosition { symbol, quantity, averageCost, currentPrice, totalValue, pnL, pnLPercent, dayChange, dayChangePercent }`, `RobinhoodOrder { id, symbol, side, quantity, type, price, status, createdAt }`, `RobinhoodTrade { symbol, side, quantity, price, total, date }`, `NewsResponse { status, count, articles[{ title, summary, source, timestamp, url, scraped_at, relevant_symbols? }] }`, `StockPrice { symbol, currentPrice, openPrice, highPrice, lowPrice, previousClose, volume, timestamp }`.

Storage key for auth is `stockr_token` [VERIFIED: auth.service.ts:33 `private readonly storageKey = 'stockr_token';`]. The spike confirmed a fake token renders authenticated pages.

### Deck spec skeleton (D-12) and key assertions
```ts
import { test, expect } from '@playwright/test';
import { mockApi, seedAuth } from './helpers/mock-api';
test.use({ reducedMotion: 'reduce', viewport: { width: 1280, height: 900 } });

test('no order request before Confirm; one after', async ({ page }) => {
  await seedAuth(page);
  const s = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');
  await expect(page.getByText('Signal 1 of 3')).toBeVisible();
  await page.locator('button:has-text("Approve")').first().click();
  await expect(page.getByText('You are about to place a market buy order for NVDA. Confirm?')).toBeVisible();
  expect(s.orderPosts).toHaveLength(0);                       // gate before Confirm
  await page.locator('button:has-text("Confirm")').click();
  await expect(page.getByText('ID: ord-123')).toBeVisible();
  expect(s.orderPosts).toHaveLength(1);
  expect(s.unexpected).toEqual([]);
});
```
Test inventory to cover (each maps to a D-12 clause): progress text advances after Next signal; last card button reads `Finish`; "Done." + "Review signals" resets to "Signal 1 of N"; Tell me more toggles `aria-expanded` and label "Show less" and reveals `RSI`; Reject then Go Back sends nothing, Reject then Confirm posts once to `/reject` and shows "Rejected"; order error (approve fulfilled `status: 500, json: { error: 'Insufficient buying power' }`) shows the verbatim text and the Approve button returns; expired rec (mock `expiresAt` in the past; the real GET never returns these) shows "Expired", no Approve button, a Next signal button; `[]` shows "No pending recommendations"; GET 500 shows "Failed to load recommendations. Please refresh the page."; Analyze Now then GET returns a different list (counter in the handler) and the eyebrow resets to "Signal 1 of N"; D-06 pitch equals the first sentence and the full reasoning appears only after Tell me more; pressing `ArrowRight`/`Enter` with nothing focused changes nothing and sends nothing (D-01/D-03); Home with one pending shows the deck above `.kpi-card`, Home with `[]` has no `app-signal-deck` and `.kpi-card` first. One extra test with `test.use({ reducedMotion: 'no-preference' })` clicks Next signal and relies on `expect(...).toHaveText` auto-retry to prove the 250ms path completes.

### Screenshot and axe loops (D-13, D-14)
```ts
// tests/screens.spec.ts (axe spec is the same loop with AxeBuilder)
const AUTHED = ['home','approvals','analytics','news','trading','portfolio','settings','learn'];
const PUBLIC = ['', 'login', 'register'];                      // no token, noAuthGuard routes
for (const width of [390, 1440]) for (const r of [...PUBLIC, ...AUTHED]) {
  test(`shot /${r} @${width}`, async ({ page }) => {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    if (AUTHED.includes(r)) await seedAuth(page);
    await mockApi(page, { recs: THREE_RECS });
    await page.goto('/' + r);
    await page.waitForLoadState('networkidle');
    await page.evaluate(() => document.fonts.ready);
    await page.screenshot({ path: `tests/screenshots/phase-07/${r || 'landing'}-${width}.png`, fullPage: true });
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
    expect(overflow).toBeLessThanOrEqual(0);                    // no horizontal scroll (stack layers)
  });
}
```
```ts
// a11y
import AxeBuilder from '@axe-core/playwright';
const res = await new AxeBuilder({ page }).withTags(['wcag2a','wcag2aa','wcag21a','wcag21aa']).analyze();
const bad = res.violations.filter(v => v.impact === 'serious' || v.impact === 'critical');
expect(bad.map(v => `${v.id}:${v.nodes.length}`)).toEqual([]);
```
`import AxeBuilder from '@axe-core/playwright'` (default export) works under Playwright's TS transform with no root tsconfig [VERIFIED: spike]. `withTags` is documented [CITED: playwright.dev/docs/accessibility-testing]. Also scan the interactive overlay states: account menu open, Configure Watchlist modal open, deck expanded, deck confirming, deck Done. Use `test.use({ reducedMotion: 'reduce' })`. `/settings` renders the Dev card only in `isDevMode`; fine either way.

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| Inter, 8px radii, cyan/green gradients, light theme | Bricolage Grotesque, 24/32px radii, forest green + cream + butter yellow, one theme | This phase | Every SCSS file |
| Per-page duplicated primitives | One global primitive layer in `styles.scss` | This phase | Big net SCSS reduction (components inline into the 714 kB bundle) |
| Accordion cards in a scroll list | One-card deck with explicit Next signal | This phase | New `SignalDeckComponent` |
| Hamburger + slide-in menu | Bottom tab bar + account popover | This phase | Shell rewrite |

**Deprecated/outdated in this repo:** `.gradient-text`, `gradientFlow/Shift`, `dotPulse`, `--color-accent` fallback, `sentimentPalette`, `.theme-toggle`/`.mobile-theme` CSS, the `--accent` meaning (cyan link color becomes butter-yellow action color: audit every `var(--accent)` use).

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | Netlify site name is `gilded-druid-af962c` and preview/branch hostnames follow `deploy-preview-N--site` / `branch--site` | Pitfall 1-2 | User allow-lists the wrong origin; previews still blocked |
| A2 | Deploy previews / branch deploys may not be enabled (no Netlify check seen on PR #34) | Pitfall 2 | Checkpoint plan assumes a preview exists; fallback (LAN) covers it |
| A3 | iOS Safari keeps `env(safe-area-inset-bottom)` at 0 without `viewport-fit=cover` | Pitfall 6 | Tab bar bottom padding differs from expectation on notched iPhones; adjust padding |
| A4 | `overflow-x: clip` is supported in target browsers (Chrome 90, Firefox 81, Safari 16) and does not create a scroll container | Anti-Patterns | Sticky action row or horizontal scroll bug on older Safari |
| A5 | Angular `1mb` budget unit and headroom of about 290 kB | Pitfall 3 | Error threshold slightly different; mitigated by checking the printed total |
| A6 | axe treats `aria-controls` pointing at a not-yet-rendered id as passing when `aria-expanded="false"` | Pitfall 7 | One extra serious violation on the deck's Tell me more button; fix by rendering the details container always (hidden) |

## Open Questions

1. **Does the user want authenticated screens reviewed on a deploy preview?**
   - Known: preview needs Render `ALLOWED_ORIGINS` change and hits production data/orders.
   - Unclear: whether previews are enabled on the Netlify site.
   - Recommendation: plan the D-10 checkpoint as (a) LAN phone check against the local backend for authed screens, (b) deploy preview for logged-out pages; the user decides on allow-listing.
2. **Add `viewport-fit=cover`?** UI-SPEC says keep the viewport tag. Recommendation: do not add; verify the tab bar visually on a real iPhone during the checkpoint.
3. **Add `webServer` to `playwright.config.ts`?** Recommendation: yes, additive and safe: `webServer: { command: 'npm --prefix frontend start', url: 'http://localhost:4200', reuseExistingServer: true, timeout: 180000 }`, so the mocked specs are self-contained. Existing live specs still need the backend on 5100 regardless. (Config is test tooling; it is not in the UI-SPEC's forbidden list.)
4. **Duplicate `GET /api/recommendations` on Home** (Pattern 2) is accepted; revisit only if a later phase adds response caching.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| Node | build, tests | yes | v24.19.0 | — (Netlify uses 22, CI uses 20) |
| npm | installs | yes | 11.17.0 | — |
| `frontend/node_modules` | build | yes (installed during research with `npm ci --legacy-peer-deps`, git-ignored) | Angular 17.3.12 | — |
| Playwright Chromium for 1.62.1 | all specs | yes after `npx playwright install chromium` (revision 1234; installed during research) | chromium_headless_shell-1234 | — |
| `@axe-core/playwright` | D-14 | no (installed `--no-save` for the spike only; `package.json` untouched) | 4.14.0 | install per Standard Stack |
| `ng serve` on :4200 | all UI specs | not running (started and stopped during research) | — | `webServer` config (Open Question 3) or start `npm --prefix frontend start` |
| .NET backend on :5100 | D-11 existing specs only | no (`dotnet` not on PATH, port closed) | — | none here; user must run it, mocked specs do not need it |
| Python / auth service | — | no | — | not needed by this phase |
| git / gh | branch, push | yes (gh 2.101.0; remote `origin` = github.com/j-mrles/STOCKR) | — | — |
| Network access to fonts.googleapis.com | screenshots, axe | yes | — | Fallback `system-ui` renders (contrast results differ slightly) |

**Missing with no fallback:** live backend for D-11 (user-run gate).
**Missing with fallback:** axe package (install in Wave 0), dev server (webServer or manual).

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | Playwright Test 1.62.1 (chromium), `@axe-core/playwright` 4.14.0; Angular Karma/Jasmine exists but there are no `.spec.ts` files in `frontend/src` [VERIFIED: glob] and is not used by this phase |
| Config file | `playwright.config.ts` (root): `testDir: './tests'`, `baseURL: 'http://localhost:4200'`, `timeout: 30000`, project `chromium`, no `webServer` today [VERIFIED: read] |
| Quick run command | `npx playwright test tests/signal-deck.spec.ts` (needs :4200 up) |
| Full suite command | `npx playwright test tests/signal-deck.spec.ts tests/screens.spec.ts tests/a11y.spec.ts` (mocked, no backend) plus, in the user's env, `npx playwright test tests/stockr-dashboard.spec.ts tests/v1-uat.spec.ts` |

### Phase Requirements to Test Map
| Req | Behavior | Test Type | Automated Command | File Exists? |
|-----|----------|-----------|-------------------|-------------|
| UI-A | Tokens only; legacy tokens/gradients/Inter gone; weights 400/600/800; no sub-14px | static audit | audit greps below (expect zero lines) | Wave 0 (commands only) |
| UI-A | All 11 routes render at 390 and 1440 with no horizontal overflow | e2e (mocked) | `npx playwright test tests/screens.spec.ts` | Wave 0 |
| UI-B/C | Deck flow, no order before Confirm, expired/empty/error/done, D-06 pitch, no shortcuts | e2e (mocked) | `npx playwright test tests/signal-deck.spec.ts` | Wave 0 |
| UI-C | Existing selectors/specs still pass | e2e (live backend) | `npx playwright test tests/stockr-dashboard.spec.ts tests/v1-uat.spec.ts` | exists, user-env only |
| UI-D | No serious/critical axe violations on 11 routes (+ overlay states) | e2e (mocked) | `npx playwright test tests/a11y.spec.ts` | Wave 0 |
| UI-E | Production build exits 0 under the Netlify command | build | `cd frontend && npm run build -- --configuration production` | exists |

### Concrete verify commands (Windows: run from Git Bash or PowerShell at repo root unless noted)

| # | Command | Pass | Failure means |
|---|---------|------|---------------|
| V1 | `cd frontend; npm run build -- --configuration production` (~13 s) | exit code 0; `Initial total` printed; a `Warning:` about 500 kB is expected (baseline 714.10 kB raw / 174.57 kB est. transfer) | Any `Error:` line, non-zero exit, TypeScript strict error (`strict`, `noPropertyAccessFromIndexSignature`, `noImplicitReturns` are on), SCSS compile error, or `Initial total` approaching 1 MB (root cause usually a re-added huge asset or data) |
| V2 | `npx playwright test tests/signal-deck.spec.ts tests/a11y.spec.ts tests/screens.spec.ts` with `ng serve` on 4200 | all pass | Any red test; a populated `unexpected` list (a non-GET reached the catch-all) is a safety failure |
| V3 | `npx playwright test tests/stockr-dashboard.spec.ts tests/v1-uat.spec.ts` (user env: backend on 5100) | no new failures vs. a pre-phase run on `main` | A selector regression (Pitfall 4). Run once on `main` first to record the baseline |
| V4 raw literals | audit command A1 below | Only the 8-value `PALETTE` array lines in `stock-chart.component.ts` (baseline today: 181 lines). `styles.scss` `:root`, `index.html` theme-color and `assets/favicon.svg` are outside `app/` and may hold hex | Any other line |
| V5 legacy tokens | A2 | no output (baseline 276) | Leftover legacy token |
| V6 gradients / Inter | A3 | no output (baseline 72); also `class="gradient-text"` in templates must be 0 (baseline 7) | Leftover gradient or Inter |
| V7 weights | A4 | no output (baseline 47) | Off-scale weight |
| V8 small text | A5 | only the tab-bar label rule at 12px (baseline 74) | Text under 14px elsewhere |
| V9 theme leftovers | A6 | no output (baseline 4) | Dead theme code or `sentimentPalette` |
| V10 overflow | in `screens.spec.ts` (see example): `scrollWidth - innerWidth <= 0` at 390 and 1440 (add 360, 768, 1024 to the width list for the UI-SPEC visual pass) | pass | rotated stack layers or tables leaking horizontal scroll |

Audit commands (run from `frontend/src` in Git Bash; all verified to run and produce the baselines above on `main`):
```bash
# A1 raw color literals (the (?<!&) lookbehind skips HTML entities such as &#8250;)
grep -rnP '(?<!&)#[0-9a-fA-F]{3,8}\b|\b(rgba?|hsla?)\(' app --include=*.scss --include=*.html --include=*.ts
# A2 legacy tokens
grep -rnP 'var\(--(bg|bg-alt|surface|text-primary|text-secondary|nav-bg|nav-bg-top|card-shadow|card-shadow-hover|gradient[a-z-]*|accent-green|error|success|font-family|color-accent|table-header-bg|hover-bg)\b' app styles.scss
# A3 gradients / Inter
grep -rnP '\bgradient|dotPulse|gradientFlow|gradientShift|font-family: *.?Inter' app styles.scss index.html
# A4 off-scale weights
grep -rnP 'font-weight: *(500|700|900)' app styles.scss
# A5 sub-14px font sizes
grep -rnP 'font-size: *(1[0-3]|[0-9])(\.\d+)?px' app styles.scss
# A6 theme leftovers
grep -rn "theme-toggle\|mobile-theme\|ThemeService\|sentimentPalette" app
```
Pass = empty output (A1: only the palette array lines). Note `--accent` changes meaning (cyan link color to butter-yellow action color) so it cannot be grepped to zero; review every `var(--accent)` use by hand.

### Sampling Rate
- **Per task commit:** V1 (13 s) plus the one spec file for the area touched (`signal-deck`, or `a11y`/`screens` filtered by `-g "<route>"`) plus the relevant grep (V4-V9).
- **Per wave merge:** V1 + V2 + V4-V9 together.
- **Phase gate (before the D-10 checkpoint):** V1-V10 green, V3 green in the user's environment, screenshots reviewed in `tests/screenshots/phase-07/` (22 images: 11 routes x 2 widths), then the human checkpoint.

### Wave 0 Gaps
- [ ] `npm install -D --save-exact @axe-core/playwright@4.14.0` at repo root (after the SUS confirm) and `npx playwright install chromium`
- [ ] `tests/helpers/mock-api.ts` (catch-all + specific routes + fixtures for all endpoints listed above)
- [ ] `tests/signal-deck.spec.ts`, `tests/screens.spec.ts`, `tests/a11y.spec.ts`
- [ ] `.gitignore`: add `tests/screenshots/`, `test-results/`, `playwright-report/`
- [ ] `playwright.config.ts`: optional additive `webServer` (Open Question 3)
- [ ] Record the pre-phase baseline: V1 numbers (714.10 kB) and a V3 run on `main` in the user's env
- [ ] Create branch `phase-07-ui-rebuild` from `main` before any code task (D-08). Working tree on `main` currently has only untracked `.planning/` files

## Security Domain

Security enforcement is not disabled (`.planning/config.json` does not exist, so treated as enabled).

### Applicable ASVS Categories
| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no change | `authGuard`/`noAuthGuard` and the JWT interceptor stay as-is (Rule 1) |
| V3 Session Management | no change | token in `localStorage`/`sessionStorage` key `stockr_token`; no new storage keys (no theme key) |
| V4 Access Control | no change | guards unchanged; tests must use mocked tokens, never real credentials |
| V5 Input Validation | yes (light) | Angular template auto-escaping; do not introduce `[innerHTML]` for reasoning/news text; the new "No stocks match “{query}”" row interpolates user input, keep it as `{{ }}` text |
| V6 Cryptography | no | none added |
| V12/V14 Config | yes | External links keep `target="_blank" rel="noopener"` (news cards, footer GalaxyLabs); Google Fonts host already trusted for Inter |

### Known Threat Patterns for this stack
| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Accidental real order (swipe, shortcut, double click, mis-tap) | Tampering / Elevation | D-01 / D-03 (buttons only), two-step confirm, Confirm disabled while `submitting`, `leaving` guard on advance, Approve/Reject far apart on phone (space-between) |
| Test run places a real order | Tampering | Mocked specs abort and record any non-GET not explicitly mocked; assert `unexpected` empty; never run Approve flows against the real backend or a production preview |
| Deploy preview talks to production API | Information disclosure / Tampering | Pitfall 1: LAN check for authed screens; instruct not to press Confirm on a real signal |
| Reverse tabnabbing on external links | Spoofing | `rel="noopener"` (already used; keep on new news-card links) |
| XSS via reasoning/news text | Tampering | Interpolation only, no `innerHTML`, no `bypassSecurityTrust*` |

## Sources

### Primary (HIGH confidence, verified in this session)
- Repository files read in full or in part: `07-CONTEXT.md`, `07-UI-SPEC.md`, `CLAUDE.md`, `netlify.toml`, `frontend/angular.json`, `frontend/package.json` + lock, `frontend/src/**` (shell, home, approvals, chart, services, `main.ts`, `index.html`, `styles.scss`), `playwright.config.ts`, `tests/*.spec.ts`, `.gitignore`, `.github/workflows/ci.yml`, `backend/src/Stockr.Api/Program.cs` (CORS)
- Commands run: `ng build` with and without `--configuration production`; `npm view @axe-core/playwright`; `gsd package-legitimacy check`; curl of the Google Fonts URL; Playwright spike (mock + axe + tabular-nums measurement); grep audits
- `node_modules/playwright-core/types/types.d.ts` (route ordering, `json` option), `node_modules/lightweight-charts/dist/typings.d.ts` (`autoSize`, `attributionLogo`)

### Secondary (MEDIUM confidence)
- playwright.dev/docs/network (glob must match the entire URL), playwright.dev/docs/accessibility-testing (`withTags`, `exclude`, `disableRules`), playwright.dev/docs/api/class-testoptions (`reducedMotion`, `viewport`)
- developer.mozilla.org/en-US/docs/Web/CSS/env (`safe-area-inset-bottom` is 0 without occupying features)

### Tertiary (LOW confidence / ASSUMED)
- Netlify preview/branch hostname patterns and site name; iOS `viewport-fit` behavior; `overflow: clip` support versions; axe `aria-controls` handling (see Assumptions Log)

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH, versions read from lockfiles and registry; the one new package is flagged SUS with a pin
- Architecture (deck split, Home embed, animation): HIGH for structure (read all source), MEDIUM for the exact animation feel
- Test tooling and validation commands: HIGH, each pattern executed this session (except the live specs, which cannot run here)
- Netlify/iOS items: MEDIUM/LOW, flagged as user-verify

**Research date:** 2026-12-02
**Valid until:** 2026-12-30 for repo-derived facts (until `main` changes); re-check `@axe-core/playwright` latest before install
```bash
# A1 raw color literals (the (?<!&) lookbehind skips HTML entities such as &#8250;)
grep -rnP '(?<!&)#[0-9a-fA-F]{3,8}\b|\b(rgba?|hsla?)\(' app --include=*.scss --include=*.html --include=*.ts
# A2 legacy tokens
grep -rnP 'var\(--(bg|bg-alt|surface|text-primary|text-secondary|nav-bg|nav-bg-top|card-shadow|card-shadow-hover|gradient[a-z-]*|accent-green|error|success|font-family|color-accent|table-header-bg|hover-bg)\b' app styles.scss
# A3 gradients / Inter
grep -rnP '\bgradient|dotPulse|gradientFlow|gradientShift|font-family: *.?Inter' app styles.scss index.html
# A4 off-scale weights
grep -rnP 'font-weight: *(500|700|900)' app styles.scss
# A5 sub-14px font sizes
grep -rnP 'font-size: *(1[0-3]|[0-9])(\.\d+)?px' app styles.scss
# A6 theme leftovers
grep -rn "theme-toggle\|mobile-theme\|ThemeService\|sentimentPalette" app
```