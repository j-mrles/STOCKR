# Agentic Stock Trading — Design Spec

## Overview

Add AI-powered trading to STOCKR using Semantic Kernel with Gemini 2.0 Flash. Users interact via a chat panel and auto-generated suggestion cards. Every trade goes through server-side guardrails and requires explicit user approval. A Learn page provides trading fundamentals and app documentation.

## Architecture

```
User types: "Should I buy NVDA?"
    │
    ▼
Angular (chat panel) ──> POST /api/agent/chat { message }
    │
    ▼
C# Backend ──> Semantic Kernel (Gemini 2.0 Flash)
                    │
                    ├── Tool: GetPortfolio (Robinhood MCP)
                    ├── Tool: GetPositions (Robinhood MCP)
                    ├── Tool: GetNewsFeed (TheNewsAPI)
                    ├── Tool: GetStockQuote (MarketStack)
                    └── Tool: ReviewOrder (Robinhood MCP)
                    │
                    ▼
              AI builds response + optional trade proposal
                    │
                    ▼
Angular receives: { message, tradeProposal? }
    │
    ▼
If trade proposal: show approval card (symbol, qty, side, est. cost)
    │
    ▼
User clicks Approve ──> POST /api/agent/execute-trade
    │
    ▼
Backend validates guardrails ──> Robinhood MCP place_equity_order
```

---

## Safety Guardrails

All guardrails are enforced server-side. The AI cannot bypass them.

| Guardrail | Limit | Enforcement |
|-----------|-------|-------------|
| Max per trade | $500 | Reject any trade proposal above this amount |
| Max per day | $2,000 | Track daily total in DB, reject when exceeded |
| Watchlist only | STOCKR watchlist symbols | Reject trades for symbols not on the user's watchlist |
| Human approval | Always required | AI can suggest but never execute — user must click Approve |

Guardrail limits are configurable via `appsettings.json`:
```json
{
  "TradingGuardrails": {
    "MaxTradeAmount": 500,
    "MaxDailyAmount": 2000
  }
}
```

The `TradingGuardrails` class validates every trade before execution and returns a pass/fail with a human-readable reason. Called by both the agent service (when building proposals) and the trade execution endpoint (final check before placing the order).

---

## Backend Components

### New NuGet Packages

- `Microsoft.SemanticKernel` — core AI orchestration framework
- `Microsoft.SemanticKernel.Connectors.Google` — Gemini connector

### New Files

**`backend/src/Stockr.Infrastructure/Agent/TradingAgentService.cs`**

Semantic Kernel setup and chat orchestration:
- Configures Gemini 2.0 Flash via `GOOGLE_AI_API_KEY` env var
- Registers 5 native function tools: GetPortfolio, GetPositions, GetStockQuote, GetNewsFeed, ReviewOrder
- System prompt instructs the AI: "You are a stock trading assistant. Analyze the user's portfolio, market data, and news to provide trading advice. When you recommend a trade, format it as a structured trade proposal. Never execute trades — only suggest them for user approval. Always explain your reasoning."
- `ChatAsync(string message, CancellationToken)` → returns `AgentResponse { Message, TradeProposal? }`
- `GetSuggestionsAsync(CancellationToken)` → reads portfolio + news, asks AI for 3-5 suggestion cards
- Maintains chat history per session (in-memory, resets on page refresh)

**`backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs`**

Standalone guardrail validation:
- `ValidateTrade(string symbol, double amount, List<string> watchlistSymbols)` → `GuardrailResult { IsValid, Reason }`
- Checks: amount <= MaxTradeAmount, dailyTotal + amount <= MaxDailyAmount, symbol in watchlist
- Daily total tracked via `TradingDailyLog` entity in DB

**`backend/src/Stockr.Infrastructure/Agent/SemanticKernelTools.cs`**

Native function definitions for Semantic Kernel:
- `[KernelFunction] GetPortfolio()` — wraps `IRobinhoodService.GetPortfolioAsync()`
- `[KernelFunction] GetPositions()` — wraps `IRobinhoodService.GetPositionsAsync()`
- `[KernelFunction] GetStockQuote(string symbol)` — wraps `IStockPriceService.GetQuoteAsync()`
- `[KernelFunction] GetLatestNews(int limit)` — calls the news endpoint
- `[KernelFunction] ReviewOrder(string symbol, string side, double quantity)` — wraps Robinhood MCP `review_equity_order`

**`backend/src/Stockr.Api/Controllers/AgentController.cs`**

3 endpoints:
- `POST /api/agent/chat` — body: `{ message: string }` → returns `{ message: string, tradeProposal?: { symbol, side, quantity, estimatedCost, guardrailStatus } }`
- `POST /api/agent/execute-trade` — body: `{ symbol, side, quantity, type, limitPrice? }` → validates guardrails, calls `review_equity_order` then `place_equity_order`, returns result
- `GET /api/agent/suggestions` — returns `{ suggestions: [{ symbol, action, reasoning, estimatedAmount }] }`

**`backend/src/Stockr.Domain/Agent/TradingDailyLog.cs`**

Entity to track daily trading totals:
```
Id: int
UserId: string
Date: DateOnly
TotalAmount: double
TradeCount: int
```

### Modified Files

- `StockrDbContext.cs` — add `DbSet<TradingDailyLog>`
- `DependencyInjection.cs` — register `TradingAgentService` and `TradingGuardrails`
- `Program.cs` — add guardrail config binding

### Configuration

| Variable | Default | Purpose |
|----------|---------|---------|
| `GOOGLE_AI_API_KEY` | (required) | Gemini API key from Google AI Studio |
| `TradingGuardrails:MaxTradeAmount` | 500 | Max dollars per single trade |
| `TradingGuardrails:MaxDailyAmount` | 2000 | Max dollars per day across all trades |

---

## Frontend Components

### New Page — Trading (`/trading`)

Split layout: suggestion cards on the left, chat panel on the right.

**Suggestion cards (left panel):**
- Auto-load on page init via `GET /api/agent/suggestions`
- Each card: symbol, AI reasoning (1-2 sentences), suggested action (BUY/SELL), estimated amount
- "Approve" button opens the trade approval flow
- "Dismiss" removes the card
- Refresh button to regenerate suggestions

**Chat panel (right panel):**
- Text input at bottom, scrollable message history above
- User messages styled on the right, AI responses on the left
- When AI proposes a trade, a trade approval card renders inline:
  - Symbol, side (BUY/SELL), quantity, estimated cost
  - Guardrail status: green checks for each passing guardrail
  - "Approve" and "Reject" buttons
- Typing indicator while AI is processing

**Trade execution flow:**
1. User approves trade (from card or chat)
2. Frontend calls `POST /api/agent/execute-trade`
3. Backend validates guardrails → calls Robinhood MCP
4. Success/failure shown inline in chat or as card update

### New Page — Learn (`/learn`)

Single page, two sections, static content:

**Section 1: Trading Basics**
- What are stocks
- Order types: market vs limit orders
- Buy vs sell — going long
- Understanding P&L (profit and loss)
- Risk management basics
- Common trading terms glossary

**Section 2: STOCKR Guide**
- How to connect your Robinhood account
- How the AI trading agent works
- Understanding safety guardrails (what they protect, current limits)
- Reading the dashboard (portfolio, analytics, watchlist)
- Using the chat for trade analysis

Content is hardcoded HTML/Angular templates — no CMS, no backend calls.

### Modified Files

- `app.routes.ts` — add `/trading` and `/learn` routes with `authGuard`
- `app.component.ts` — add "Trading" and "Learn" to the nav links array

### New Frontend Service

**`agent.service.ts`**:
- `chat(message: string): Observable<AgentResponse>`
- `getSuggestions(): Observable<Suggestion[]>`
- `executeTrade(trade: TradeRequest): Observable<TradeResult>`

---

## Build Order

| Step | Scope |
|------|-------|
| 1 | NuGet packages + TradingDailyLog entity + migration |
| 2 | TradingGuardrails service |
| 3 | SemanticKernelTools (native functions) |
| 4 | TradingAgentService (Semantic Kernel orchestration) |
| 5 | AgentController (3 endpoints) |
| 6 | Frontend: agent service |
| 7 | Frontend: Trading page (chat + suggestion cards) |
| 8 | Frontend: Learn page |
| 9 | Frontend: nav links + routes |
