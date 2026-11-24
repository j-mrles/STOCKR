# Phase 04 — UI Review

**Audited:** 2026-11-24
**Baseline:** 04-UI-SPEC.md (approved design contract)
**Screenshots:** Not captured (no dev server running)

---

## Pillar Scores

| Pillar | Score | Key Finding |
|--------|-------|-------------|
| 1. Copywriting | 3/4 | All critical CTAs match spec; age/expiry use abbreviated units ("5m ago") instead of spec's "5 minutes ago" |
| 2. Visuals | 2/4 | `.page-wrap` and `.page-header` are Angular-scoped to home component and not available to ApprovalsComponent |
| 3. Color | 4/4 | All badge palettes, outcome colors, and expired chip colors match spec exactly |
| 4. Typography | 3/4 | Chevron uses 18px (undeclared size); global `.btn-ghost` uses font-weight 500 (spec allows only 400/600) |
| 5. Spacing | 3/4 | No `.page-wrap` padding/gap will render on the approvals page due to Angular style scoping |
| 6. Experience Design | 2/4 | 5-second hard debounce on "Analyze Now" is not implemented; button re-enables on response arrival |

**Overall: 17/24**

---

## Top 3 Priority Fixes

1. **Missing `.page-wrap` and `.page-header` styles** — The approvals page renders without max-width constraint, padding, or flex gap because those classes are defined only in `home.component.scss` (which Angular scopes to that component). Users see an unstyled full-bleed layout with no visual container. Fix: move `.page-wrap` and `.page-header` rules into `styles.scss` (global) or duplicate them in `approvals.component.scss`.

2. **5-second hard debounce not implemented** — `triggerAnalysis()` sets `analyzing.set(false)` in both `next` and `error` callbacks, so the "Analyze Now" button re-enables the moment the HTTP response arrives — not after the guaranteed 5-second minimum the spec and ROADMAP require. Users can rapidly re-trigger analysis on fast connections. Fix: add `setTimeout(() => this.analyzing.set(false), 5000)` before subscribing, capture the timer handle, and only `clearTimeout` in the error path so the error state re-enables immediately.

3. **Age and expiry copy uses abbreviated units** — The spec requires "Generated 5 minutes ago" / "Expires in 2 hours" but the implementation returns "Generated 5m ago" / "Expires in 2h". This breaks the Copywriting Contract at `approvals.component.ts:128-139`. Fix: replace `${diffMin}m` with `${diffMin} minutes` and `${diffH}h` with `${diffH} hours`.

---

## Detailed Findings

### Pillar 1: Copywriting (3/4)

**Passing items:**
- Page heading "Approvals" — matches spec exactly (`approvals.component.html:5`)
- Page subtitle "Review AI recommendations before any order is placed." — matches spec exactly (`approvals.component.html:6`)
- Empty state heading "No pending recommendations" — matches spec (`approvals.component.html:35`)
- Empty state body "Run an analysis to generate trade recommendations for your watchlist." — matches spec (`approvals.component.html:36`)
- Loading state "Loading recommendations..." — matches spec (`approvals.component.html:30`)
- Analyze Now / Analyzing... button text — matches spec (`approvals.component.html:19`)
- Last run labels ("Last run: just now", "Last run: N minutes ago", "No analysis run yet") — matches spec (`approvals.component.ts:165-171`)
- Buy confirmation exact text — matches spec (`approvals.component.ts:153`)
- Sell confirmation exact text — matches spec (`approvals.component.ts:156`)
- Reject confirmation exact text — matches spec (`approvals.component.ts:160`)
- Confirm / Go Back button labels — matches spec (`approvals.component.html:172, 174`)
- Approval unavailable error — matches spec with em-dash (`approvals.component.ts:120`, unicode `\u2014`)
- All 11 signal labels (RSI, MACD, BB Position, EMA-20, EMA-50, SMA-50, SMA-200, Volume Z-Score, Momentum (5d), Momentum (20d), Sentiment) — all present and exact (`approvals.component.html:94-139`)

**Failing items:**
- `getAge()` returns "Generated 5m ago" / "Generated 2h ago" (`approvals.component.ts:128-130`) — spec requires "Generated 5 minutes ago" / "Generated 2 hours ago"
- `getTimeRemaining()` returns "Expires in 5m" / "Expires in 2h" (`approvals.component.ts:137-139`) — spec requires "Expires in 5 minutes" / "Expires in 2 hours"
- Analyze error is surfaced as `analyzeError` signal but approval action error also sets `analyzeError` signal (`approvals.component.ts:120`) — the two error types share one display slot, which could display "order execution not yet configured" in the analyze bar even though the error came from an approve action

### Pillar 2: Visuals (2/4)

**Critical defect — Angular style scoping:**
- `.page-wrap` is defined only in `home.component.scss:17-29`. Angular's default `ViewEncapsulation.Emulated` scopes these rules to the HomeComponent host element via attribute selectors. The ApprovalsComponent template uses `class="page-wrap"` (`approvals.component.html:1`) but defines no matching rule in its own SCSS. Result: the approvals page renders with no max-width cap (content spans full viewport width), no `padding: 40px 56px`, and no `gap: 32px` between sections.
- `.page-header` and its nested `h1`/`p` styles are identically scoped to `home.component.scss:31-57`. The approvals page header will render with default browser h1 styling (typically ~2em/bold) instead of 32px/600.

**Passing items:**
- Accordion chevron (`›` rotated 90deg on expand) — implemented with correct CSS transition (`approvals.component.scss:250-257`)
- Verdict/strength/risk/expiry badges — all visually differentiated via data-attribute CSS rules
- Expired card opacity — `opacity: 0.5` on `.card.expired` (`approvals.component.scss:90-93`)
- Outcome badge distinguishes approved (green) vs. rejected (gray) states
- Card hover shadow — `box-shadow: var(--card-shadow-hover)` on card hover
- Keyboard accessibility on accordion toggle — Enter/Space handlers present (`approvals.component.html:55-56`)

**Minor:**
- The spec calls for `pointer-events: none` on the action area of expired cards. The implementation hides the action row via `*ngIf` (correct per CONTEXT.md note "per *ngIf not display:none CSS") but does not add `pointer-events: none` to the expired card wrapper, which the UI-SPEC component inventory specifies at line 159.

### Pillar 3: Color (4/4)

All color values match the spec exactly. No hardcoded hex values in the approvals component SCSS; only `var(--*)` tokens and spec-matching `rgba()` values.

Verified:
- Buy badge: `rgba(26, 138, 66, 0.1)` bg / `var(--success)` text — spec match (`approvals.component.scss:163-164`)
- Sell badge: `rgba(209, 50, 18, 0.1)` bg / `var(--error)` text — spec match (`approvals.component.scss:168-169`)
- Hold badge: `rgba(191, 191, 191, 0.12)` bg / `var(--text-secondary)` text — spec match (`approvals.component.scss:173-174`)
- Risk Low: green palette — spec match (`approvals.component.scss:214-215`)
- Risk Medium: `rgba(14, 165, 233, 0.1)` bg / `var(--accent)` text — spec match (`approvals.component.scss:219-220`)
- Risk High: red palette — spec match (`approvals.component.scss:224-225`)
- Expired chip: `rgba(209, 50, 18, 0.1)` bg / `var(--error)` text — spec match (`approvals.component.scss:240-241`)
- Outcome approved: `rgba(26, 138, 66, 0.15)` / `var(--success)` — spec match (`approvals.component.scss:429-430`)
- Outcome rejected: `rgba(153, 153, 153, 0.15)` / `var(--text-secondary)` — spec match (`approvals.component.scss:434-435`)
- Accent usage limited to spinner top-color and focus ring — not overused

### Pillar 4: Typography (3/4)

**Declared font sizes per spec:** 12px (label), 14px (body), 20px (heading), 32px (display)

**Undeclared size found:**
- Chevron: `font-size: 18px` (`approvals.component.scss:247`) — not in the 4-size scale. This is for the `›` unicode character and while small, it is a spec deviation.

**Font weight violations:**
- Global `styles.scss:172` defines `.btn-ghost` at `font-weight: 500`. The spec declares only weights 400 and 600. The approvals component overrides this locally at `approvals.component.scss:401` with `font-weight: 400` (correct), so the local override wins — but the global definition is still a gap in the design system.
- `home.component.scss:41` defines the page h1 at `font-weight: 700`. Since `.page-header` and its `h1` rules are scoped to home, the approvals page h1 will get browser default weight (usually 700 as well), not the spec's 600. Once the page-wrap/page-header styles are properly shared, weight 700 on h1 should be corrected to 600.

**Passing:** All other font-size and font-weight assignments in `approvals.component.scss` use only 12px, 14px, 20px (spec sizes) and 400/600 (spec weights).

### Pillar 5: Spacing (3/4)

**Failing — missing page-wrap rules:**
- Because `.page-wrap` resolves to no styles on the approvals page (see Pillar 2), the spec-mandated `padding: 40px 56px` desktop / `padding: 24px 20px` mobile and `gap: 32px` between page sections are absent. The page content will have zero horizontal padding and sections will stack with no gap.

**Passing items:**
- Card padding `20px 24px` — matches spec (`approvals.component.scss:83`)
- Card list gap `16px` — matches spec (`approvals.component.scss:76`)
- Signal grid gap `8px` — matches spec (`approvals.component.scss:282`)
- Action row gap `12px` and margin-top `16px` — within spec spacing scale
- Analyze bar gap `16px` — matches spec
- Signal cell padding `8px 12px` — within scale (8px + 12px = 2 scale units)
- Expanded separator margin/padding `16px` — matches md token
- Badge padding `2px 8px` — matches xs/sm tokens
- No arbitrary `[Npx]` Tailwind values (not applicable — this is a custom SCSS project)
- No truly off-scale values other than the cascade issue from missing page-wrap

**Minor non-scale value:** `gap: 2px` in `.signal-cell` (line 292) — not in the 4-step scale (xs=4px minimum), but this is an internal cell gap and visually harmless.

### Pillar 6: Experience Design (2/4)

**Critical defect — debounce not implemented:**
- The UI-SPEC Interaction Contract and ROADMAP both require: "button disabled for minimum 5 seconds (hard disable, not tied to response)." The implemented `triggerAnalysis()` method (`approvals.component.ts:59-76`) sets `this.analyzing.set(false)` in both `next` and `error` callbacks immediately when the HTTP response arrives. There is no `setTimeout`. On a fast local network, the button could re-enable in under 1 second.

**Additional experience concern:**
- Error display conflict: `confirmAction()` on error sets `this.analyzeError` (`approvals.component.ts:120`). This reuses the same signal as the Analyze Now error. If a user approves a card and the backend 404s (expected in Phase 4), the error message "Approval unavailable — order execution is not yet configured." appears in the analyze bar above the card list, not adjacent to the card that was acted on. The spec implies a card-level error display for this case (the confirmation row is in the card body). This creates a disconnect between the action location and the error location.

**Passing items:**
- Initial loading state: spinner + "Loading recommendations..." text — implemented (`approvals.component.html:28-31`)
- Empty state: heading + body text — implemented (`approvals.component.html:34-37`)
- Analyze Now loading state: button disabled + spinner + "Analyzing..." text — implemented (`approvals.component.html:17-20`)
- Error state for analyze: `role="alert"` on error div — implemented (`approvals.component.html:23`)
- Expired card treatment: `*ngIf` hides action row cleanly — implemented (`approvals.component.html:147`)
- Outcome badge replaces action row after confirm — implemented (`approvals.component.html:181-188`)
- Keyboard handlers on accordion: Enter/Space — implemented (`approvals.component.html:55-56`)
- Component teardown: `takeUntil(destroy$)` pattern used consistently — prevents memory leaks (`approvals.component.ts:21, 41, 64, 108`)
- loadRecommendations preserves existing cardState when re-fetching (`approvals.component.ts:47`) — expanded cards stay open after Analyze Now refresh

---

## Registry Safety

Registry audit: not applicable — project does not use shadcn or any third-party component registry. Angular-only with hand-rolled SCSS.

---

## Files Audited

- `/Users/jmrles/DEV/STOCKR/frontend/src/app/pages/approvals/approvals.component.html`
- `/Users/jmrles/DEV/STOCKR/frontend/src/app/pages/approvals/approvals.component.scss`
- `/Users/jmrles/DEV/STOCKR/frontend/src/app/pages/approvals/approvals.component.ts`
- `/Users/jmrles/DEV/STOCKR/frontend/src/app/core/recommendations/recommendations.service.ts`
- `/Users/jmrles/DEV/STOCKR/frontend/src/styles.scss`
- `/Users/jmrles/DEV/STOCKR/frontend/src/app/pages/home/home.component.scss` (reference)
- `/Users/jmrles/DEV/STOCKR/.planning/phases/04-approval-dashboard/04-UI-SPEC.md`
- `/Users/jmrles/DEV/STOCKR/.planning/phases/04-approval-dashboard/04-CONTEXT.md`
- `/Users/jmrles/DEV/STOCKR/.planning/phases/04-approval-dashboard/04-01-SUMMARY.md`
- `/Users/jmrles/DEV/STOCKR/.planning/phases/04-approval-dashboard/04-02-SUMMARY.md`
