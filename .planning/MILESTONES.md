# Milestones

## v1.1 UI Rebuild (Shipped: 2026-12-07)

**Delivered:** Full K · Deck visual rebuild of the Angular frontend (signal deck on Approvals and top of Home) with behavior unchanged, merged to production via PR #43 (`fc2f0e1a`).

**Phases completed:** 1 phase (7), 18 plans, 26 tasks
**Timeline:** 2026-12-02 → 2026-12-07 (6 days, 113 phase commits)
**Code:** PR #43 — 53 files, +6,970 / −4,373; gap closures after merge — 19 files, +1,221 / −29
**Verification:** 07-VERIFICATION passed 19/19 · UAT 5/5 · UI review 18/24
**Closeout type:** override_closeout — no milestone audit run; Phase 7 had no formal REQ-IDs (scope recorded in `milestones/v1.1-REQUIREMENTS.md`)
**Known verification overrides:** 11 newly acknowledged, 0 carried forward from a prior close (see STATE.md Deferred Items)

### Known Gaps

- Portfolio sort by Symbol is a no-op (string subtraction → NaN) — deferred from 07-08
- Backlog 999.1 — chart right-scale labels clip when series share a price; TradingView logo overlap
- v1.0 phases 3-6 still have pending human UAT / verification sign-offs (acknowledged)

**Key accomplishments:**
- K design tokens, Bricolage Grotesque and a complete global primitive layer in styles.scss, proven by a backend-free Playwright harness whose mock aborts any request that could place a real order
- K application shell: sticky glass header with lowercase wordmark, desktop text nav with underlined active link, phone/tablet bottom tab bar with a raised yellow Approvals circle, and an account-menu popover that replaces the hamburger overlay, with a no-match search row and a one-row footer
- Human-approved, exact-pinned `@axe-core/playwright@4.14.0` root devDependency plus `tests/a11y.spec.ts`: a WCAG 2.0/2.1 A+AA scan helper proven by two self-tests, with 22 route scans (11 routes at 390 and 1440) and 6 overlay scans registered for later plans to turn green
- SignalDeckComponent now owns the verbatim-moved Approvals approval logic and every UI-SPEC deck state; Approvals hosts it, and 15 mocked Playwright tests prove no order request exists before Confirm and exactly one after.
- The Signal Deck and Approvals page now carry the full K look: a 520px stacked cream card beside a 300px tally at 1440, a D-02 250ms leave/settle animation, and a phone layout whose sticky action row provably clears the raised Approvals tab, backed by 8 new tests (23 deck tests, all passing).
- Home leads with the embedded Signal Deck when signals are pending (once-per-load check), otherwise a Display 40 KPI row; the dashboard, a Latest news block and a fully keyboard-accessible Configure Watchlist modal are all in K tokens.
- Login and Register are stacked cream K cards with recovery lines on error, and Landing is rebuilt to the LandDeck structure with a labelled sample signal card and an aria-expanded menu popover, all axe-clean at 390 and 1440
- Portfolio and Analytics are rebuilt on the K table cards, KPI cards and alerts, with next-step empty states, a recovery line on the Portfolio error, and Holdings headers that sort from the keyboard and announce their direction without aria-sort.
- News and Trading are rebuilt on the K surfaces: segmented ARIA tabs, safe external links and recovery states on News, and cream suggestion and chat panels with solid chips, a focusable live chat region and long-text-safe bubbles on Trading, with every handler and label unchanged.
- Settings, Learn and the shared stock chart are rebuilt on the K surfaces: a 640px Robinhood card with a danger Disconnect, the specified Cancel rename and sign-in/MFA recovery lines, static deep-green Learn cards, and a cream chart whose canvas theme is read once from CSS tokens with an 8-colour CHART_PALETTE, a 360/280px autoSize area, segmented ARIA period tabs and bordered toggle chips.
- Env-gated mocked review browser (`tests/review.spec.ts`), every automated phase gate green, branch pushed and PR #43 open against main with CI and Netlify preview passing.
- PR #43 merged to main as a two-parent merge commit (`fc2f0e1a`) after an explicit human "merge" decision; CI on main is green.
- The shared stock chart now cancels the previous in-flight history request on every new load and skips reloads for content-identical inputs, so each watchlist symbol is drawn once (one line, one dashed projection, one last-value label) at 4 and 8 symbols.
- `flex-shrink: 0` on the Approvals center tab icon restores the 56px circle lifted 15px above the tab bar, pinned by geometry and hit tests on both deck routes.
- Metric-matched local Arial fallback faces (text 400/600/800 plus a display 800 face with size-adjust 88%) cut the Bricolage swap on the hero tickers from about +19% width / 9px baseline jump / 27px nav slide to within -4.2% / 0px / 0.3px, pinned by a swap regression test that proves it measured the fallback first.
- StockChartComponent now ends the spinner and drops stale lines when its input empties (WR-01), and retries a failed load on the next equal input (WR-02); the overlap test syncs on both counts (WR-03).
- Phone Signal Deck card now fully clears the sticky action row on Approvals at 390x844 (16px column and page gaps, 8px top padding), the Home embed keeps its row in flow under the card, and the raised Approvals tab shows a card-stack glyph so the in-deck Approve holds the only check.
- On a 390px phone the 8-symbol chart legend is now one sideways-scrolling row of full-size toggle chips (plot moves up 104px, card 580 -> 476px), chip dots are provably the line colors via a `data-series-colors` probe, the score readout is a `5ch` label, and new audit rule A7 plus a /home sweep keep every control at 44px or more.

---

## v1.0 AI Trading Intelligence (Shipped: 2026-11-24)

**Phases completed:** 6 phases, 15 plans, 13 tasks

**Key accomplishments:**

- Fixed four multi-user data isolation + logging correctness bugs (TradingGuardrails, RobinhoodOAuthService, ExecuteTrade, Console.WriteLine → ILogger)
- Built Python signal engine: RSI, MACD, Bollinger Bands, EMA/SMA, volume z-score, momentum, and VADER news sentiment per watchlist stock
- Wired Gemini 2.5 Flash via Semantic Kernel to produce structured Buy/Hold/Sell recommendations with evidence, reasoning, and risk levels stored with market-aware expiry
- Shipped Angular approval dashboard with expandable signal breakdowns, expiry display, and inline confirmation flow before order placement
- Implemented Robinhood order execution pipeline with tradability preflight, idempotency guard, and full audit log on every attempt
- Added secret-keyed POST /api/signals/run cron trigger + GET /health keepalive for daily automated pre-market pipeline

---
