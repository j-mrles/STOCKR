# Phase 7: UI Rebuild - Context

**Gathered:** 2026-12-02
**Status:** Ready for planning

<domain>
## Phase Boundary

Restyle every screen of the STOCKR Angular frontend (11 routes, the shell, shared chart, static assets) in the user-approved **K · Deck** direction, and make the signal deck the layout of Approvals and the top of Home when signals are pending. Frontend-only (`frontend/src/**`) plus test files; no change to routes, services, API calls or what the app does, except the additions the UI-SPEC lists. The visual and interaction contract is fully defined in `07-UI-SPEC.md` (approved); this file records the implementation decisions made on top of it.

</domain>

<decisions>
## Implementation Decisions

### Deck interaction
- **D-01:** Buttons only. No swipe gestures on phone: approving places a real market order, so no accidental swipes. Matches UI-SPEC.
- **D-02:** Advancing (Next signal / Finish) animates as a short slide-off of the front card plus the next card settling from the stack, about 250ms. Fully disabled under `prefers-reduced-motion: reduce` (instant swap).
- **D-03:** No keyboard shortcuts on desktop. Tab + Enter/Space on real buttons only, to avoid an accidental keypress starting a real order. Matches UI-SPEC.
- **D-04:** Home with no pending signals: the deck is simply absent and the account KPI row leads. No "all caught up" card. Matches UI-SPEC.

### Signal card content
- **D-05:** Ship the thin card. Phase 7 stays frontend-only; the card shows only fields the recommendations API already returns (ticker, action, strength, risk, expiry, age, reasoning, up to 3 indicator chips). Company name, price, confidence and price history are NOT added in this phase (see Deferred).
- **D-06:** The large 24px pitch line shows the **first sentence** of `rec.reasoning` (split on the first `. `, `! ` or `? `; whole text if there is no sentence break). The full reasoning appears in the expanded "Tell me more" block. This replaces the UI-SPEC's "full reasoning clamped to 4/6 lines" rule; keep a 3-line clamp on the first sentence as a safety net for very long sentences.
- **D-07:** Card top-right shows the strength word plus the 3 dots (from `rec.strength`). Matches UI-SPEC.

### Rollout and shipping
- **D-08:** All Phase 7 work goes on one feature branch (`phase-07-ui-rebuild`) created from `main` before the first code task. Nothing is merged to `main` page by page; production (Netlify, deploys from `main`) switches to the new look in one merge. — **Reversibility:** reversible — a single merge commit can be reverted.
- **D-09:** Build order: (1) foundation: tokens, Bricolage font, global primitives in `styles.scss`, shell (header, tab bar, account menu), favicon/index.html; (2) Approvals with `SignalDeckComponent` end to end (safety-critical, real orders); (3) Home including the deck embed; (4) remaining pages (Landing, Login, Register, Portfolio, Analytics, News, Trading, Settings, Learn, chart).
- **D-10:** Before merging, execution stops at a human checkpoint: push the branch, the user clicks through the Netlify deploy preview at phone and desktop sizes, and merges only after approving. — **Reversibility:** one-way — merging to `main` deploys to production for real users; the checkpoint is the gate.

### Verification
- **D-11:** All existing Playwright specs (`tests/stockr-dashboard.spec.ts`, `tests/v1-uat.spec.ts`) must stay green.
- **D-12:** Add new Playwright tests for the deck flow with the API mocked via `page.route` (no real orders): progress "Signal N of M", Tell me more toggle, Approve → confirmation text → Confirm → outcome + order ID, Reject → confirm, Next signal / Finish, "Done." and Review signals, expired card, empty state, and that no order request is sent before Confirm.
- **D-13:** Add a screenshot pass: every route captured at 390px and 1440px widths, saved to a review folder (e.g. `tests/screenshots/phase-07/`, gitignored), NOT compared against baselines (no `toHaveScreenshot` failures during the rebuild).
- **D-14:** Add an automated accessibility check with `@axe-core/playwright` on every route; tests fail on `serious` or `critical` violations. This needs `@axe-core/playwright` as a **root** `package.json` devDependency (test tooling only). This is a user-approved exception to UI-SPEC Behavior Rule 5 ("no edit to root package.json"): CLAUDE.md's constraint is that the root package.json has no `build` script, which stays true. `frontend/package.json` dependencies stay unchanged.

### Pre-merge review route (decided after research)
- **D-15:** The D-10 review of **signed-in** screens is done locally against the Playwright API mocks (`tests/helpers/mock-api.ts`, fake data, no backend, no orders possible): the 22 screenshots plus the user clicking through `ng serve` on localhost (or a phone on the same Wi-Fi via the dev server's network config). The Netlify deploy preview is used only for **logged-out** pages (Landing, Login, Register). Do NOT add the preview origin to Render `ALLOWED_ORIGINS`: that would point the preview at the production API, where Approve → Confirm places real Robinhood orders. — **Reversibility:** reversible — review method only.
- **D-16:** The mocked review needs a way to run the app with mocks outside a test. Planner's choice of the lightest route (e.g. a Playwright "review" script that opens a headed browser with the mocks installed and pauses), as long as it adds nothing to the production bundle and changes nothing in `frontend/src` behavior.
- **D-17:** This machine has no .NET SDK and no running backend, so the existing live-backend specs (`tests/stockr-dashboard.spec.ts`, `tests/v1-uat.spec.ts`, D-11) cannot run here. Their selectors are protected by UI-SPEC Behavior Rule 2 and by the mocked suite; running them against a live backend is a manual step for whenever one is available, not a blocker for the D-10 checkpoint.
- **D-18:** Add an additive `webServer` entry to `playwright.config.ts` (starts `ng serve` from `frontend/` with `reuseExistingServer: true`) so the mocked specs are self-contained. Do not add `viewport-fit=cover` to `index.html` (UI-SPEC keeps the viewport tag).

### Claude's Discretion
- Exact easing curves and stagger for the D-02 animation (within ~250ms, reduced-motion off).
- How the deck test mocks are organized (fixtures file vs inline routes).
- Screenshot file naming and the folder layout under the review directory.

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Design contract (locked)
- `.planning/phases/07-ui-rebuild/07-UI-SPEC.md` — approved K · Deck visual and interaction contract: tokens, contrast table, primitives, Signal Deck anatomy and states, per-screen contract, copy, Behavior Preservation Rules, UI Considerations. D-06 above overrides its pitch clamp rule; D-14 is an exception to its Rule 5.
- `.planning/phases/07-ui-rebuild/mockups/Deck.dc.html` — approved desktop dashboard mockup (source of exact values).
- `.planning/phases/07-ui-rebuild/mockups/PhoneDeck.dc.html` — approved phone mockup (390px).
- `.planning/phases/07-ui-rebuild/mockups/LandDeck.dc.html` — approved landing page mockup.

### Prior decisions this phase must keep
- `.planning/milestones/v1.0-phases/04-approval-dashboard/04-CONTEXT.md` — approval flow: inline confirmation, confirm copy, Reject never places an order, Analyze Now debounce, RecommendationsService shape.
- `.planning/PROJECT.md` — Key Decisions (human approval before order execution).

### Project constraints
- `CLAUDE.md` — deployment rules: `netlify.toml` build command/publish dir, root `package.json` has no build script, Dockerfile versions.
- `.planning/codebase/TESTING.md`, `.planning/codebase/CONVENTIONS.md`, `.planning/codebase/STRUCTURE.md` — existing test setup and frontend conventions.

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `frontend/src/app/pages/approvals/approvals.component.ts`: all deck logic (`loadRecommendations`, `cardState`, `startConfirm`, `confirmAction`, `getConfirmText`, `isExpired`, `formatSignalValue`) moves verbatim into the new `SignalDeckComponent`.
- `frontend/src/app/core/recommendations/recommendations.service.ts`: already used by Approvals and injected in Home; the deck embed reuses it.
- `frontend/src/app/shared/stock-chart/`: restyled, not rewritten.

### Established Patterns
- Angular 17 standalone components with signals; per-page SCSS files (5.6k lines across templates/SCSS today, many duplicated primitives that the UI-SPEC consolidates into `styles.scss`).
- Playwright specs at repo root `tests/`, config `playwright.config.ts`; they select on headings, labels and class names, so Behavior Rule 2 of the UI-SPEC applies.

### Integration Points
- `frontend/src/index.html` (font link, theme-color), `frontend/src/styles.scss` (tokens + primitives), `app.component.*` (shell), each page under `frontend/src/app/pages/`.
- Netlify builds `frontend/` from `main`; deploy previews come from the pushed branch (D-08, D-10).

</code_context>

<specifics>
## Specific Ideas

- The user picked direction K · Deck from 12 explored directions because of its one-card-at-a-time feel; keep the stacked-card depth, big ticker and round approve/pass buttons as the signature.
- Safety over flourish: every deck choice (no swipe, no shortcuts, explicit Next signal) was chosen so a real order is never started by accident.

</specifics>

<deferred>
## Deferred Ideas

- Add company name, current price, confidence score and recent price history to the recommendations API so deck cards can match the mockup fully (backend .NET + Python follow-up phase).
- Confirmations for Remove from watchlist, Disconnect Robinhood and Logout (recorded in the UI-SPEC as a follow-up; adding them would change behavior).
- Baseline screenshot diffing (`toHaveScreenshot`) once the new look settles.

</deferred>

---

*Phase: 07-ui-rebuild*
