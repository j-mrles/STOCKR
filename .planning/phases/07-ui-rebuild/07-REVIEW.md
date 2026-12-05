---
phase: 07-ui-rebuild
reviewed: 2026-12-04T00:00:00Z
depth: standard
files_reviewed: 53
files_reviewed_list:
  - .gitattributes
  - .gitignore
  - frontend/src/app/app.component.html
  - frontend/src/app/app.component.scss
  - frontend/src/app/app.component.ts
  - frontend/src/app/pages/analytics/analytics.component.html
  - frontend/src/app/pages/analytics/analytics.component.scss
  - frontend/src/app/pages/analytics/analytics.component.ts
  - frontend/src/app/pages/approvals/approvals.component.html
  - frontend/src/app/pages/approvals/approvals.component.scss
  - frontend/src/app/pages/approvals/approvals.component.ts
  - frontend/src/app/pages/home/home.component.html
  - frontend/src/app/pages/home/home.component.scss
  - frontend/src/app/pages/home/home.component.ts
  - frontend/src/app/pages/landing/landing.component.html
  - frontend/src/app/pages/landing/landing.component.scss
  - frontend/src/app/pages/learn/learn.component.html
  - frontend/src/app/pages/learn/learn.component.scss
  - frontend/src/app/pages/login/login.component.html
  - frontend/src/app/pages/login/login.component.scss
  - frontend/src/app/pages/news/news.component.html
  - frontend/src/app/pages/news/news.component.scss
  - frontend/src/app/pages/portfolio/portfolio.component.html
  - frontend/src/app/pages/portfolio/portfolio.component.scss
  - frontend/src/app/pages/portfolio/portfolio.component.ts
  - frontend/src/app/pages/register/register.component.html
  - frontend/src/app/pages/register/register.component.scss
  - frontend/src/app/pages/settings/settings.component.html
  - frontend/src/app/pages/settings/settings.component.scss
  - frontend/src/app/pages/trading/trading.component.html
  - frontend/src/app/pages/trading/trading.component.scss
  - frontend/src/app/shared/signal-deck/signal-deck.component.html
  - frontend/src/app/shared/signal-deck/signal-deck.component.scss
  - frontend/src/app/shared/signal-deck/signal-deck.component.ts
  - frontend/src/app/shared/stock-chart/stock-chart.component.html
  - frontend/src/app/shared/stock-chart/stock-chart.component.scss
  - frontend/src/app/shared/stock-chart/stock-chart.component.ts
  - frontend/src/assets/favicon.svg
  - frontend/src/index.html
  - frontend/src/styles.scss
  - package.json
  - playwright.config.ts
  - tests/a11y.spec.ts
  - tests/auth-pages.spec.ts
  - tests/content-pages.spec.ts
  - tests/data-pages.spec.ts
  - tests/helpers/mock-api.ts
  - tests/home.spec.ts
  - tests/primitives.spec.ts
  - tests/review.spec.ts
  - tests/screens.spec.ts
  - tests/settings-chart.spec.ts
  - tests/shell.spec.ts
  - tests/signal-deck.spec.ts
  - tests/tools/audit-k-deck.sh
findings:
  critical: 1
  warning: 8
  info: 6
  total: 15
status: issues_found
---

# Phase 7: Code Review Report

**Reviewed:** 2026-12-04
**Depth:** standard
**Files Reviewed:** 53 (TypeScript, templates and the test harness read in full; SCSS skimmed only where it affects behavior)

## Summary

The Signal Deck logic is a faithful move of the old ApprovalsComponent logic. The approve path still goes `startConfirm` then `confirmAction`, and nothing in `advance()`, `step()`, the leave timer or `reviewSignals()` calls the service. I found no path where the leave timer or a `deckIndex` race can send an order. The timer is cleared on destroy and on reload, and `advance()` ignores presses while `leaving()` is true. Test mocks cannot reach a real host: every request to the production host is aborted, every unmocked non-GET is aborted, and the specs assert `state.unexpected` is empty.

One new behavior does weaken the "explicit Confirm" guarantee. Phase 7 added programmatic focus on the Confirm button (CR-01). The remaining findings are deck robustness and test-gate reliability gaps, plus a few carry-over defects in restyled pages.

## Critical Issues

### CR-01: Auto-focusing Confirm lets a held Enter key place the order with no separate Confirm press

**File:** `frontend/src/app/shared/signal-deck/signal-deck.component.ts:78-81` (setter), `signal-deck.component.html:190-196`
**Issue:** The `@ViewChild('confirmBtn')` setter calls `.focus()` on the Confirm button as soon as it renders. That behavior is new in phase 7. The old Approvals template had no focus handling, and the focus test in `signal-deck.spec.ts:208` asserts it.

A keyboard user who presses Enter on Approve fires the click on keydown. Angular re-renders, and focus moves to Confirm while the key is still down. Browsers fire repeated `keydown` events for a held Enter, and each repeat on a focused button synthesizes a click. After roughly 500ms of holding, the repeat events target Confirm and call `confirmAction()`. That posts `/approve` and places a real market order. The user never made a deliberate second keypress.

The same applies to any assistive-tech or switch input that auto-repeats activation. Nothing in `confirmAction` blocks this, because it only checks `pendingConfirm`.

**Fix:** Do not move focus onto the destructive control. Focus the confirmation text instead, and mark the paragraph focusable (`tabindex="-1"`, `#confirmText`). The user then has to Tab to Confirm.
```ts
@ViewChild('confirmText')
set confirmText(ref: ElementRef<HTMLElement> | undefined) {
  ref?.nativeElement.focus();
}
```
```html
<p #confirmText tabindex="-1" class="confirm-text" role="alert">...</p>
```
If you keep focus on Confirm, ignore repeats instead. Pass `$event` through `(keydown)` and swallow `event.repeat`, or require `event.detail > 0` on a pointer click. Also stop the setter from stealing focus again when a reload (`loadRecommendations`) recreates a preserved `pendingConfirm` row.

## Warnings

### WR-01: `confirmAction` has no state guards, and the expiry gating on Confirm is stale

**File:** `signal-deck.component.ts:155-210`, `signal-deck.component.html:195`
**Issue:** `confirmAction` only checks `pendingConfirm`. The disabled conditions (`submitting`, `outcome`, `isExpired`) live only in the template.

The component is OnPush and nothing triggers change detection as time passes. If a card expires while its Confirm row is open, `isExpired()` is never re-evaluated. The button stays enabled and the "Expires in Xm" chip stays stale. A click on Confirm then POSTs `/approve` for an expired signal. The only protection is whatever the backend enforces.

Reject has no `submitting` guard at all, so a second Confirm click before the response arrives sends a duplicate `/reject`. Approve is protected only because the idle area is removed on the next change detection.

**Fix:** Guard in code, not only in the template.
```ts
confirmAction(id: number): void {
  const state = this.getCardState(id);
  const rec = this.recommendations().find(r => r.id === id);
  if (!state.pendingConfirm || state.submitting || state.outcome !== null) return;
  if (!rec || this.isExpired(rec.expiresAt)) { this.cancelConfirm(id); return; }
  ...
}
```
Set a `submitting` flag on the reject path as well. Add a coarse `interval(30000)` tick signal so expiry and age labels refresh.

### WR-02: A recommendation with null or missing `reasoning` crashes the whole deck render

**File:** `signal-deck.component.ts:28-32, 261-263, 312-314`
**Issue:** `firstSentence(text)` calls `text.trim()`, and `showFullReasoning` calls `rec.reasoning.trim()`. The old template only interpolated `{{ rec.reasoning }}`, which is null-safe. One recommendation with `reasoning: null` (an LLM or backend failure) throws a template error during rendering. That takes down the entire deck and the Home embed, including the Reject path for every other signal. `rec.symbol.length` in the template has the same exposure.

**Fix:**
```ts
export function firstSentence(text: string | null | undefined): string {
  const trimmed = (text ?? '').trim();
  ...
}
showFullReasoning(rec) { return (rec.reasoning ?? '').trim() !== this.pitch(rec); }
```

### WR-03: Overlapping `loadRecommendations` calls can apply a stale response

**File:** `signal-deck.component.ts:109-132`, `approvals.component.ts:40`
**Issue:** There is no `switchMap` or in-flight guard. `ngOnInit` loads, and Analyze Now calls `deck.loadRecommendations()` again. The Analyze button is only disabled while `analyzing()`. It is re-enabled before the reload GET finishes, so a second Analyze press starts a second GET. Responses can arrive out of order, and the older response wins. It also resets `deckIndex` to 0 and rebuilds `cardState` mid-interaction.

**Fix:** Keep a `loadSub` field and unsubscribe from it before starting a new load, or push loads through a `Subject` with `switchMap`. Optionally disable Analyze until the reload completes.

### WR-04: Portfolio "Symbol" sort never sorts (string subtraction)

**File:** `frontend/src/app/pages/portfolio/portfolio.component.ts:124-131` (header at `portfolio.component.html:~66`)
**Issue:** `sortedPositions()` compares with `aVal - bVal`. For `symbol` that yields `NaN`, which `Array.sort` treats as equal. The restyle made the Symbol header a keyboard-operable `role="button"` that announces "sorted ascending/descending", but the order never changes.

**Fix:**
```ts
const cmp = typeof aVal === 'string'
  ? (aVal as string).localeCompare(bVal as unknown as string)
  : (aVal as number) - (bVal as number);
return dir === 'asc' ? cmp : -cmp;
```

### WR-05: Nested `<main>` landmarks, and the a11y gate cannot catch them

**File:** `frontend/src/app/pages/landing/landing.component.html:38`, `app.component.html:103`; `tests/a11y.spec.ts:19-27`
**Issue:** `app.component.html` wraps `<router-outlet>` in `<main class="app-content">`, and the landing page renders its own `<main>`. That makes two main landmarks, one nested inside the other. axe reports `landmark-main-is-top-level` and `landmark-no-duplicate-main` as moderate, but `scan()` only keeps `serious` and `critical`. The header comment says no rule is disabled and every route is clean, yet the gate does not enforce moderate rules.

**Fix:** Change the landing `<main>` to `<div>` (or drop the app-level `<main>` on the landing route). If moderate rules are meant to be gated, drop the impact filter in `scan()`.

### WR-06: Footer `href="#"` links trigger a full navigation to the landing page

**File:** `app.component.html:112-114`
**Issue:** `index.html` has `<base href="/">`, so `href="#"` resolves to `/#`. From `/home` or `/approvals` that is a different document path, so the browser reloads and drops the user onto the landing page, losing deck state. The Privacy, Terms and Disclaimer pages also do not exist. This was already present before phase 7, but the footer was restyled and re-reviewed in this phase.

**Fix:** Remove the dead links, or point them at real routes with `routerLink` and `(click)="$event.preventDefault()"` until the pages exist.

### WR-07: Chart period control uses `role="tablist"` and `role="tab"` without tab semantics

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.html:8-17`
**Issue:** The period buttons are given `role="tab"` and `aria-selected`, but there is no `role="tabpanel"`, no `aria-controls`, and no roving tabindex or arrow-key handling. Screen readers announce a tab widget that does not behave like one, so ARIA is worse than plain buttons here.

**Fix:** Use `role="group"` with `aria-pressed` on the buttons, or implement the full tabs pattern.

### WR-08: The mock safety counter can be bypassed by overrides, and routes are per page

**File:** `tests/helpers/mock-api.ts:382-387, 354, 361`
**Issue:** Per-test `overrides` run before the approve and reject handlers. An override such as `'POST /api/recommendations/1/approve'` is never recorded in `state.orderPosts`, so a spec can silently miss an order request. `page.route` covers only that page. A second tab or popup opened during the headed review harness (`review.spec.ts`) is not intercepted. If a real backend is on `localhost:5100`, that tab reaches it. The `STOCKR_REVIEW` harness is explicitly meant to be clicked through by hand.

**Fix:** Record approve and reject posts before consulting overrides. Register the routes with `page.context().route(...)` so every page and popup in the context is covered.

## Info

### IN-01: Debug `console.log` left in the app shell

**File:** `app.component.ts:154`
**Issue:** `console.log('Selected stock:', symbol)`. Existing code, but the file was edited this phase.
**Fix:** Remove it, or route it to the search handler.

### IN-02: Settings shows the MFA prompt twice, styled as a success alert

**File:** `settings.component.html:17, 77`
**Issue:** `loginMessage()` renders in the top `alert--success` banner (`role="status"`) and again as `.mfa-message` when `showMfaForm()` is true. The MFA challenge text is styled as success.
**Fix:** Show it in one place, and use an info style for the MFA prompt.

### IN-03: Redundant ARIA on the deck card

**File:** `signal-deck.component.html:37-38`
**Issue:** `aria-label` and `aria-labelledby` are set on the same `<article>`. `aria-labelledby` wins, so the "Expired recommendation" label is never announced. Expiry is still conveyed by the chip text.
**Fix:** Drop the unused `aria-label`, or include an expired indicator in the labelledby target.

### IN-04: `firstSentence` splits on abbreviations

**File:** `signal-deck.component.ts:28-32`
**Issue:** "U.S. markets rose." splits after "U.S." (period followed by whitespace). "Vs.", "Inc." and "approx." behave the same. The pitch is truncated mid-thought, although the full text is still available under Tell me more.
**Fix:** Accept as a known limit, or add a small abbreviation exclusion list.

### IN-05: The audit script's hex pattern false-positives on hex-like ids

**File:** `tests/tools/audit-k-deck.sh:A1 pattern`
**Issue:** `#[0-9a-fA-F]{3,8}\b` also matches template refs and anchors like `#fade` or `#add`. These are false positives that fail the gate, not missed violations.
**Fix:** Restrict A1 to `.scss` and `.ts`, or to color contexts (`:\s*#hex` and quoted strings).

### IN-06: Landing page makes unsubstantiated performance claims

**File:** `landing.component.html:104-123, 96`
**Issue:** The page claims "<50ms API response time", "3 data providers" and "24/7 market monitoring". The hero image is hotlinked from Unsplash with query parameters. These are marketing claims for a trading product with no source, and the image can break or change without notice.
**Fix:** Remove or verify the claims. Self-host the image.

---

_Reviewed: 2026-12-04_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
