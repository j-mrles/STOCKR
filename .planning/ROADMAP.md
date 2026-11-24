# Roadmap: STOCKR v1.0 AI Trading Intelligence

## Overview

Starting from a working auth/watchlist foundation, this milestone builds a full hybrid ML + LLM trade signal pipeline: fix four existing correctness bugs first, then layer in signal computation (Python), Gemini reasoning (.NET), an approval dashboard (Angular), real order execution (Python + .NET), and finally automated scheduling — each phase verified before the next is started.

## Phases

**Phase Numbering:**
- Integer phases (1, 2, 3): Planned milestone work
- Decimal phases (2.1, 2.2): Urgent insertions (marked with INSERTED)

Decimal phases appear between their surrounding integers in numeric order.

- [ ] **Phase 1: Bug Fixes** - Eliminate four correctness blockers that would corrupt every downstream feature
- [ ] **Phase 2: Signal Engine** - Python service computes all technical indicators and sentiment per watchlist symbol
- [ ] **Phase 3: Recommendation & Reasoning** - .NET persists signals and uses Gemini to generate structured Buy/Hold/Sell recommendations
- [ ] **Phase 4: Approval Dashboard** - Angular UI lets the user see, inspect, and approve or reject recommendations before any order runs
- [ ] **Phase 5: Order Execution** - Approved trades actually place market orders via robin_stocks through the Python auth service
- [ ] **Phase 6: Scheduler & Automation** - Daily pre-market pipeline runs automatically; keepalive prevents Render spin-down

## Phase Details

### Phase 1: Bug Fixes
**Goal**: Eliminate four correctness bugs that silently break multi-user data isolation, logging, and order state before any new feature code is written.
**Depends on**: Nothing (first phase)
**Requirements**: FIX-01, FIX-02, FIX-03, FIX-04
**Success Criteria** (what must be TRUE):
  1. TradingGuardrails queries and records daily spend under the authenticated user's ID, not "default" — two different logged-in users have independent daily limits
  2. RobinhoodOAuthService stores and retrieves tokens under the authenticated user's numeric ID — connecting Robinhood as user "1" does not leave a token under "default"
  3. Calling the ExecuteTrade endpoint with a valid symbol creates a Pending recommendation record in the database instead of returning a fake success with no DB write
  4. All caught exceptions in AgentController, RobinhoodOAuthService, and RobinhoodAuthController emit structured log entries via ILogger<T> that appear in Render's log stream
**Plans:** 2 plans
Plans:
- [x] 01-01-PLAN.md — Fix TradingGuardrails user isolation + create TradeRecommendation entity + rewrite ExecuteTrade
- [x] 01-02-PLAN.md — Fix RobinhoodOAuthService user isolation + replace Console.WriteLine with ILogger<T>

### Phase 2: Signal Engine
**Goal**: The Python auth service computes a full set of technical indicators and a news sentiment score for every symbol on the user's watchlist and returns a structured signal payload.
**Depends on**: Phase 1
**Requirements**: SIG-01, SIG-02, SIG-03, SIG-04, SIG-05
**Success Criteria** (what must be TRUE):
  1. Calling POST /signals/compute with a list of symbols returns RSI, MACD, Bollinger Bands upper/lower/mid, EMA-20, EMA-50, SMA-50, SMA-200 for each symbol using 250 bars of OHLCV data
  2. The response includes volume z-score (anomaly) and 5-day and 20-day price momentum (rate of change) for each symbol
  3. The response includes a VADER-based sentiment score for each symbol derived from TheNewsAPI headlines with a 48-hour lookback window
  4. Each symbol in the response carries a composite signal score; the payload is ordered from highest to lowest composite score
  5. Any symbol for which the 250-bar minimum or NaN guard fails is returned with signal: "insufficient_data" rather than silently producing zeroed indicators
**Plans:** 3 plans
Plans:
- [x] 02-01-PLAN.md — Core signal functions: test infrastructure, indicators, volume z-score, momentum, data guards
- [x] 02-02-PLAN.md — Sentiment scoring (VADER + TheNewsAPI) and composite signal scoring with normalization
- [x] 02-03-PLAN.md — POST /signals/compute endpoint wire-up, integration tests, Dockerfile update
**UI hint**: no

### Phase 3: Recommendation & Reasoning
**Goal**: The .NET backend calls the Python signal engine, feeds the results to Gemini 2.5 Flash via Semantic Kernel, and persists structured Buy/Hold/Sell recommendations with expiry to the database.
**Depends on**: Phase 2
**Requirements**: REC-01, REC-02, REC-03, REC-04, REC-05
**Success Criteria** (what must be TRUE):
  1. For each symbol processed, the stored recommendation contains an action field that is exactly one of Buy, Hold, or Sell and a strength field that is exactly one of Strong, Moderate, or Weak
  2. The stored recommendation's evidence field contains text that quotes at least one specific signal value from the input (e.g., mentions "RSI" with an actual number) — a response with generic text is rejected and retried once
  3. The stored recommendation contains a one-sentence plain-English reasoning field that a non-technical user can read and understand
  4. The stored recommendation contains a risk_level field that is exactly one of Low, Medium, or High
  5. Every recommendation record has a GeneratedAt timestamp and an ExpiresAt timestamp set to GeneratedAt + 4 hours or the next market close, whichever is sooner — the GET /api/recommendations endpoint returns only non-expired records
**Plans:** 3 plans
Plans:
- [x] 03-01-PLAN.md — Domain entity, DTOs, interfaces, repository, signal client, expiry helper, EF migration, unit tests
- [x] 03-02-PLAN.md — RecommendationService with Gemini integration, validation, evidence retry
- [x] 03-03-PLAN.md — RecommendationsController endpoints, DI wiring, full build verification

### Phase 4: Approval Dashboard
**Goal**: Users can see all pending trade recommendations as expandable cards, review the full signal breakdown and Gemini's reasoning, and approve or reject before any order is placed.
**Depends on**: Phase 3
**Requirements**: DASH-01, DASH-02, DASH-03, DASH-04, DASH-05, DASH-06
**Success Criteria** (what must be TRUE):
  1. The /approvals route renders one card per pending recommendation; each card shows symbol, verdict (Buy/Hold/Sell), strength, one-sentence reasoning, and risk level without requiring any interaction
  2. Expanding a card reveals the full signal breakdown: RSI, MACD, Bollinger Band position, EMA/SMA values, volume anomaly, momentum, and sentiment score
  3. Each card displays how long ago the recommendation was generated and when it expires; cards for expired recommendations are visually distinct and cannot be approved
  4. Each card has Approve and Reject buttons with equal visual weight and no pre-selected default; clicking either requires an explicit confirmation step ("You are about to place a market buy order for AAPL. Confirm?") before any action is taken
  5. An "Analyze now" button on the dashboard triggers a new analysis run, is debounced to prevent rapid re-triggering, and shows the timestamp of the last completed run
**Plans:** 3 plans
Plans:
- [x] 04-01-PLAN.md — Backend: IndicatorsJson persistence, enriched DTO, approve/reject stub endpoints, tests
- [x] 04-02-PLAN.md — Frontend: RecommendationsService, ApprovalsComponent with accordion cards, signal breakdown, confirmation flow, Analyze Now
- [ ] 04-03-PLAN.md — Human verification checkpoint for visual and functional correctness
**UI hint**: yes

### Phase 5: Order Execution
**Goal**: Approving a recommendation actually places a market order via robin_stocks through the Python auth service, with idempotency guards and a full audit trail on every attempt.
**Depends on**: Phase 4
**Requirements**: ORD-01, ORD-02, ORD-03, ORD-04
**Success Criteria** (what must be TRUE):
  1. Approving a Buy recommendation results in a market buy order appearing in the user's Robinhood account; the returned Robinhood order ID is stored on the recommendation record and displayed to the user
  2. Before any order is submitted, the system calls get_equity_tradability for the symbol and aborts with a clear error message if the security is not tradable — the user sees the rejection reason in the UI
  3. Clicking Approve twice on the same recommendation (or submitting concurrent requests) results in exactly one order being placed; the second attempt is a no-op that returns the already-recorded order ID
  4. Every execution attempt — whether successful, rejected by preflight, rejected by Robinhood, or errored — is written to the audit log with outcome, symbol, user ID, and timestamp; no attempt is silently lost
**Plans:** 3 plans
Plans:
- [x] 05-01-PLAN.md — Python auth_service: POST /orders/execute with tradability preflight + pytest tests
- [x] 05-02-PLAN.md — .NET backend: IPythonOrderService, OrderAttempt entity, ApproveAndExecuteAsync, idempotency guard, EF migration, xUnit tests
- [x] 05-03-PLAN.md — Angular UI: approve response handling, order ID display, inline error zone, submitting guard

### Phase 6: Scheduler & Automation
**Goal**: The full analysis pipeline runs daily before market open via an external cron trigger, and a keepalive ping prevents the Render container from sleeping during active hours.
**Depends on**: Phase 5
**Requirements**: SCHED-01, SCHED-02
**Success Criteria** (what must be TRUE):
  1. A POST to the secret-keyed /api/signals/run endpoint triggers the full pipeline (signal computation → Gemini reasoning → recommendation persistence) for all users with active watchlists, returns 202 Accepted immediately, and runs the pipeline in a background task — cron-job.org is configured to call this endpoint at 8:30 AM ET on market days
  2. A GET /health ping called every 10 minutes via cron-job.org returns 200 and prevents the Render container from spinning down; backend logs confirm the container stays warm through a full trading day without a cold-start restart
**Plans:** 1 plan
Plans:
- [ ] 06-01-PLAN.md — SignalsController with secret-keyed POST /api/signals/run, GET /health liveness endpoint, unit tests

## Progress

**Execution Order:**
Phases execute in numeric order: 1 -> 2 -> 3 -> 4 -> 5 -> 6

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. Bug Fixes | 0/2 | Planning complete | - |
| 2. Signal Engine | 0/3 | Planning complete | - |
| 3. Recommendation & Reasoning | 0/3 | Planning complete | - |
| 4. Approval Dashboard | 0/3 | Planning complete | - |
| 5. Order Execution | 0/3 | Planning complete | - |
| 6. Scheduler & Automation | 0/1 | Planning complete | - |
