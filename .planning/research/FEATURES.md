# Features: Trading Intelligence

**Domain:** Hybrid ML + LLM trade recommendation system with human approval gate
**Project:** STOCKR v1.0 AI Trading Intelligence milestone
**Researched:** 2026-11-23
**Overall confidence:** HIGH (core patterns well-established; Robinhood-specific details MEDIUM)

---

## Signal Engine

### Table Stakes

These are the minimum signals a credible trading intelligence system must compute. Users who have
seen any algorithmic trading tool will expect all of these on day one. Omitting any produces a
recommendation the user cannot trust.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| RSI (14-period) | Standard overbought/oversold oscillator; universally known | Low | 14 is the de facto default period |
| MACD (12/26/9) | Trend direction + momentum crossover; every serious trader expects it | Low | Signal line crossover is the primary trigger |
| Bollinger Bands (20-period, 2 SD) | Price channel for mean-reversion detection; often paired with RSI | Low | Band squeeze indicates volatility compression |
| Simple/Exponential Moving Averages | Trend baseline; needed to contextualize every other indicator | Low | EMA 20/50/200 is the standard trio |
| Volume anomaly detection | Confirm signals; a price move on low volume is untrustworthy | Low | Compare to 20-day average volume |
| News sentiment score per ticker | News routinely moves individual stocks; ignoring it is a liability | Medium | Requires TheNewsAPI integration already in stack |
| Price momentum (rate of change) | Short-term directional pressure; complements RSI/MACD | Low | 5-day and 20-day ROC sufficient |
| Per-stock composite signal score | Single number summarizing all signals; needed to rank the watchlist | Medium | Blend RSI, MACD, volume, momentum into 0–100 score |
| Timestamp of last computation | User must know if signals are stale | Low | Critical for trust — a 3-day-old signal is misleading |

**On data source:** MarketStack is already in the stack for historical OHLCV. All technical indicators
(RSI, MACD, Bollinger Bands, MA, momentum) derive from OHLCV. No additional price data source is needed.
The Python auth service is the right home for signal computation — it already has robin_stocks access
and is the natural place for data-intensive processing.

### Differentiators

These add meaningful value but users won't be surprised if absent in v1.0.

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| FinBERT-style sentiment weighting | Weights recent news more heavily via exponential decay; more accurate sentiment | High | External model dependency; overkill for v1 — simple positive/negative/neutral scoring from TheNewsAPI is sufficient |
| Signal regime detection | Classify market as trending vs. mean-reverting; adjust indicator weights accordingly | High | Requires more market data than watchlist stocks provide |
| Cross-stock correlation context | Flag when a signal is likely sector-driven vs. stock-specific | High | Requires fetching sector peer data |
| Historical signal accuracy tracking | Record past signals + outcomes; show user which signals have been reliable | Medium | Useful but needs production history to build |
| Confidence interval per signal | Show uncertainty range, not just point estimate | Medium | Research shows confidence scores improve user trust significantly |

**Recommendation for v1.0:** Implement the composite score as a simple weighted average of normalized
indicator values. Document weights as configurable constants. Skip FinBERT and regime detection.

### Anti-features

| Anti-Feature | Why Avoid | What to Do Instead |
|--------------|-----------|-------------------|
| Real-time streaming signal updates | MarketStack free tier doesn't support streaming; daily signals match daily Robinhood trading cadence | Run once pre-market; allow manual refresh |
| Training a custom ML model | Not enough per-user trade history to generalize; random noise looks like a model | Use computed indicators as features; let Gemini reason over them |
| Signals for every stock on Robinhood | Unnecessary scope; user's watchlist is the working set | Compute only for watchlist stocks |
| Automated signal-to-order pipeline with no human step | Directly contradicts project design philosophy (human in the loop is intentional) | Always route through approval dashboard |
| Black-box composite score with no breakdown | Users won't approve trades they can't understand | Show individual indicator contributions alongside the composite score |

---

## Recommendation & Reasoning

### Table Stakes

The recommendation layer is where ML signals become actionable. These are the minimum viable
outputs a user must see to make an informed approval decision.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Structured Buy / Hold / Sell verdict | The fundamental output; every trading tool produces one | Low | Must be a strict enum, not freeform text |
| One-sentence summary of reasoning | "If a recommendation cannot be explained in one sentence, it is not ready for the interface" (fintech UX research) | Low | Surfaces from Gemini prompt |
| Supporting evidence per signal | Show which indicators drove the verdict; don't hide the inputs | Medium | Present as a bullet list: "RSI at 28 (oversold), MACD bullish crossover on 2026-11-22" |
| Confidence level (High / Medium / Low) | Signals are probabilistic; presenting them as certain damages trust when wrong | Low | Gemini can self-report confidence; validate it isn't always "High" |
| Risk flag when confidence is low | Explicitly warn when signals are weak or contradictory | Low | Add a visual callout, not just text |
| Suggested position size or action scope | "Buy X shares" is more actionable than "Buy" | Medium | Derive from portfolio balance and guardrails; Robinhood guardrails already cap daily spend |
| Stale data warning | If signals are older than N hours, the recommendation is suspect | Low | Surface the timestamp from signal engine |

**On Gemini prompt design:** Feed signals as a structured JSON object, not free text. Gemini 2.5 Flash
supports function calling / structured output — use it to enforce the Buy/Hold/Sell enum and confidence
field. Research confirms structured output with function calling is the standard approach for LLM trading
agents in 2026. Freeform text responses create parsing brittleness.

**On non-determinism:** A research paper from August 2026 found that the same LLM prompt run 360 times
on the same stock produced inconsistent signals. Use temperature=0 or near-zero for trading recommendations
to minimize this. Flag this as a known limitation in the UI.

### Differentiators

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| Multi-scenario reasoning | Gemini presents bull case + bear case, then renders a verdict | Medium | Improves trust; forces Gemini to consider counterarguments |
| Historical accuracy badge | "This signal pattern was correct 7 of the last 10 times" | High | Requires tracking approved/rejected outcomes over time |
| News-to-signal attribution | Cite specific news headlines that influenced the sentiment score | Medium | TheNewsAPI provides titles; link them in reasoning output |
| Comparison to portfolio context | "You already hold 15% in tech; adding NVDA increases concentration risk" | Medium | Requires portfolio position data from Robinhood sync |

**Recommendation for v1.0:** Implement multi-scenario reasoning (bull/bear case) in the initial Gemini
prompt. It costs one prompt call and meaningfully improves the quality of reasoning. Skip historical
accuracy tracking until signals have been running in production.

---

## Approval Dashboard

### Table Stakes

The approval dashboard is the most user-facing component. These patterns are established by fintech
research and human-in-the-loop agent design literature as non-negotiable for user trust.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Pending recommendations list | The primary view; shows all items awaiting decision | Low | Cards work better than table rows — each card contains full context |
| Per-recommendation detail expand | Full signal breakdown + Gemini reasoning in one place | Low | Avoid modal-only patterns; inline expansion is faster |
| Approve / Reject action per recommendation | The core interaction; must be explicit, not ambiguous | Low | Two distinct buttons with clear visual differentiation |
| Confirmation step before approval | Research confirms: redundant confirmation for high-stakes actions is required | Low | "You are about to place a market buy order for AAPL. Confirm?" — not just a toast |
| Reject with reason (optional) | Gives user a feedback mechanism; can inform future signals | Low | Dropdown reasons (Too risky / Wrong timing / Already have position / Other) |
| Recommendation age indicator | Surface when a recommendation was generated; old ones should be dismissed or re-evaluated | Low | Show relative time ("Generated 4 hours ago") |
| Dismissed / expired state | Recommendations older than market close should auto-expire | Low | Pre-market signals that were not acted on by market open are invalid for that day |
| Status after approval | Show "Order submitted — pending Robinhood confirmation" then "Executed" or "Failed" | Low | Critical for trust — user must know the outcome |
| Manual "Analyze now" trigger | User can run analysis outside the scheduled window | Low | Single button on dashboard; debounce to prevent spam; show last-run timestamp |
| Analysis running state | Spinner/progress indicator while signals are being computed | Low | Signal computation + Gemini call takes 5-30 seconds; silence = broken feeling |

**On approval gate design:** Approval is meaningful only when the user can decline without penalty.
The UI must never design toward auto-approval (e.g., defaulting to "Approve" button, using timers,
or making rejection require extra steps). Both buttons should be equally accessible.

**On pending queue design:** At watchlist scale (5-20 stocks), all recommendations fit in a single
scrollable page. No pagination needed in v1.0. If the user has 10 symbols, they will see at most 10
pending cards. This is a manageable cognitive load.

### Differentiators

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| Bulk approve with summary | For users who trust the system and want efficiency | Medium | Show a summary modal: "3 Buy orders totaling $450. Confirm all?" |
| Edit before approve | Modify quantity or order type (market vs limit) before confirming | High | Requires passing modified parameters back to execution layer |
| Priority sort (highest confidence first) | Surface the most actionable recommendations at top | Low | Simple sort by confidence score |
| Portfolio impact preview | "After this trade, your AAPL allocation would be 12%" | Medium | Requires current position data from Robinhood sync |
| Push notification for new recommendations | Notify user when daily analysis completes | High | Requires PWA or email notification infrastructure |
| Decision history view | Archive of past approved/rejected recommendations with outcomes | Medium | Valuable for trust-building; deferred until execution is working |

**Recommendation for v1.0:** Implement priority sort and portfolio impact preview early — both have
high trust value relative to implementation cost. Defer bulk approve, edit-before-approve, and
notifications until v1.1.

---

## Order Execution

### Table Stakes

Order execution closes the gap between approval and actual Robinhood action. The existing
`ExecuteTrade` stub logs trades but never places them. These features are the minimum needed to
make the approval step meaningful.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Market order placement via robin_stocks | The minimum viable execution; market orders are simpler than limit orders | Medium | robin_stocks `order_buy_market()` / `order_sell_market()` — routed through Python auth service |
| Order confirmation from Robinhood | Capture the Robinhood order ID and status after placement | Medium | robin_stocks returns order response; persist to database |
| Failure handling with user notification | If Robinhood rejects the order, user must know immediately | Medium | Do not silently fail; surface error in dashboard status |
| Idempotency guard | Do not place the same order twice if approval is double-submitted | Low | Check for existing pending order for the same symbol before placing |
| Trade audit log | Record every execution attempt: user ID, symbol, quantity, guardrail result, outcome, timestamp | Low | CONCERNS.md flags this as a missing critical feature; required for debugging |
| Guardrail enforcement before execution | Daily spend limit and watchlist-only restrictions must run before the Robinhood call | Low | TradingGuardrails already exists; fix hardcoded "default" user ID bug first (see CONCERNS.md) |

### Notes

**On order routing:** The Python auth service (`auth_service/main.py`) is the only path that works
for Robinhood order placement because robin_stocks requires Python. The C# backend must call the
Python service via HTTP, the same pattern already used for portfolio sync. This is the correct
architecture — do not attempt to replicate order placement in C#.

**On order types:** Start with market orders only. Limit orders require a price target, which adds
complexity to the approval UI (user must set or accept a limit price). Market orders execute
immediately at the current price, which is what a user who just approved a recommendation expects.
Introduce limit orders as a differentiator in a later phase.

**On existing bugs that block execution:** Two issues in CONCERNS.md must be resolved before order
execution is reliable:
1. `TradingGuardrails` hardcodes `"default"` user ID — daily limits are shared across all users.
   This must be fixed before execution or guardrails are meaningless.
2. `RobinhoodOAuthService` stores tokens with `UserId = "default"` — token lookup will fail for
   any user trying to execute a real order. This must be resolved alongside the guardrails fix.

**On retry and failure recovery:** A failed order should be surfaced in the dashboard as "Execution
failed — [reason]" with an option to retry or dismiss. CONCERNS.md flags the absence of a retry
queue as a missing critical feature. For v1.0, manual retry (re-approve the recommendation) is
sufficient. Automated retry queue is a v1.1 concern.

**On fractional shares:** robin_stocks supports fractional share orders. This matters if the
recommended position size is calculated in dollar amounts rather than whole shares. The signal
engine and recommendation layer should output dollar amounts (e.g., "Buy $100 of AAPL") and
execution should derive share quantity, handling fractional shares natively.

---

## Feature Dependencies

```
MarketStack historical OHLCV
  → RSI, MACD, Bollinger Bands, MA, Momentum signals
  → Volume anomaly (requires 20-day volume average)

TheNewsAPI headlines per ticker
  → News sentiment score

RSI + MACD + Bollinger Bands + Volume + Sentiment + Momentum
  → Composite signal score
  → Gemini prompt input

Gemini structured output (Buy/Hold/Sell + confidence + reasoning)
  → Approval dashboard card

User approval action
  → Guardrail validation (fix "default" userId bug first)
  → Python auth service order placement
  → Robinhood order ID returned
  → Dashboard status update (Executed / Failed)
```

**Critical path dependency:** The guardrails user ID bug and the OAuth token user ID bug (both documented
in CONCERNS.md) must be fixed before order execution ships. If they ship unfixed, the system will
silently accept trades without enforcing per-user limits and will fail to retrieve the correct
Robinhood token at execution time.

---

## MVP Recommendation

Prioritize:
1. Signal engine for watchlist stocks (RSI, MACD, volume, momentum, sentiment) — foundation everything builds on
2. Composite score + Gemini Buy/Hold/Sell with structured output — makes signals actionable
3. Approval dashboard with pending cards, Approve/Reject, confirmation step — user-facing trust layer
4. Market order execution via Python auth service — closes the stub gap
5. Trade audit log — required for debugging execution issues in production

Defer:
- Limit order types — market orders sufficient for v1.0
- Push notifications — high infrastructure cost, low v1 value
- Historical accuracy tracking — needs production history to be useful
- Bulk approve — premature optimization at watchlist scale
- FinBERT sentiment model — simple TheNewsAPI sentiment sufficient

---

## Sources

- Algorithmic trading signal standards: https://www.clearedge.trading/post/algorithmic-trading-signals-automation-guide
- Hybrid ML + LLM trading (RSI, MACD, Bollinger Bands, FinBERT): https://arxiv.org/html/2601.19504v1
- LLM structured output for trading signals: https://arxiv.org/html/2605.06024v1
- LLM non-determinism in trading (360-run study): https://jiripik.com/2026/08/09/one-prompt-one-stock-360-runs/
- Human-in-the-loop approval patterns: https://www.agentic-patterns.com/patterns/human-in-loop-approval-framework/
- Fintech UX approval flows: https://www.stan.vision/journal/fintech-ux-in-2026-what-users-expect-from-modern-financial-products
- Fintech UX best practices 2026: https://www.eleken.co/blog-posts/fintech-ux-best-practices
- robin_stocks API documentation: https://robin-stocks.readthedocs.io/en/latest/robinhood.html
- Robinhood API overview: https://algotrading101.com/learn/robinhood-api-guide/
