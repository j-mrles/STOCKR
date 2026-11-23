# Pitfalls: ML + LLM Trading Intelligence

**Domain:** AI-powered trading signals added to existing stock app
**Researched:** 2026-11-23
**Stack:** Angular 17 / ASP.NET Core 10 / Python FastAPI / SQLite / Gemini 2.5 Flash / robin_stocks

---

## Must Fix First (blockers)

These four bugs exist today and will silently break every new feature if not addressed before ML/LLM work begins.

### Blocker 1: TradingGuardrails Hardcoded "default" UserId

**Location:** `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs` lines 35, 48

**What breaks:** `ValidateTradeAsync` reads daily spending limits for `UserId == "default"` regardless of who is logged in. `RecordTradeAsync` is called from `AgentController.ExecuteTrade` with the literal string `"default"` (line 80 of AgentController). Result: every user shares one spending bucket, all guardrail checks are meaningless in a multi-user context, and ML-triggered recommendations will record against the wrong user.

**Fix required before:** Any phase that writes trade recommendations or records approvals to the database.

**Prevention:** Inject `ICurrentUserService` into `TradingGuardrails`. Replace hardcoded `"default"` with `_currentUser.GetUserId()` in both methods. Pass the authenticated user ID from `AgentController` through to `RecordTradeAsync`.

---

### Blocker 2: RobinhoodOAuthService Hardcoded "default" UserId

**Location:** `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` lines 18, 109, 141, 187, 207, 214

**What breaks:** Every method (`ExchangeCodeAsync`, `RefreshTokenAsync`, `GetValidTokenAsync`, `IsConnectedAsync`, `DisconnectAsync`) looks up tokens by `UserId == "default"`. When the ML/LLM signal engine calls `GetValidTokenAsync` to place a live order, it will find the token stored under `"default"` but the authenticated user's ID is numeric (e.g., `"1"`). If the user re-linked after the multi-user migration, their token is stored under `"1"` and `GetValidTokenAsync` returns null — order placement fails silently.

**Fix required before:** Any phase that calls Robinhood to place orders or fetch portfolio data for signal computation.

**Prevention:** Pass current user ID through OAuth state parameter. In the callback, retrieve user ID from state and store token under the authenticated user ID. All five `DefaultUserId` usages must resolve through `ICurrentUserService`.

---

### Blocker 3: ExecuteTrade Returns False Success Without Placing Orders

**Location:** `backend/src/Stockr.Api/Controllers/AgentController.cs` lines 75-90

**What breaks:** The controller returns `{"status": "submitted", "message": "Trade submitted to Robinhood for execution."}` but no order is ever sent to Robinhood. If the approval dashboard is built on top of this endpoint, approved trades will silently evaporate. The user will see "submitted" and check Robinhood to find nothing was placed.

**Fix required before:** Phase that closes the ExecuteTrade stub and adds real order placement.

**Prevention:** The TODO comment identifies the fix: call `review_equity_order` then `place_equity_order` via the Robinhood MCP. Do not build the approval UI on top of this endpoint until the actual order call is wired in — otherwise the entire approval flow teaches the user to trust a signal that does nothing.

---

### Blocker 4: Console.WriteLine in Exception Handlers Swallows Production Errors

**Location:** `AgentController.cs` lines 42, 94; `RobinhoodOAuthService.cs` lines 96, 166, 238, 269; `RobinhoodAuthController.cs` lines 67, 107

**What breaks:** On Render, stdout from containers is not guaranteed to persist across restarts. When an ML signal computation or Gemini call throws an exception, the error is logged to stdout and execution continues — returning a generic "please try again" to the caller. There is no stack trace, no exception type, no request context. Debugging a Robinhood 429 rate-limit error or a Semantic Kernel serialization failure becomes impossible.

**Fix required before:** Any phase that adds new exception-throwing code paths (ML compute, Gemini calls, order placement).

**Prevention:** Inject `ILogger<T>` into all controllers and services. Replace every `Console.WriteLine(ex.Message)` with `_logger.LogError(ex, "descriptive context here")`. This preserves the full stack trace and feeds Render's structured log viewer.

---

## Data Quality Traps

### Trap 1: Indicator Warm-Up Starvation Returns NaN or Zero

**What goes wrong:** RSI requires 14 periods, MACD requires 26 periods, Bollinger Bands require 20 periods. If MarketStack returns fewer candles than the longest lookback needed, pandas-ta or ta-lib silently emits NaN for the initial rows. Code that doesn't guard for NaN converts it to 0.0 or False, producing a "neutral" or "strong buy" signal from no data at all. A scheduler running pre-market on Monday after a holiday weekend compounds this — only 3-4 prior candles may be in the response window.

**Consequences:** Garbage ML signal fed to Gemini. Gemini receives RSI=0 and interprets it confidently. The resulting recommendation is based on invented data.

**Prevention:**
- Request at minimum 250 bars of daily OHLCV data per ticker, regardless of indicator lookback. The extra data costs one API call per symbol and eliminates the warm-up problem.
- After computing indicators, assert `df[['rsi','macd','bb_upper']].iloc[-1].notna().all()` before passing to any downstream consumer. If any value is NaN, return a `{"signal": "insufficient_data", "reason": "warm-up period"}` and skip that ticker.
- Never treat NaN as 0. Use `pd.isna()` explicitly.

**Confidence:** HIGH — documented behavior of pandas-ta and TA-Lib with explicit test coverage from referenced sources.

---

### Trap 2: MarketStack Returns Stale or Adjusted Prices Without Warning

**What goes wrong:** MarketStack free tier has a known data-freshness gap: EOD data can lag by 24-48 hours. During earnings season, adjusted close prices can change retroactively as corporate actions are applied. If the signal engine fetches Friday's data on Monday morning and computes RSI from it, the RSI is stale before the market opens.

**Consequences:** Pre-market analysis based on T-1 or T-2 data. Momentum signals that reverse immediately on market open.

**Prevention:**
- Always log the `date` field of the most recent bar returned by MarketStack alongside the computed signals. Surface this timestamp in the recommendation UI so the user can see "signals computed from data as of [date]".
- Add a staleness guard: if the most recent bar date is more than 2 trading days behind `datetime.now()`, emit a `data_stale` warning on the recommendation rather than suppressing it.
- For the daily pre-market run, schedule the job for 8:30 AM ET (after MarketStack typically updates) rather than midnight.

**Confidence:** MEDIUM — MarketStack free tier lag is documented in community reports; retroactive adjustments are exchange-standard behavior.

---

### Trap 3: TheNewsAPI Sentiment Is Article-Count Skewed, Not Signal-Weighted

**What goes wrong:** A single negative earnings miss generates 50 articles; a quiet strong week generates 2 articles. If sentiment is computed as `negative_articles / total_articles`, a ticker with heavy negative press coverage during a one-day event will score low for the entire week. The ML signal then treats a resolved event as an ongoing negative signal.

**Consequences:** Stale sell signals persist for days after the catalyst has passed. Gemini amplifies the signal because it appears numerically consistent.

**Prevention:**
- Weight sentiment by article recency. Articles from the last 24 hours should count more than articles from 3-5 days ago. A simple `weight = 1 / (hours_since_publish + 1)` decay eliminates the stale-event problem.
- Cap the lookback window at 48 hours for the daily signal run. Anything older is not relevant to a pre-market analysis.
- Include article count as a separate feature passed to Gemini, not embedded in the sentiment score. Let Gemini reason about "low confidence due to sparse coverage" rather than treating 2-article positive sentiment the same as 50-article positive sentiment.

**Confidence:** MEDIUM — from general NLP sentiment-for-finance literature and TheNewsAPI documentation patterns.

---

### Trap 4: N+1 Calls to MarketStack Exhaust Free Tier Rate Limits

**What goes wrong:** The auth service already has an N+1 pattern on positions (see CONCERNS.md). The same pattern applied to ML signals — one MarketStack request per watchlist ticker, executed sequentially — will exhaust the free tier's monthly API call budget within days. MarketStack free tier allows 100 requests/month on the entry plan.

**Consequences:** Signals fail silently with 429 or quota exhaustion errors after the first few days of the month. The scheduler continues to "succeed" (HTTP 200 from the endpoint) but all indicator values are NaN or cached stale.

**Prevention:**
- Batch all tickers into a single MarketStack historical request using the `symbols` parameter (comma-separated). One call returns all tickers.
- Cache the raw OHLCV response in SQLite keyed by `(symbol, date)`. The scheduler writes to cache; subsequent manual triggers read from cache for the same trading day.
- Log the remaining quota count from the MarketStack response headers on each call. Alert (via log warning) when below 20 calls remaining.

**Confidence:** HIGH — MarketStack free tier limits are documented; batching is in their API spec.

---

## LLM Reliability Risks

### Risk 1: Gemini Emits Confidence Scores It Cannot Compute

**What goes wrong:** The current `TradingAgentService` prompts Gemini with free-form market commentary and receives a `[TRADE_PROPOSAL]` JSON block. If the new ML signal layer passes a structured prompt like "RSI=72, MACD signal line crossover, sentiment=0.3 — what is your confidence this is a sell?" Gemini will emit a float (e.g., `0.84`) that is statistically meaningless. Research shows LLMs are systematically overconfident in trending market conditions (claiming 0.85 confidence on setups that historically win 58% of the time).

**Consequences:** The approval UI shows a confidence badge. The user over-weights the badge. The recommendation is acted on. The confidence figure was fabricated.

**Prevention:**
- Do not ask Gemini to output a numeric confidence score. Instead, ask it to output a categorical strength: `"strong" | "moderate" | "weak"` with a required `evidence` field that quotes specific signal values from the input.
- Add a programmatic validation step: if Gemini's `evidence` field does not contain a substring from the input signal data (e.g., does not mention "RSI" or the actual value), reject the response and retry once. This is the "evidence-quoting hallucination detector" — cheap and effective.
- Display "based on [date] data, [N] signals" in the UI — not a percentage confidence.

**Confidence:** HIGH — from 2026 research on LLM overconfidence in trading contexts; directly applicable to the STOCKR prompt structure.

---

### Risk 2: Regex-Based JSON Extraction Silently Drops Valid Recommendations

**What goes wrong:** `TradingAgentService` extracts trade proposals by matching `[TRADE_PROPOSAL]...[/TRADE_PROPOSAL]` with a regex. Gemini occasionally wraps responses in markdown code fences, adds extra whitespace, or emits the tags inside a JSON string. The `Regex.Replace` on line 79 removes matched content, but if the tags are malformed, `ExtractTradeProposal` returns null silently — and the caller receives a clean text response with no trade proposal, as if Gemini declined to recommend anything.

**Consequences:** Valid ML-triggered recommendations are silently discarded. The approval dashboard shows zero pending recommendations even though the signal engine fired.

**Prevention:**
- Migrate from regex-parsed custom tags to Gemini's structured output / function calling (JSON schema mode). Pass the expected schema directly in the request. Gemini 2.5 Flash supports structured output — this eliminates the parsing layer entirely.
- Until structured output is implemented, add a fallback parser that searches for the first `{` and last `}` in the response after the TRADE_PROPOSAL tag fails. Log a warning when the fallback activates.
- Add a test that sends a response with markdown-wrapped tags and verifies it parses correctly.

**Confidence:** HIGH — the regex extraction pattern is visible in the codebase; Gemini structured output is a documented feature.

---

### Risk 3: ChatHistory Grows Unbounded and Corrupts Signal Context

**What goes wrong:** `TradingAgentService._chatHistory` is an instance variable on a service registered as a singleton or scoped service. Each call to `ChatAsync` appends to the same history. After several daily runs, the history includes stale market data from previous sessions. Gemini receives context from last week's analysis and may anchor its current recommendation to outdated signals.

**Consequences:** Recommendation reasoning references conditions from days ago. Signal inputs from the current run are diluted by historical noise.

**Prevention:**
- For the scheduled ML signal run, do not use `ChatAsync` with shared history. Create a fresh `ChatHistory` per analysis invocation.
- The existing `GetSuggestionsAsync` already does this correctly (creates a local `suggestionsHistory`). The new ML signal analysis should follow the same pattern.
- Explicitly pass all signal data as a system message in the fresh history, not appended to the growing thread.

**Confidence:** HIGH — the instance variable on line 20 of TradingAgentService is directly observable; this is a standard singleton-scoped state problem.

---

### Risk 4: LLM Recommendation Stored Without Expiry Can Execute on Stale Signals

**What goes wrong:** A recommendation is generated pre-market at 8:30 AM. The user opens the app at 3:45 PM — 7 hours later. Market conditions have reversed. The user approves the stale recommendation and an order is placed based on morning signals in an afternoon market.

**Consequences:** Order executed against signals that are hours stale. No indication in the UI that conditions have changed.

**Prevention:**
- Store a `GeneratedAt` timestamp and an `ExpiresAt` field (e.g., `GeneratedAt + 4 hours`) on each recommendation record.
- The approval endpoint must check `ExpiresAt > DateTime.UtcNow` before placing an order. Expired recommendations must be rejected with a clear message: "This recommendation expired at [time]. Run a new analysis before approving."
- Display the generation time prominently in the approval UI.

**Confidence:** HIGH — this is a standard stale-state problem in async approval flows.

---

## Robinhood Order Execution Risks

### Risk 1: `place_equity_order` Requires Agentic Trading Enabled Per Account

**What goes wrong:** Robinhood's MCP `place_equity_order` endpoint rejects orders from accounts that do not have agentic trading switched on at the account level. This is not a permissions error on the token — it is an account-level setting that the user must enable manually in the Robinhood app. The API returns a rejection, not an HTTP error, so the C# layer may interpret this as success.

**Consequences:** Orders silently fail on first run. User sees "submitted" in STOCKR. Order never appears in Robinhood.

**Prevention:**
- Add a preflight check: call `get_equity_tradability` for each symbol before attempting order placement. Log the response.
- Display an onboarding step in the Settings page: "To place trades, enable Agentic Trading in your Robinhood account settings." Link to Robinhood's help article.
- Parse the order response body explicitly for rejection reasons, not just HTTP status code.

**Confidence:** HIGH — documented in Robinhood MCP troubleshooting sources.

---

### Risk 2: Symbol-Level Tradability Varies and Is Not Static

**What goes wrong:** Robinhood controls tradability per-symbol. A ticker that is tradable today may be restricted tomorrow (earnings blackout, halt, liquidity event). The ML signal engine will produce a Buy signal for a halted stock. The order placement call will fail.

**Consequences:** Order placement throws an exception or returns a Robinhood rejection. If the exception is caught by a broad `catch (Exception ex)` and swallowed (the current pattern in AgentController), the user sees "submitted" for an order that was rejected.

**Prevention:**
- Call `get_equity_tradability(symbol)` immediately before `place_equity_order`. If not tradable, surface the specific Robinhood reason in the rejection message.
- Never suppress trade-placement exceptions. A rejected order must surface to the user, not return a 200 OK.

**Confidence:** HIGH — documented Robinhood behavior; confirmed by community MCP issues.

---

### Risk 3: Duplicate Order Placement on Retry

**What goes wrong:** The network request to `place_equity_order` times out. The C# backend retries. Robinhood may have received the first request, placed the order, and then the retry places a second order. Robinhood does have a `duplicate_order` rejection for the same symbol+side within a window, but only if the retry is fast enough. A retry after 5 seconds may not be caught as a duplicate.

**Consequences:** Two identical orders placed. User approved one, two execute. No audit trail connecting them.

**Prevention:**
- Include a client-generated idempotency key in the order request. Store the key with the approval record. On retry, reuse the same key — Robinhood will deduplicate server-side.
- Record the order attempt in the database before calling Robinhood, not after. If the app restarts during a call, the pending order record prevents a blind retry from placing again without user awareness.

**Confidence:** MEDIUM — idempotency key behavior is documented in some Robinhood API contexts; the duplicate_order rejection is confirmed but its time window is not precisely documented.

---

### Risk 4: Market Order vs. Limit Order During Pre-Market

**What goes wrong:** If the signal engine fires pre-market and the user approves before 9:30 AM ET, a market order submitted to Robinhood for pre-market execution may be rejected ("market buy order requested, but no price provided" is a known error) or may execute at a substantially worse price than the signal assumed.

**Consequences:** Order rejected with a confusing error message. Or order executes at a price far from the signal's estimated cost.

**Prevention:**
- For the scheduled daily run, default all recommendations to limit orders, not market orders. Set the limit price to the last known price from the signal data plus a small tolerance (e.g., +0.5% for buys, -0.5% for sells).
- Display the order type explicitly in the approval UI. Never let the user approve an order without seeing "Limit $X.XX" or "Market (may differ from estimate)."
- Reject pre-market approvals for market orders. The approval endpoint should check `datetime.now(ET) < 09:30` and refuse market orders with guidance.

**Confidence:** HIGH — the market buy error is a confirmed bug in the ecosystem (GitHub issue from March 2026, fixed in robin_stocks 0.7.0); pre-market market order behavior is documented.

---

### Risk 5: robin_stocks Library Is Unmaintained and Can Break Without Warning

**What goes wrong:** `robin_stocks` is not actively maintained. Robinhood has changed its internal API endpoints before without notice, breaking the library. The `auth_service/main.py` login flow depends on `rh.login()` which calls private Robinhood endpoints. The ML signal computation in the Python service will also depend on `rh.stocks.*` calls for position data.

**Consequences:** Any Robinhood-side API change breaks login, position fetch, and order placement simultaneously. No upstream fix comes. STOCKR goes dark for Robinhood users.

**Prevention:**
- Do not add new dependencies on `robin_stocks` for the ML signal layer. Fetch price history from MarketStack (already integrated) and use `robin_stocks` only for the auth and order placement calls it already handles.
- Monitor the robin_stocks GitHub repository for open issues. Set up a weekly check.
- The existing consolidation recommendation (retire FastAPI auth service, move all auth to C# `RobinhoodOAuthService`) remains the long-term fix. The ML milestone should not deepen the dependency on the Python service.

**Confidence:** HIGH — explicitly documented in CONCERNS.md as a risk; unmaintained library status is current.

---

## Scheduler Risks (Render Free Tier)

### Risk 1: Render Free Tier Has No Native Cron Job Support

**What goes wrong:** Render's free tier does not include cron job services — those require a paid plan starting at $1/month per job. The existing backend and auth service run as free-tier web services. A "daily pre-market run" cannot be scheduled natively on Render free tier.

**Consequences:** The scheduled daily analysis cannot be implemented as a Render cron job. Any implementation that assumes a Render-native scheduler will fail to deploy.

**Prevention:**
- Use an external free scheduler: `cron-job.org` (completely free, no credit card, HTTP triggers) or GitHub Actions (`schedule` trigger). Both are reliable for daily calls to a Render endpoint.
- Implement a `POST /api/signals/run` endpoint on the backend that is protected by a secret key (Bearer token stored as env var). The external scheduler calls this endpoint.
- Do not build a timer-based background service inside the ASP.NET app itself — Render free tier spins down the container after 15 minutes of inactivity, killing any in-process timers.

**Confidence:** HIGH — Render free tier limitations are documented; workaround is widely used.

---

### Risk 2: Cold Start Causes the Scheduled Job to Time Out Before Completion

**What goes wrong:** After 15 minutes of inactivity, Render spins down the free web service. The cold start on the next request takes 30-60 seconds. If the external scheduler fires the daily pre-market job and the container is asleep, the first HTTP request triggers the cold start. The scheduler may time out waiting for a response (cron-job.org default timeout is 30 seconds). The job is marked as failed even though the container eventually woke up.

**Consequences:** Daily analysis never runs reliably. The scheduler reports failures. Stale or absent recommendations every morning.

**Prevention:**
- Use a keepalive ping: schedule a lightweight `GET /health` request every 10 minutes using cron-job.org. This prevents the container from ever sleeping during active hours (6 AM - 10 PM ET). The 750 free hours/month covers exactly one always-on service — be aware that a second always-on service will exceed the allowance.
- Design the signal computation endpoint to respond quickly (`202 Accepted`) and run analysis asynchronously in a background thread. The scheduler gets an immediate response; analysis continues in the background. Store results in SQLite when complete.
- Add a `last_run_at` timestamp to the signal results table. The frontend can display "Analysis last run at [time]" so the user knows if the morning job fired.

**Confidence:** HIGH — Render spin-down and cold start behavior is documented and confirmed at 30-60 second range.

---

### Risk 3: SQLite Write Contention During Scheduled Job + User Approval

**What goes wrong:** The daily signal job writes recommendation records to SQLite. Simultaneously, a user approves a recommendation from yesterday, which writes to `TradingDailyLogs` and reads `RobinhoodTokens`. SQLite's default journal mode serializes all writes. If the signal job holds a write lock for 10 seconds (computing indicators for 8 tickers, writing results), user approval requests block and time out.

**Consequences:** User approval returns 500 or times out during scheduled run. Signal job fails mid-write if request is cancelled. Partial data written to recommendations table.

**Prevention:**
- Enable WAL (Write-Ahead Logging) mode on SQLite: `PRAGMA journal_mode=WAL`. This allows concurrent reads alongside writes and dramatically reduces contention for the typical STOCKR workload.
- Keep signal job writes granular: write each ticker's result immediately after computing it rather than batching all tickers into one transaction. If the job is cancelled, partial results are still useful.

**Confidence:** HIGH — WAL mode for concurrent SQLite access is a standard recommendation; the contention scenario is realistic given the overlapping write patterns.

---

## Prevention Strategies

| Pitfall | Phase to Address | Mitigation |
|---------|-----------------|------------|
| TradingGuardrails "default" UserId | Before any new trade features | Inject `ICurrentUserService`, remove hardcoded string |
| RobinhoodOAuthService "default" UserId | Before order placement | Thread user ID through OAuth state parameter |
| ExecuteTrade fake success | Before approval UI is built | Wire actual MCP call; test against real account |
| Console.WriteLine in exception handlers | Phase 1 of new milestone | Replace with `ILogger<T>` throughout |
| Indicator NaN from insufficient data | ML signal engine phase | Assert non-null before passing to Gemini; request 250 bars |
| MarketStack data staleness | ML signal engine phase | Log data date; add staleness guard |
| Gemini fabricated confidence scores | LLM reasoning phase | Use categorical strength + evidence quoting, not floats |
| Regex extraction silently drops proposals | LLM reasoning phase | Migrate to structured output / add fallback parser |
| ChatHistory accumulates stale context | LLM reasoning phase | Fresh `ChatHistory` per analysis run |
| Stale recommendation approval | Approval dashboard phase | Store `ExpiresAt`; enforce in order endpoint |
| Agentic trading not enabled | Order placement phase | Preflight check + onboarding instruction |
| Symbol-level tradability | Order placement phase | Call `get_equity_tradability` before every order |
| Duplicate orders on retry | Order placement phase | Idempotency key; write intent before calling API |
| Market orders pre-market | Order placement phase | Default to limit orders; block pre-market market orders |
| No native Render cron | Scheduler phase | Use cron-job.org + secret-keyed trigger endpoint |
| Cold start kills scheduled job | Scheduler phase | Keepalive ping + 202 Accepted async pattern |
| SQLite write contention | Scheduler phase | Enable WAL mode; granular writes |

---

## Sources

- [Robinhood MCP troubleshooting: order placement errors](https://coil.trade/guides/robinhood-mcp-troubleshooting)
- [Robinhood order rejection reasons (official)](https://robinhood.com/gb/en/support/articles/why-was-my-order-rejected)
- [Market buy order error — fix in robin_stocks 0.7.0](https://github.com/kevin1chun/robinhood-for-agents/issues/11)
- [LLM overconfidence in trading: one prompt, 360 runs](https://jiripik.com/2026/08/09/one-prompt-one-stock-360-runs/)
- [The Oracle's Illusion: backward-looking LLMs in markets](https://www.researchgate.net/publication/404321373_The_Oracle's_Illusion_Backward-Looking_LLMs_Forward-Looking_Markets_and_the_Retail_Investor's_Dilemma)
- [LLMs are overconfident and amplify bias (arxiv)](https://arxiv.org/pdf/2505.02151)
- [TA-Lib RSI seeding and EMA differences](https://www.alphanova.tech/blog/ta-lib-trap)
- [pandas-ta warm-up period documentation](https://technical-analysis-library-in-python.readthedocs.io/en/latest/ta.html)
- [Render free tier cron job limitations](https://expresstech.io/render-pricing/)
- [Render cold start fix patterns](https://runhooks.app/blog/eliminating-render-free-tier-cold-starts/)
- [cron-job.org as Render scheduler workaround](https://dev.to/zaerohell/moving-daily-jobs-from-github-actions-to-cron-joborg-for-a-render-free-api-2fna)
- Codebase audit: `.planning/codebase/CONCERNS.md` (2026-11-23)
- Codebase review: `AgentController.cs`, `TradingGuardrails.cs`, `RobinhoodOAuthService.cs`, `TradingAgentService.cs`, `auth_service/main.py`
