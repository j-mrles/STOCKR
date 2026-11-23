# Requirements: STOCKR

**Defined:** 2026-11-23
**Core Value:** The AI analyzes your watchlist and tells you when and why to trade — you stay in control by approving before anything executes.

## v1.0 Requirements

### Bug Fixes (Blockers)

- [ ] **FIX-01**: TradingGuardrails uses the authenticated user ID, not hardcoded "default"
- [ ] **FIX-02**: RobinhoodOAuthService uses the authenticated user ID, not hardcoded "default"
- [ ] **FIX-03**: ExecuteTrade creates a Pending recommendation instead of returning fake success
- [ ] **FIX-04**: Controllers and services use ILogger<T> instead of Console.WriteLine

### Signal Engine

- [ ] **SIG-01**: User's watchlist stocks have RSI, MACD, Bollinger Bands, EMA/SMA computed daily
- [ ] **SIG-02**: User's watchlist stocks have volume anomaly and price momentum computed daily
- [ ] **SIG-03**: User's watchlist stocks have news sentiment score (VADER, 48hr lookback) computed daily
- [ ] **SIG-04**: Each symbol receives a composite signal score that ranks the watchlist by opportunity
- [ ] **SIG-05**: Signal computation requests 250 bars minimum with NaN guards — returns insufficient_data if guards fail

### Recommendation & Reasoning

- [ ] **REC-01**: Gemini produces a Buy/Hold/Sell verdict with Strong/Moderate/Weak strength per symbol
- [ ] **REC-02**: Gemini's response includes an evidence field quoting specific signal values from the input
- [ ] **REC-03**: Gemini's response includes a one-sentence plain-English reasoning summary
- [ ] **REC-04**: Gemini's response includes a Low/Medium/High risk level
- [ ] **REC-05**: Recommendations are stored with expiry (GeneratedAt + 4hrs or market close, whichever first)

### Approval Dashboard

- [ ] **DASH-01**: User sees pending recommendations as cards (one per symbol) on a dedicated dashboard
- [ ] **DASH-02**: User can expand a recommendation card to see the full signal breakdown (RSI, MACD, sentiment, etc.)
- [ ] **DASH-03**: Each card shows the recommendation age and expiry time
- [ ] **DASH-04**: User can approve or reject a recommendation (equal-weight buttons, no default)
- [ ] **DASH-05**: Approval requires an explicit confirmation step before any order is placed
- [ ] **DASH-06**: User can manually trigger analysis with an "Analyze now" button (debounced, shows last-run timestamp)

### Order Execution

- [ ] **ORD-01**: Approved trades place a market order via robin_stocks through the Python auth service
- [ ] **ORD-02**: Order placement performs a tradability preflight check before submitting
- [ ] **ORD-03**: Order submission is idempotent — a double-approve is a no-op
- [ ] **ORD-04**: Every execution attempt is logged with outcome, symbol, user ID, and timestamp

### Scheduler

- [ ] **SCHED-01**: Analysis pipeline runs daily pre-market via cron-job.org calling a secret-keyed endpoint
- [ ] **SCHED-02**: A keepalive ping calls GET /health every 10 minutes to prevent Render container sleep

## Future Requirements

### v1.1

- Limit order support (requires price target input in approval UI)
- Bulk approve/reject for all recommendations
- Decision history view (past approvals, rejections, outcomes)
- Historical accuracy tracking (how often did Gemini's recommendations pan out?)
- Push / email notifications when new recommendations are ready
- FinBERT sentiment upgrade (currently deferred — adds 400MB to Docker image)

### v1.2

- Portfolio-level risk analysis (not just per-symbol)
- Sector momentum signals
- Earnings calendar integration

## Out of Scope

| Feature | Reason |
|---------|--------|
| Autonomous trading (no approval) | Safety-first; human in the loop is intentional for v1 |
| Limit orders | Increases approval UI complexity significantly — defer to v1.1 |
| Multi-account support | Single Robinhood account per user is sufficient |
| Real-time streaming prices | Daily signals are sufficient; streaming adds infrastructure cost |
| Custom ML model training | Insufficient per-user data; computed indicators are more reliable |
| Mobile app | Web-first |
| FinBERT sentiment | Adds 400MB to Docker image; VADER + Gemini reasoning is sufficient |

## Traceability

Which phases cover which requirements. Updated during roadmap creation.

| Requirement | Phase | Status |
|-------------|-------|--------|
| FIX-01 | Phase 1 | Pending |
| FIX-02 | Phase 1 | Pending |
| FIX-03 | Phase 1 | Pending |
| FIX-04 | Phase 1 | Pending |
| SIG-01 | Phase 2 | Pending |
| SIG-02 | Phase 2 | Pending |
| SIG-03 | Phase 2 | Pending |
| SIG-04 | Phase 2 | Pending |
| SIG-05 | Phase 2 | Pending |
| REC-01 | Phase 3 | Pending |
| REC-02 | Phase 3 | Pending |
| REC-03 | Phase 3 | Pending |
| REC-04 | Phase 3 | Pending |
| REC-05 | Phase 3 | Pending |
| DASH-01 | Phase 4 | Pending |
| DASH-02 | Phase 4 | Pending |
| DASH-03 | Phase 4 | Pending |
| DASH-04 | Phase 4 | Pending |
| DASH-05 | Phase 4 | Pending |
| DASH-06 | Phase 4 | Pending |
| ORD-01 | Phase 5 | Pending |
| ORD-02 | Phase 5 | Pending |
| ORD-03 | Phase 5 | Pending |
| ORD-04 | Phase 5 | Pending |
| SCHED-01 | Phase 6 | Pending |
| SCHED-02 | Phase 6 | Pending |

**Coverage:**
- v1.0 requirements: 26 total
- Mapped to phases: 26
- Unmapped: 0 ✓

---
*Requirements defined: 2026-11-23*
*Last updated: 2026-11-23 after initial definition*
