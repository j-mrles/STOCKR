---
phase: 07-ui-rebuild
reviewed: 2026-12-07T00:00:00Z
depth: standard
diff_base: 0f68c8036985989a7b7622d3568383d6b70e654d
scope: incremental (gap-closure plans 07-17 and 07-18: G-07-UI-1 / -2 / -3 / -4)
files_reviewed: 13
files_reviewed_list:
  - frontend/src/app/app.component.html
  - frontend/src/app/pages/approvals/approvals.component.scss
  - frontend/src/app/pages/home/home.component.scss
  - frontend/src/app/shared/signal-deck/signal-deck.component.html
  - frontend/src/app/shared/signal-deck/signal-deck.component.scss
  - frontend/src/app/shared/stock-chart/stock-chart.component.html
  - frontend/src/app/shared/stock-chart/stock-chart.component.scss
  - frontend/src/app/shared/stock-chart/stock-chart.component.ts
  - tests/home.spec.ts
  - tests/settings-chart.spec.ts
  - tests/shell.spec.ts
  - tests/signal-deck.spec.ts
  - tests/tools/audit-k-deck.sh
findings:
  critical: 0
  warning: 2
  info: 4
  total: 6
status: issues_found
---

# Phase 7: Code Review Report (incremental, plans 07-17 and 07-18)

**Reviewed:** 2026-12-07T00:00:00Z
**Depth:** standard
**Files Reviewed:** 13
**Status:** issues_found

## Summary

I reviewed the diff `0f68c803..HEAD` for the 13 listed files. The changes are CSS and template geometry, one new test-probe attribute, one audit rule and new Playwright specs. I found no security issues and no correctness bugs in the TypeScript. I traced the probe code, the `deck--embedded` class, the selector specificity of the new phone rules (`.deck--embedded .action-row` beats the bare `.action-row` in the same media block) and the legend negative-margin arithmetic (-8 + 16 toolbar margin + 8 padding = 16, which matches the card's 16px phone padding). All of them hold.

The two warnings are robustness gaps in the new layouts that the specs do not exercise. The first is keyboard focus on the Home action row, which is now in flow under a fixed bar. The second is the scroll-row legend when scrollbars take up space.

## Warnings

### WR-01: In-flow Home action row can be left under the fixed tab bar by keyboard focus

**File:** `frontend/src/app/shared/signal-deck/signal-deck.component.scss:550`
**Issue:** On phone the Home embed's action row is now `position: static` (the plan 07-17 summary measures it at y 782-886 at 390x844). The tab bar is `position: fixed` with `z-index: 20` and its top is at 779. So Reject and Approve are covered by the bar on first paint and when scrolled to the page bottom. The page has no `scroll-padding-bottom` anywhere (grep of `frontend/src` finds only the legend's `scroll-padding-inline`). When a keyboard, switch or screen-reader user tabs to Approve, the browser scrolls only far enough to put the button "in view". For a partially visible element that means aligning to the closest edge, which is the viewport bottom, so the focused button stays behind the bar. The old sticky row sat above the bar, so this is a regression for non-pointer users. WCAG 2.4.11 (Focus Not Obscured) is the relevant criterion. The new spec checks pointer hit-tests only (`elementFromPoint`, `.click()`, `scrollIntoView({block:'center'})`). It never tabs to the buttons, so it cannot catch this.
**Fix:**
```scss
// signal-deck.component.scss, inside the phone media block
.deck--embedded .action-row {
  position: static;
  // Keep focus-driven scrolling clear of the fixed 64px tab bar and the raised centre tab.
  scroll-margin-bottom: calc(64px + 24px + env(safe-area-inset-bottom));
}
.deck--embedded .action-row button,
.deck--embedded .action-row a {
  scroll-margin-bottom: calc(64px + 24px + env(safe-area-inset-bottom));
}
```
A global `html { scroll-padding-bottom: calc(64px + 24px + env(safe-area-inset-bottom)); }` below 1024px would cover the whole shell. Add a spec that focuses `button.btn-approve` with the keyboard on /home at 390x844 and asserts `elementFromPoint` at its centre resolves to the button.

### WR-02: Phone legend scroll row has no allowance for classic (non-overlay) scrollbars

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.scss:60-70`
**Issue:** The `max-width: 767px` rule sets `overflow-x: auto` and leaves `overflow-y` to compute to `auto`. The row's height is exactly the chip height plus 16px of padding (60px, which the spec pins with `legendHeight <= 68`). On a desktop browser narrowed below 768px (Windows Chrome or Edge with classic scrollbars), the horizontal scrollbar takes about 15px from the client box. The content then overflows vertically by the same amount, so the legend shows both a horizontal and a vertical scrollbar. This is the same scrollbar mechanism that makes the 8-chip row visibly scroll in the first place. Playwright's headless Chromium hides scrollbars, so the new `@390` spec cannot catch it. I did not reproduce this in a real browser.
**Fix:**
```scss
@media (max-width: 767px) {
  flex-wrap: nowrap;
  overflow-x: auto;
  overflow-y: hidden;          // the 8px block padding already contains the focus ring
  scrollbar-width: thin;
  // or limit the scroller to touch devices and keep wrapping for fine pointers:
  // @media (max-width: 767px) and (pointer: coarse) { ... }
}
```
If `overflow-y: hidden` is used, re-check that the 3px outline plus 3px offset (6px) still fits in the 8px padding at the top and bottom.

## Info

### IN-01: `deck--embedded` is keyed to an unrelated input

**File:** `frontend/src/app/shared/signal-deck/signal-deck.component.html:2`
**Issue:** `[class.deck--embedded]="showApprovalsLink"` encodes the layout (static action row on phone) in the "show the Go to Approvals link" input. The comment states that Home is the only host that passes it. If a second host (a tablet page, a dashboard widget) later passes `showApprovalsLink`, its sticky row silently becomes static. If Home ever drops the link, the row becomes sticky again and covers the card (the G-07-UI-1 bug returns). `showApprovalsLink` is already used for a third purpose, the load-error copy at line 6, so this is the second behavior hung on the one flag.
**Fix:** Add a dedicated `@Input() embedded = false;` to `SignalDeckComponent`, bind `[class.deck--embedded]="embedded"`, and pass `[embedded]="true"` from `home.component.html:14`.

### IN-02: Probe builds `colors` with duplicate `options()` calls and ships a test hook to production

**File:** `frontend/src/app/shared/stock-chart/stock-chart.component.ts:184-190`
**Issue:** The new `colors` mapping calls `s.options()` twice per series and repeats the cast that `titles` already uses. It also encodes `SYMBOL:COLOR` pairs, so a symbol containing `:` or `,` would break the parse in `readColors`. That cannot happen with current ticker symbols. The attribute is rendered in production DOM like the two existing probe attributes. This is harmless, but the "test hook" cost grows with each attribute.
**Fix:** Read `options()` once per series.
```ts
const titled = all
  .map(s => s.options() as { title?: string; color?: string })
  .filter(o => (o.title ?? '').length > 0);
const titles = titled.map(o => o.title).join(',');
const colors = titled.map(o => `${o.title}:${o.color ?? ''}`).join(',');
```

### IN-03: Audit A7 has narrow coverage and one false-positive shape

**File:** `tests/tools/audit-k-deck.sh:92`
**Issue:** A7 matches only `min-width` / `min-height` written in `px`. A control sized with `width: 40px`, `height: 32px`, `min-inline-size`, `min-block-size` or a rem value passes silently, even though the header comment describes the rule as "touch-target". It also flags `min-height: 0px`, a normal flex-reset spelling, because `[0-9]` followed by `px` matches. Today the audit is clean, so nothing breaks now. The `/home` sweep spec is the only real guard for controls.
**Fix:** Either reword the comment to "px min-width/min-height under 44" so it does not overstate coverage, or widen the pattern to `(min-)?(width|height|inline-size|block-size)` scoped to selectors containing `btn`, `chip` or `toggle`. Add `(?<![0-9.])0px` to the exclusions if `0px` resets are to be allowed.

### IN-04: Leftover `console.log` in the new chart specs

**File:** `tests/settings-chart.spec.ts:458`, `tests/settings-chart.spec.ts:512`
**Issue:** `console.log('G-07-UI-3 @390 geometry', ...)` and the `@1440` twin are debug output from the measuring step. They add noise to every CI run, and the geometry is already asserted.
**Fix:** Remove them, or attach with `testInfo.attach('geometry', { body: JSON.stringify(geo) })` if the numbers should stay available for review.

---

_Reviewed: 2026-12-07T00:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
