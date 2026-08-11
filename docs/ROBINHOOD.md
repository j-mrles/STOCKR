# Robinhood Integration

STOCKR integrates with Robinhood via the official [Robinhood Trading MCP](https://robinhood.com/us/en/support/articles/agentic-trading-overview/) (Model Context Protocol). There are two ways to use this integration.

---

## Use Case 1: Claude Code Agent

Connect Robinhood's MCP server to Claude Code so the AI agent can read your portfolio, execute trades, and manage watchlists directly from the terminal.

### Setup

```bash
claude mcp add robinhood-trading --transport http https://agent.robinhood.com/mcp/trading
```

Then authenticate:
1. Type `/mcp` in Claude Code
2. Select `robinhood-trading`
3. Complete the OAuth login flow in your browser

### What you can do

Once connected, ask Claude to interact with your Robinhood account conversationally:

**Portfolio & Positions**
- "Show me my current portfolio"
- "What are my equity positions?"
- "What's my realized P&L this year?"
- "Show my trade history"

**Market Data**
- "Get a quote for AAPL"
- "Show me NVDA's fundamentals"
- "Get technical indicators for TSLA"
- "Show the earnings calendar for next week"

**Trading**
- "Review a buy order for 10 shares of AAPL at market price"
- "Place a limit buy for MSFT at $400"
- "Cancel my open order for GOOGL"

**Options**
- "Show option chains for SPY"
- "Get quotes on my open option positions"
- "What are my option orders?"

**Watchlists & Screeners**
- "Show my watchlists"
- "Add AMZN to my default watchlist"
- "Create a new watchlist called 'Tech Leaders'"
- "Run a stock scan for high-volume movers"

### Available MCP Tools

| Category | Tools |
|----------|-------|
| **Account** | `get_accounts`, `get_portfolio` |
| **Positions** | `get_equity_positions`, `get_equity_tax_lots`, `get_option_positions` |
| **Quotes** | `get_equity_quotes`, `get_option_quotes`, `get_index_quotes` |
| **Orders** | `get_equity_orders`, `get_option_orders`, `place_equity_order`, `place_option_order`, `cancel_equity_order`, `cancel_option_order`, `review_equity_order`, `review_option_order` |
| **History** | `get_equity_historicals`, `get_option_historicals`, `get_index_historicals`, `get_pnl_trade_history`, `get_realized_pnl` |
| **Research** | `get_equity_fundamentals`, `get_equity_technical_indicators`, `get_financials`, `get_earnings_calendar`, `get_earnings_results`, `get_equity_price_book`, `get_equity_tradability` |
| **Watchlists** | `get_watchlists`, `get_watchlist_items`, `create_watchlist`, `update_watchlist`, `add_to_watchlist`, `remove_from_watchlist`, `get_popular_watchlists`, `follow_watchlist`, `unfollow_watchlist` |
| **Options Watchlist** | `get_option_watchlist`, `add_option_to_watchlist`, `remove_option_from_watchlist` |
| **Screeners** | `get_scans`, `create_scan`, `run_scan`, `update_scan_config`, `update_scan_filters`, `get_scanner_filter_specs` |
| **Search** | `search` |
| **Indexes** | `get_indexes` |
| **Options Info** | `get_option_chains`, `get_option_instruments`, `get_option_level_upgrade_info` |

### Important notes

- Trades execute in a **dedicated Agentic account**, not your primary Robinhood account.
- Always use `review_equity_order` / `review_option_order` before placing trades to verify details.
- You are responsible for all trades executed by the agent.

---

## Use Case 2: STOCKR Web App Integration (Planned)

Bring real Robinhood data into the STOCKR dashboard so the web app displays live portfolio positions, balances, and trade history alongside the existing market data.

### Architecture

```
Angular (FE)  ──>  ASP.NET (BE)  ──>  Robinhood MCP (https://agent.robinhood.com/mcp/trading)
                                  ──>  MarketStack API
                                  ──>  TheNewsAPI
```

### Planned features

| Feature | Robinhood MCP Tool | STOCKR Page |
|---------|-------------------|-------------|
| Real portfolio value & buying power | `get_portfolio` | Home / Portfolio |
| Live equity positions with P&L | `get_equity_positions` | Portfolio |
| Option positions | `get_option_positions` | Portfolio |
| Order history & status | `get_equity_orders` | Portfolio |
| Realized P&L breakdown | `get_realized_pnl` | Analytics |
| Trade history | `get_pnl_trade_history` | Analytics |
| Synced watchlists | `get_watchlists`, `get_watchlist_items` | Home |
| Stock screener results | `run_scan` | Analytics |
| Place trades from dashboard | `review_equity_order`, `place_equity_order` | Home / Portfolio |

### Implementation approach

The C# backend would act as an MCP client, communicating with Robinhood's MCP server over HTTP:
- **Endpoint:** `https://agent.robinhood.com/mcp/trading`
- **Protocol:** MCP over HTTP (JSON-RPC style)
- **Auth:** OAuth flow — user authenticates via Robinhood, backend stores session token

New backend components needed:
- `RobinhoodMcpClient` — HTTP client that speaks MCP protocol to `agent.robinhood.com`
- `RobinhoodController` — API endpoints for the frontend (`/api/robinhood/portfolio`, `/api/robinhood/positions`, etc.)
- OAuth callback endpoint for Robinhood authentication
- Frontend pages/components to display the data

### Status

- [x] Robinhood MCP connected to Claude Code (Use Case 1)
- [ ] Backend MCP client implementation
- [ ] OAuth flow for web users
- [ ] Frontend portfolio/positions UI
- [ ] Trade execution from dashboard
