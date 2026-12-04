---
phase: 07-ui-rebuild
plan: 09
subsystem: ui
tags: [angular, scss, news, trading, chat, accessibility, playwright]
status: complete

requires:
  - phase: 07-ui-rebuild
    provides: "07-01 global primitives (card, chip, segmented, btn-*, field, alert, spinner, page-wrap), mocked Playwright harness, audit tool"
provides:
  - "News in K: segmented Market/Portfolio tabs (role=tablist/tab, aria-selected), 1/2/3-column cream article cards, Try Again error card, next-step empty state, rel=noopener on article links"
  - "Trading in K: Suggestions and Chat cream panels, solid BUY/SELL chips, accessible chat region, trade proposal card, reduced-motion typing dots"
  - "tests/content-pages.spec.ts with 7 mocked tests"
affects: [07-12]

actuals:
  tokens: 9500
  tasks: 2
  commits: 2

plan_head_before: 2137ee81f5e8ca409bca4e04af669df5dd812c5c
plan_head_after: 97af7d7e6fe85397c12e2627e94a988bba95a67f

tech-stack:
  added: []
  patterns:
    - "Side/action chips sit in a child span inside the element that keeps .buy/.sell, so the global .buy/.sell colour never overrides the chip colour"
    - "Chat input uses a .field.field--pill wrapper div around the input (global .field rules are descendant selectors)"
    - "Chat panel is a flex column card with padding 0; .chat-messages is the single scroll region (tabindex 0, role region, aria-live polite)"

key-files:
  created:
    - tests/content-pages.spec.ts
  modified:
    - frontend/src/app/pages/news/news.component.html
    - frontend/src/app/pages/news/news.component.scss
    - frontend/src/app/pages/trading/trading.component.html
    - frontend/src/app/pages/trading/trading.component.scss

key-decisions:
  - "News h1 keeps its existing text 'News & Insights' (UI-SPEC Rule 2: keep every heading); the D-11 selector h1:has-text('News') still matches"
  - "Suggestion action chip colour is driven by s.action.toLowerCase() in the template because the mock (and likely the API) returns 'Buy'/'Sell' capitalised while the old class bindings compared against lowercase"
  - "No TS file was touched; both component diffs against main are empty"

requirements-completed: [UI-A, UI-C, UI-D]

coverage:
  - id: D1
    description: "News shows Refresh secondary button, Market/Portfolio segmented tabs with role=tablist/tab and aria-selected flipping on click, and a card grid of articles; every Read more link has target _blank and rel noopener"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/content-pages.spec.ts#content news renders articles and tabs"
        status: pass
    human_judgment: false
  - id: D2
    description: "News error shows a role=alert card with Try Again; empty feed shows 'No news available at the moment.' then 'Tap Refresh to check again.'"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/content-pages.spec.ts#content news error offers Try Again, #content news empty shows the next step"
        status: pass
    human_judgment: false
  - id: D3
    description: "Trading shows two suggestion cards with solid BUY/SELL chips, Analyze and Dismiss buttons, and a chat region that is aria-live polite, role region and keyboard focusable"
    requirement: UI-A
    verification:
      - kind: e2e
        ref: "tests/content-pages.spec.ts#content trading renders suggestions and chat"
        status: pass
    human_judgment: false
  - id: D4
    description: "A long unbroken assistant reply wraps inside a bubble no wider than 75% of the list with no page overflow; execute-trade is never requested"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/content-pages.spec.ts#content trading chat reply renders"
        status: pass
    human_judgment: false
  - id: D5
    description: "Trade proposal card shows symbol, solid side chip, Approve and Reject; Reject resolves to a neutral REJECTED chip (Approve never clicked)"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/content-pages.spec.ts#content trading trade proposal shows chips and actions @proposal"
        status: pass
    human_judgment: false
  - id: D6
    description: "Trading panels stack (suggestions above chat) at 390 with no horizontal overflow; /news and /trading have no overflow from 360 to 1024"
    requirement: UI-C
    verification:
      - kind: e2e
        ref: "tests/content-pages.spec.ts#content trading stacks below 1024 @390; tests/screens.spec.ts overflow /news and /trading @360/@768/@1024"
        status: pass
    human_judgment: false
  - id: D7
    description: "/news and /trading pass axe at 390 and 1440; a one-off axe run with a trade proposal in the chat (390 and 1440) and the News portfolio tab selected found no violations"
    requirement: UI-D
    verification:
      - kind: e2e
        ref: "tests/a11y.spec.ts#a11y /news @390, @1440, a11y /trading @390, @1440"
        status: pass
    human_judgment: false
  - id: D8
    description: "Both page directories are free of raw colour literals, rem/em sizes and legacy tokens; production build exits 0"
    requirement: UI-D
    verification:
      - kind: command
        ref: "bash tests/tools/audit-k-deck.sh frontend/src/app/pages/trading frontend/src/app/pages/news (audit: clean); npm --prefix frontend run build -- --configuration production (exit 0, Initial total 727.65 kB)"
        status: pass
    human_judgment: false
  - id: D9
    description: "Typing dots are static at .6 opacity under reduced motion and blink otherwise"
    verification: []
    human_judgment: true
    rationale: "Styling is in the SCSS (prefers-reduced-motion block); the typing state is transient and was not asserted by an automated test"
  - id: D10
    description: "Visual polish of both pages at 390 and 1440 (card proportions, chat panel empty state, bubble look)"
    verification: []
    human_judgment: true
    rationale: "Screenshots were reviewed once by eye and look correct; final taste review belongs to the phase UI checkpoint"
---

# Phase 7 Plan 09: News and Trading Summary

**News and Trading are rebuilt on the K surfaces: segmented ARIA tabs, safe external links and recovery states on News, and cream suggestion and chat panels with solid chips, a focusable live chat region and long-text-safe bubbles on Trading, with every handler and label unchanged.**

## Accomplishments

- Tracer (News): tabs became a `role="tablist"` segmented control with `aria-selected` bound to `activeTab()`; article cards are `card card-hover` in a 1/2/3-column grid with 3-line title and summary clamps; the error state is a `role="alert"` card with `Try Again`; the empty state adds `Tap Refresh to check again.`; article links gained `rel="noopener"` (T-07-20). The tracer verify (3 content tests, News screens, overflow and a11y, audit, production build) was run green before expanding; tracer gate in auto-equivalent mode: verified end-to-end, expanding.
- Trading: Suggestions and Chat are cream panels (grid `minmax(320px, 2fr) 3fr` at 1024+, stacked below), suggestion cards have solid BUY/SELL chips with Analyze (`btn-primary--sm`, keeps `btn-approve`) and Dismiss (`btn-ghost`, keeps `btn-dismiss`), the chat list is `aria-live="polite"`, `role="region"`, `tabindex="0"`, `aria-label="Conversation"`, bubbles wrap anywhere within 75%, trade proposals show a solid side chip plus Approve/Reject and resolved status chips, and the typing dots go static at .6 opacity under reduced motion.
- `tests/content-pages.spec.ts`: 7 tests (3 News, 4 Trading). Every test asserts `state.unexpected` is empty; chat POSTs are fulfilled through the mock override helper and Approve is never clicked (T-07-21).

## Task Commits

1. Task 1 (tracer): `282322ec` News in K with segmented tabs, cream article cards and recovery states
2. Task 2: `97af7d7e` Trading in K with suggestion cards, chat panel, proposals and typing indicator

## Deviations from Plan

**1. [Rule 1 - Bug] Suggestion and proposal chips would never colour with lowercase-only comparisons**
- **Found during:** Task 2
- **Issue:** the mock suggestions (matching the API shape) carry `action: 'Buy'`/`'Sell'`, while the existing `[class.buy]`/`[class.sell]` bindings compare against lowercase, so neither class ever applied.
- **Fix:** the new chip class bindings use `s.action.toLowerCase()` and `side.toLowerCase()`; unknown values fall back to `chip--solid-hold`. The old `.buy`/`.sell` bindings stay on the wrapper span (Rule 2, keep classes). Template only, TS untouched.
- **Commit:** `97af7d7e`

**2. [Plan correction] `.article-card` had no `tabindex` today**
- The plan says "keeps `tabindex="0"`", but the original template had none. It was added so each card has the visible focus ring the contract requires; the Read more link remains the keyboard path to the article, and the click handler is unchanged (no button role).
- **Commit:** `282322ec`

**3. Additive items:** a fourth Trading test (`... @proposal`, 7 content tests instead of 6) covers the proposal card and the Reject path; `aria-label="Message"` on the chat input and `aria-hidden` on decorative SVGs; page-header title wrapped in a `div` (global `.page-header` is a flex row); the News h1 text stays `News & Insights` (plan text says h1 "News", but UI-SPEC Rule 2 and the D-11 selector `h1:has-text("News")` are both satisfied).

**Total deviations:** 2 (1 Rule 1, 1 plan correction) plus additive markup. **Impact:** none on scope.

## Verification Results

| Check | Result |
|---|---|
| `PW_PORT=4209 npx playwright test tests/content-pages.spec.ts tests/screens.spec.ts tests/a11y.spec.ts -g "content \|/trading @\|/news @"` | 21 passed |
| `bash tests/tools/audit-k-deck.sh frontend/src/app/pages/trading frontend/src/app/pages/news` | `audit: clean` |
| `npm --prefix frontend run build -- --configuration production` | exit 0, 500 kB budget `Warning:` only (Initial total 727.65 kB) |
| `git diff main` on news.component.ts and trading.component.ts | empty |
| One-off axe (throwaway spec, removed): Trading with proposal at 390 and 1440, News portfolio tab | no violations |

## Known Stubs

None.

## Threat Flags

None. T-07-20 mitigated (`rel="noopener"` on every article link, asserted by test). T-07-21 mitigated (Trading TS untouched, tests never click Approve, `unexpected` asserted empty). T-07-SC: no package added.

## Self-Check: PASSED

- `news.component.html/.scss`, `trading.component.html/.scss`, `tests/content-pages.spec.ts` exist.
- Commits `282322ec` and `97af7d7e` found on `phase-07-ui-rebuild`; plan commit count measured at 2 from the ledger.
