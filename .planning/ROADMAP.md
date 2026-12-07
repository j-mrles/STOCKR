# Roadmap: STOCKR

## Milestones

- [x] **v1.0 AI Trading Intelligence** — Phases 1-6 (shipped 2026-11-24) — [archive](.planning/milestones/v1.0-ROADMAP.md)

## Phases

<details>
<summary>✅ v1.0 AI Trading Intelligence (Phases 1-6) — SHIPPED 2026-11-24</summary>

- [x] Phase 1: Bug Fixes (2/2 plans) — completed 2026-11-23
- [x] Phase 2: Signal Engine (3/3 plans) — completed 2026-11-23
- [x] Phase 3: Recommendation & Reasoning (3/3 plans) — completed 2026-11-23
- [x] Phase 4: Approval Dashboard (2/2 plans) — completed 2026-11-24
- [x] Phase 5: Order Execution (3/3 plans) — completed 2026-11-24
- [x] Phase 6: Scheduler & Automation (1/1 plan) — completed 2026-11-24

</details>

## Progress

| Phase | Milestone | Plans Complete | Status | Completed |
|-------|-----------|----------------|--------|-----------|
| 1. Bug Fixes | v1.0 | 2/2 | Complete | 2026-11-23 |
| 2. Signal Engine | v1.0 | 3/3 | Complete | 2026-11-23 |
| 3. Recommendation & Reasoning | v1.0 | 3/3 | Complete | 2026-11-23 |
| 4. Approval Dashboard | v1.0 | 2/2 | Complete | 2026-11-24 |
| 5. Order Execution | v1.0 | 3/3 | Complete | 2026-11-24 |
| 6. Scheduler & Automation | v1.0 | 1/1 | Complete | 2026-11-24 |

### Phase 7: UI Rebuild

**Goal:** Restyle every page and component of the Angular frontend to follow the "K · Deck" design direction (forest-green app, cream cards, butter-yellow actions, Bricolage Grotesque, 32px radii, one theme; signal deck as the Approvals layout and top of Home) without changing app behavior. Origin reference: the Red Otter design system (C:\Users\javie\Desktop\DEV\red-otter-app\red-otter). Contract: .planning/phases/07-ui-rebuild/07-UI-SPEC.md.
**Requirements**: TBD
**Depends on:** Phase 6
**Plans:** 16/18 plans executed

Plans:
**Wave 1**
- [x] 07-01-PLAN.md — Foundation tracer: branch, mocked Playwright harness, webServer, K tokens/font, global primitives, audit tool

**Wave 2** *(blocked on Wave 1 completion)*
- [x] 07-02-PLAN.md — Shell: header, desktop nav, bottom tab bar, account menu, search no-match, footer
- [x] 07-03-PLAN.md — Accessibility gate: package confirm, @axe-core/playwright 4.14.0, route and overlay axe scans

**Wave 3** *(blocked on Wave 2 completion)*
- [x] 07-04-PLAN.md — Signal deck safety-critical flow: SignalDeckComponent, Approvals host, all states, D-12 tests

**Wave 4** *(blocked on Wave 3 completion)*
- [x] 07-05-PLAN.md — Deck visuals and Approvals page: layout, D-02 animation, phone sticky row, no-shortcut/no-swipe tests

**Wave 5** *(blocked on Wave 4 completion)*
- [x] 07-06-PLAN.md — Home: deck embed, K dashboard sections, Latest news, accessible watchlist modal

**Wave 6** *(blocked on Wave 5 completion)*
- [x] 07-07-PLAN.md — Logged-out pages: Login, Register, Landing (LandDeck)
- [x] 07-08-PLAN.md — Portfolio and Analytics: KPI cards, table cards, keyboard sort, next-step empty states
- [x] 07-09-PLAN.md — News and Trading: segmented tabs, article cards, suggestions and chat panels
- [x] 07-10-PLAN.md — Settings, Learn and the token-themed stock chart

**Wave 7** *(blocked on Wave 6 completion)*
- [x] 07-11-PLAN.md — Phase gate, mocked review harness (D-16), push and open PR

**Wave 8** *(blocked on Wave 7 completion)*
- [x] 07-12-PLAN.md — D-10 human checkpoint and one-way merge to main

**Gap closure (UAT 07-UAT.md, wave 1, parallel)**
- [x] 07-13-PLAN.md — G-07-4: chart loads cancel stale responses and skip identical inputs; one series/label per symbol with 4 and 8 symbols
- [x] 07-14-PLAN.md — G-07-2: Approvals center tab raised as a 56px circle (flex-shrink: 0) with geometry tests on /approvals and /home
- [x] 07-15-PLAN.md — G-07-1: metric-matched Bricolage fallback faces (text + display) so the ticker and nav hold still on font swap

**Gap closure (re-verification 07-VERIFICATION.md, wave 1)**
- [x] 07-16-PLAN.md — WR-01/WR-02/WR-03: chart empty-input branch resets loading and clears series; a failed load retries on the next equal input; overlap test sync fixed

**Gap closure (UI audit 07-UI-REVIEW.md)**
- [ ] 07-17-PLAN.md — G-07-UI-1/G-07-UI-2 (wave 1): Approvals deck card clears the sticky row at 390x844, Home deck row stays in flow on phone, raised Approvals tab gets a deck glyph so only Approve shows the check
- [ ] 07-18-PLAN.md — G-07-UI-3/G-07-UI-4 (wave 2): one-row scrolling chart legend on phone with chip color pinned to line color; score readout sized in ch, A7 sub-44px audit rule and /home touch-target sweep

## Backlog

### Phase 999.1: Follow-up — Phase 07 deferred UAT follow-up: Test 2 (BACKLOG)

**Goal:** Resolve the UAT checkpoint deferred during Phase 07 verification
**Source phase:** 07
**Deferred at:** 2026-12-07 during /gsd-verify-work 07 session completion
**Follow-ups:**
- [ ] Test 2: Right-scale labels clip at the pane bottom when several series share nearly the same price (shared fixture puts AMZN/GOOGL/META/AMD at 100: AMD label missing at 1440, META and AMD missing at 390). Also the TradingView attribution logo overlaps the lowest lines bottom-left. (deferred 2026-12-07)
