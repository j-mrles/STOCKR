# STOCKR x Robinhood Integration — Design Spec

## Overview

Integrate Robinhood into STOCKR in three phases: real portfolio data on the dashboard, trading from the web UI, and Claude Code as a smart agent bridging both systems via MCP.

## Architecture

```
Phase 1-2: STOCKR Web App
Angular (FE) ──> ASP.NET (BE) ──> Robinhood MCP (HTTP, JSON-RPC)
                              ──> MarketStack API
                              ──> TheNewsAPI

Phase 3: Claude Code Agent
Claude Code ──> Robinhood MCP (trades, portfolio, orders, screeners)
            ──> STOCKR MCP (news, sentiment, watchlist)
```

**Auth model:** Single-user (your token stored as backend env var). Designed to support multi-user OAuth later without rewriting.

---

## Phase 1: Real Portfolio Dashboard

### Backend

**New service — `RobinhoodMcpClient`**

HTTP client that sends JSON-RPC calls to `https://agent.robinhood.com/mcp/trading`. Wraps the MCP protocol so the rest of the backend consumes clean DTOs.

Calls these Robinhood MCP tools:
- `get_portfolio` → account value, buying power, daily change
- `get_equity_positions` → holdings with quantity, avg cost, current value
- `get_equity_orders` → recent order history and status
- `get_realized_pnl` → realized P&L breakdown
- `get_pnl_trade_history` → trade history with dates and amounts

**New controller — `RobinhoodController`**

| Endpoint | MCP Tool | Returns |
|----------|----------|---------|
| `GET /api/robinhood/portfolio` | `get_portfolio` | Account value, buying power, day change |
| `GET /api/robinhood/positions` | `get_equity_positions` | List of holdings with P&L |
| `GET /api/robinhood/orders` | `get_equity_orders` | Recent orders with status |
| `GET /api/robinhood/history` | `get_pnl_trade_history`, `get_realized_pnl` | Trade history and realized P&L |

**Configuration:**
- Robinhood auth token stored in environment variable (`ROBINHOOD_TOKEN`)
- MCP endpoint URL in appsettings (`https://agent.robinhood.com/mcp/trading`)

### Frontend

**Portfolio page (replace placeholder):**
- Account summary card: total value, buying power, day change ($ and %)
- Holdings table: symbol, shares, avg cost, current price, total value, P&L ($), P&L (%), day change
- Sortable by any column
- Auto-refresh on 30-second interval

**Analytics page (replace placeholder):**
- Realized P&L summary (total, by time period)
- Trade history table: date, symbol, side (buy/sell), quantity, price, total
- Position allocation: simple bar or pie showing portfolio weight per holding

**Home page (enhance):**
- Account value card at top of dashboard
- Option to sync watchlist from Robinhood's watchlist data

---

## Phase 2: Trading from STOCKR

### Backend

**New endpoints on `RobinhoodController`:**

| Endpoint | MCP Tool | Purpose |
|----------|----------|---------|
| `POST /api/robinhood/orders/review` | `review_equity_order` | Preview order before placing |
| `POST /api/robinhood/orders/place` | `place_equity_order` | Execute a reviewed order |
| `DELETE /api/robinhood/orders/{id}` | `cancel_equity_order` | Cancel an open order |

**Order request DTO:**
```
symbol: string
side: "buy" | "sell"
quantity: number
type: "market" | "limit"
limitPrice?: number
```

**Safety:** The `place` endpoint requires a review ID from a prior `/review` call. No direct order placement.

### Frontend

**Trade modal:**
- Triggered from "Buy" / "Sell" buttons on watchlist cards and position rows
- Fields: symbol (pre-filled), side toggle, quantity or dollar amount, order type, limit price (if limit)
- Two-step flow:
  1. Click "Review Order" → calls `/orders/review` → shows estimated cost, shares, price
  2. Click "Confirm" → calls `/orders/place` → shows success/failure
- Dismiss returns to previous page

**Order management:**
- Active/pending orders section on Portfolio page
- Each order shows: symbol, side, quantity, type, status, submitted time
- Cancel button on pending orders

**Quick actions:**
- "Buy" / "Sell" buttons on Home watchlist rows and Portfolio position rows
- Opens the trade modal pre-filled with that symbol

---

## Phase 3: Claude Code as Smart Agent

### STOCKR MCP Server

The C# backend exposes its own MCP server endpoint so Claude Code can read STOCKR-specific data.

**MCP tools exposed by STOCKR:**

| Tool | Returns |
|------|---------|
| `get_watchlist` | Watchlist symbols with current prices and sentiment scores |
| `get_news_feed` | Recent news articles (title, source, timestamp, summary) |
| `get_portfolio_summary` | Positions + P&L enriched with STOCKR sentiment data |

**Protocol:** MCP over HTTP at a configurable endpoint (e.g., `http://localhost:5100/mcp`).

**Claude Code config** adds STOCKR as a second MCP server:
```bash
claude mcp add stockr --transport http http://localhost:5100/mcp
```

### Agent Workflows

Claude Code with both MCP connections can run workflows like:

**Daily briefing:**
- Read portfolio from Robinhood MCP
- Read news from STOCKR MCP
- Cross-reference: flag positions with negative news sentiment
- Summarize: "Your portfolio is up 1.2%. TSLA has 3 bearish articles today — down 2.4%. Consider reviewing."

**Sentiment-driven alerts:**
- Scan STOCKR news feed for sentiment shifts
- Check if affected stocks are in your Robinhood portfolio
- Alert: "NVDA sentiment shifted from Bullish to Neutral — you hold 50 shares at +12%."

**Smart trade suggestions:**
- "Find stocks on my watchlist with bullish sentiment above 0.8 and price below 52-week high"
- Claude reads STOCKR watchlist + sentiment, Robinhood quotes, and suggests trades
- User approves, Claude calls `review_equity_order` then `place_equity_order`

**Portfolio rebalancing:**
- "Rebalance to equal-weight my top 5 holdings"
- Claude reads positions, calculates target allocations, generates buy/sell orders
- Reviews each order, presents the plan, executes on approval

**Scheduled automation (future):**
- `/schedule` to run morning portfolio checks via Claude Code
- Rule-based: "If any position drops 5% and news sentiment is bearish, flag it"
- Semi-autonomous: execute trades when conditions are met, report after

---

## Build Order

| Order | Phase | Scope |
|-------|-------|-------|
| 1 | Phase 1a | `RobinhoodMcpClient` + `/portfolio` + `/positions` endpoints |
| 2 | Phase 1b | Portfolio page frontend (holdings table, account summary) |
| 3 | Phase 1c | Analytics page frontend (P&L, trade history) |
| 4 | Phase 1d | Home page account value card + watchlist sync |
| 5 | Phase 2a | `/orders/review` + `/orders/place` + `/orders/cancel` endpoints |
| 6 | Phase 2b | Trade modal + order management UI |
| 7 | Phase 3a | STOCKR MCP server implementation |
| 8 | Phase 3b | Claude Code agent workflows + scheduled automation |

---

## Constraints and Risks

- **Robinhood MCP protocol:** The exact JSON-RPC schema for calling MCP tools over HTTP needs to be discovered by inspecting the protocol. May require trial and error.
- **Auth token management:** Single-user token may expire. Need a refresh mechanism or manual re-auth.
- **Agentic account only:** Trades execute in the dedicated Agentic account, not the primary Robinhood account. This is enforced by Robinhood.
- **Rate limits:** Robinhood MCP may have rate limits. Portfolio/position polling should be conservative (30s+).
- **Free tier Render:** Backend cold starts on free tier may cause delays on first request.
