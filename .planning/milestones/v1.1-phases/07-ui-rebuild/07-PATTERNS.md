# Phase 7: UI Rebuild - Pattern Map

**Mapped:** 2026-12-02
**Files analyzed:** 40 (1 new component, 3 new test files + 1 helper, ~30 modified frontend files, 4 config files)
**Analogs found:** 40 / 40 (every analog is the file's own pre-rebuild version, or a tracked sibling)

All analog paths below were confirmed tracked with `git ls-files` (no gitignored mirrors). `.planning/` itself is not an analog source.

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|------|-----------|----------------|---------------|
| `frontend/src/app/shared/signal-deck/signal-deck.component.{ts,html,scss}` (NEW) | component | CRUD / event-driven | `frontend/src/app/pages/approvals/approvals.component.{ts,html}` | exact (verbatim move) |
| `frontend/src/app/pages/approvals/approvals.component.{ts,html,scss}` (MOD) | component (page host) | request-response | itself (strip to header + Analyze bar) | self |
| `frontend/src/app/pages/home/home.component.{ts,html,scss}` (MOD) | component (page) | request-response | itself + `approvals.component.ts` for embed | self |
| `frontend/src/styles.scss` (MOD) | config (tokens + primitives) | n/a | itself (`.btn-primary` / `.card` blocks, lines 1-206) | self |
| `frontend/src/index.html`, `frontend/src/assets/favicon.svg` (MOD) | config / asset | n/a | themselves | self |
| `frontend/src/app/app.component.{ts,html,scss}` (MOD) | component (shell) | event-driven (signals) | itself | self |
| `frontend/src/app/shared/stock-chart/stock-chart.component.{ts,html,scss}` (MOD) | component | streaming/transform | itself (`initChart`, lines 130-155) | self |
| Landing, Login, Register, Portfolio, Analytics, News, Trading, Settings, Learn pages (MOD) | component | request-response | each own file; primitives move to `styles.scss` | self |
| `tests/helpers/mock-api.ts` (NEW) | utility (test) | request-response (mock) | `tests/v1-uat.spec.ts` login helper (lines 1-20) | partial |
| `tests/signal-deck.spec.ts` (NEW) | test | request-response | `tests/v1-uat.spec.ts` | role-match |
| `tests/screens.spec.ts` (NEW) | test | batch | `tests/stockr-dashboard.spec.ts` | role-match |
| `tests/a11y.spec.ts` (NEW) | test | batch | `tests/stockr-dashboard.spec.ts` | role-match |
| `playwright.config.ts` (MOD, add `webServer`) | config | n/a | itself | self |
| `.gitignore` (MOD) | config | n/a | itself | self |
| root `package.json` (MOD, devDep only) | config | n/a | itself | self |

## Pattern Assignments

### `signal-deck.component.ts` (component, CRUD + event-driven)

**Analog:** `frontend/src/app/pages/approvals/approvals.component.ts`

**Imports and decorator** (lines 1-20), adjust relative path to `../../core/...` (same depth under `app/shared/signal-deck/`):
```typescript
import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import {
  RecommendationsService, RecommendationResponse, CardUiState, ApproveResponse
} from '../../core/recommendations/recommendations.service';

@Component({
  standalone: true,
  selector: 'app-signal-deck',
  imports: [CommonModule],
  templateUrl: './signal-deck.component.html',
  styleUrls: ['./signal-deck.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
```
Add `RouterLink` to imports only for the `showApprovalsLink` input (RESEARCH Pattern 1).

**Move verbatim** (do not alter timing, state shape or copy): `recommendations`, `loading`, `loadError`, `cardState` signals (lines 24-30 minus `analyzing/analyzeError/lastRunAt`), `ngOnInit/ngOnDestroy` (32-39), `loadRecommendations` (41-61), `toggleExpand`/`startConfirm`/`cancelConfirm` (82-101), `confirmAction` (103-157), `getAge`/`getTimeRemaining`/`isExpired`/`getCardState`/`getConfirmText` (159-195), `formatSignalValue` (208-211).

**Core state-update pattern** (copy-on-write Map, lines 82-87):
```typescript
toggleExpand(id: number): void {
  const current = this.getCardState(id);
  const newMap = new Map(this.cardState());
  newMap.set(id, { ...current, expanded: !current.expanded });
  this.cardState.set(newMap);
}
```

**Only edits to the move:**
- `loadRecommendations().next` (lines 44-54): add `this.deckIndex.set(0)`.
- Reject error branch (line 153) writes `this.analyzeError.set('Rejection failed. Please try again.')`. `analyzeError` stays on the page, so the deck gets its own `actionError = signal<string | null>(null)` with the same text, rendered `.alert--error role="alert"`.
- New signals: `deckIndex`, `leaving`, plus `advance()` timer pattern from RESEARCH Pattern 3 (250ms, 0 under `matchMedia('(prefers-reduced-motion: reduce)')`; clear the timer in `ngOnDestroy`).
- `firstSentence(text)` helper per D-06 (RESEARCH Pattern 1): `/^[\s\S]*?[.!?](?=\s)/`.

### `signal-deck.component.html` (component template)

**Analog:** `approvals.component.html` lines 48-218.

Reuse these exact class names and conditions (Behavior Rule 2: Playwright selectors):
```html
<div class="card" ... [class.expired]="isExpired(rec.expiresAt)"
     [attr.aria-label]="isExpired(rec.expiresAt) ? 'Expired recommendation' : null">
<span class="card-symbol">..</span>
<span class="verdict-badge" [attr.data-verdict]="rec.action">{{ rec.action }}</span>
<span class="strength-badge" [attr.data-strength]="rec.strength">{{ rec.strength }}</span>
<span class="card-reasoning">..</span>
<span class="risk-badge" [attr.data-risk]="rec.riskLevel">..</span>
<span class="expiry-chip" [class.expired-chip]="isExpired(rec.expiresAt)">..</span>
<span class="age-label">..</span>
```
Idle-action guard (lines 118-120), reuse verbatim; the action row sits inside it:
```html
<ng-container *ngIf="!isExpired(rec.expiresAt) && getCardState(rec.id).outcome === null && !getCardState(rec.id).submitting">
  <div class="action-row" *ngIf="getCardState(rec.id).pendingConfirm === null">
    <button class="btn-approve" (click)="startConfirm(rec.id, 'approve')"
            [attr.aria-label]="'Approve ' + rec.symbol + ' recommendation'">Approve</button>
```
Keep the visible words as `<span class="sr-only">Approve</span>` / `Reject` inside the round buttons so `button:has-text("Approve")` still matches. Confirmation block (lines 144-158), outcome (170-178), `.order-success` "Order placed" + `ID: {{ orderId }}` (181-184), `.order-error role="alert"` (187-189), signal grid of 11 `.signal-cell`s (lines 91-138) and `#noSignals` ("Signal data unavailable for this recommendation.") move verbatim.

Changes: `*ngFor="let rec of currentCard(); trackBy: trackById"` over a one-element computed array (so the settle keyframe replays), `.card-summary` becomes non-interactive (drop `role="button"`, `tabindex`, keydown handlers, chevron; "Tell me more" is the new `.btn-link` with `aria-expanded`/`aria-controls="card-details-{id}"`), loading/empty/load-error blocks from lines 31-52 become `.loading-state`/`.card.stack` empty/`.alert--error`.

### `approvals.component.ts/html` (page host, request-response)

**Analog:** itself. Keep `analyzing`, `analyzeError`, `lastRunAt`, `triggerAnalysis`, `getLastRunLabel` (lines 26-29, 63-80, 197-206). Replace `this.loadRecommendations()` in `triggerAnalysis().next` (line 72) with `this.deck?.loadRecommendations()`. Existing `@ViewChild` convention: `trading.component.ts:27` (`@ViewChild('chatContainer') chatContainer!: ElementRef;`); here use `@ViewChild(SignalDeckComponent) private deck?: SignalDeckComponent;`.

Template keeps lines 1-27 (page header, Analyze bar with `.btn-primary`, `.spinner`, "Analyzing...", `.last-run-label`, `analyze-error` alert, to become `.alert--error`), then `<app-signal-deck />`.

### `home.component.ts/html` (page, request-response)

**Analog:** itself; `ngOnInit` lines 188-210 already calls `recommendationsService.getRecommendations()` once. Add in its `next`:
```typescript
readonly showDeck = signal(false);
// inside existing next handler:
this.showDeck.set(recs.some(r => new Date(r.expiresAt) > new Date()));
```
Add `SignalDeckComponent` to `imports` (line 20). Template: `<app-signal-deck *ngIf="showDeck()" [showApprovalsLink]="true" />` under the header. Add `.dashboard` root class (existing spec selector `.dashboard, .watchlist, [class*="dash"]`). Delete dead `sentimentPalette`.

### `frontend/src/styles.scss` (config, global primitives)

**Analog:** itself. Current structure: `:root` token block (lines 1-22), keyframes (24-41), reset/body (43-90), `.btn-primary` (~105-131), `.btn-primary--sm`, `.btn-secondary`, `.btn-ghost`, `.gradient-text`, `.card`. Replace token block with the UI-SPEC palette; keep class NAMES, rewrite bodies. Existing shape to preserve:
```scss
.btn-primary { display: inline-flex; align-items: center; gap: 8px; ... cursor: pointer; text-decoration: none; min-height: auto; min-width: auto; &:hover {...} }
.btn-primary--sm { ... }
```
Remove the global `button, a { min-height:44px; min-width:44px }` rule (RESEARCH anti-pattern), `gradientFlow/gradientShift/dotPulse`, `.gradient-text`. Add new primitives (`.btn-round`, `.btn-link`, `.chip`, `.alert`, `.stack`, `.card--deep`, `.kpi-card`, `.page-wrap`, `.sr-only`, reduced-motion block that spares `.spinner`).

### `app.component.ts/html/scss` (shell)

**Analog:** itself. Keep `links()` computed (ts lines 33-47; reorder to Home, Approvals, Portfolio, Trading, News, Analytics, Learn for desktop, drop Settings into menu), `mobileMenuOpen` signal and `toggleMobileMenu()/closeMobileMenu()/logout()` (lines 54, 98-110) bound to the account-menu button (`aria-expanded`), `isLandingPage` toSignal (lines 20-26), search signals/handlers (lines 56-96, 200ms blur delay). Template keeps `.nav-logo` routerLink expression: `[routerLink]="isAuthenticated() ? '/home' : '/'"` and `routerLinkActive="active"` (add `ariaCurrentWhenActive="page"`). Delete utility bar, `.hamburger`, `.mobile-menu*`, `.theme-toggle`/`.mobile-theme` CSS. Imports line 1-6 unchanged (`NgFor, NgIf, NgClass, RouterLink, RouterLinkActive`).

### `stock-chart.component.ts` (component, transform)

**Analog:** itself, `initChart` lines 130-155. Replace hex literals with a one-time token read:
```typescript
const css = getComputedStyle(document.documentElement);
const v = (n: string) => css.getPropertyValue(n).trim();   // trim is required
layout: { background: { type: ColorType.Solid, color: v('--card') }, textColor: v('--ink-secondary') },
grid: { vertLines: { color: v('--cream-200') }, horzLines: { color: v('--cream-200') } },
crosshair: { vertLine: { color: v('--ink-muted') }, horzLine: { color: v('--ink-muted') } },
rightPriceScale: { borderColor: v('--cream-200') },
```
Replace hard-coded `height: 320` and the width-only `ResizeObserver` (lines 147-154) with `autoSize: true` or `applyOptions({ width, height })`.

### Remaining pages (Landing, Login, Register, Portfolio, Analytics, News, Trading, Settings, Learn)

**Analog:** each file's own `.html/.scss/.ts`. Pattern: delete duplicated primitives (spinner, page-wrap, card, `.btn-*`, error banners) from page SCSS (emulated encapsulation `.cls[_ngcontent-x]` would override the global ones), keep layout rules only, swap all colors for tokens, keep every existing class name, heading text and `role="alert"`. No TS logic changes.

### `tests/helpers/mock-api.ts` (utility, request-response mock)

**Analog:** `tests/v1-uat.spec.ts` lines 1-20 (shared helper style: top-level `async function`, `import { test, expect, Page } from '@playwright/test'`). Use the skeleton in RESEARCH "Shared mock helper": register catch-all FIRST (abort + record non-GET), specific routes after; `seedAuth` sets `localStorage['stockr_token']`. Not named `*.spec.ts`.

### `tests/signal-deck.spec.ts`, `tests/screens.spec.ts`, `tests/a11y.spec.ts` (test)

**Analog:** `tests/stockr-dashboard.spec.ts` and `tests/v1-uat.spec.ts` (Playwright `test`/`expect`, `page.locator('button:has-text("Approve")')`, `text=` selectors). Use RESEARCH skeletons: `test.use({ reducedMotion: 'reduce' })`, assert `s.orderPosts` length 0 before Confirm and `s.unexpected` empty; a11y filter on `serious|critical`; screenshots to `tests/screenshots/phase-07/`.

### Config files

- `playwright.config.ts` (current, 14 lines): add additive `webServer: { command: 'npm --prefix frontend start', url: 'http://localhost:4200', reuseExistingServer: true, timeout: 180000 }`; leave `testDir`, `use`, `projects` as is.
- `.gitignore`: append `test-results/`, `playwright-report/`, `tests/screenshots/`.
- root `package.json`: devDependency only, `@axe-core/playwright` pinned `4.14.0`; no `build` script (CLAUDE.md). Do not touch `netlify.toml`, `backend/Dockerfile`, `frontend/package.json` deps.

## Shared Patterns

### Signals + OnPush + copy-on-write Map
**Source:** `approvals.component.ts` lines 18, 24-30, 82-87. **Apply to:** `SignalDeckComponent` and any new state; always `new Map(this.cardState())` then `.set(...)`.

### RxJS cleanup
**Source:** `approvals.component.ts` lines 22, 36-39, 43 (`takeUntil(this.destroy$)`). **Apply to:** deck component.

### Behavior preservation (selectors)
**Source:** RESEARCH Pitfall 4. Keep headings/text/classes: `button:has-text("Analyze")`, `Approve`, `Confirm`, `[class*="expired"]`, `text=Expired`, `nav >> text=Approvals`, `.card`, `.account-summary`, `Trade History`, `Portfolio Allocation`, `Loading portfolio`, `<title>STOCKR ...`.

### Accessibility additions (additive)
Scrollable regions (`overflow:auto`) get `tabindex="0" role="region" aria-label`; focus moves to Confirm when confirmation opens and to the new card `h2[tabindex=-1]` after advancing; do not put `role="button"` on cards containing links.

### Tokens only
Zero raw hex outside `:root` and the 8-value chart palette array in `stock-chart.component.ts`.

## No Analog Found

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| D-02 advance animation (inside deck) | component | event-driven | No `trigger()` or keyframe-driven node swap exists; use RESEARCH Pattern 3 |
| Bottom tab bar + account popover (shell) | component | event-driven | Only hamburger/overlay exists; build from UI-SPEC "Application Shell" |
| `tests/helpers/mock-api.ts` route mocking | utility | mock | Existing specs hit the live API; no `page.route` use yet |

## Metadata

**Analog search scope:** `frontend/src/**`, `tests/`, `playwright.config.ts`, `.gitignore`
**Files scanned:** approvals (ts, html), app.component (ts, html), styles.scss, stock-chart.ts, home.ts, recommendations.service.ts, v1-uat.spec.ts, playwright.config.ts
**Pattern extraction date:** 2026-12-02
