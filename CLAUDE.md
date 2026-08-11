# STOCKR — Claude Code Instructions

## Dev Sync: Robinhood via Claude Code

When the user says "sync robinhood", "sync my robinhood", or "sync stockr":

1. Fetch portfolio data from Robinhood MCP using `get_portfolio` and `get_equity_positions` (account `701907230`)
2. POST the data to `http://localhost:5100/api/dev/sync`
3. Confirm the sync completed

This bridges the Robinhood MCP connection (available in Claude Code) to the STOCKR web app running locally.

The STOCKR Settings page has a "Connect via Claude Code" button that requests a sync. When clicked, the app polls for sync completion. Run the sync when the user asks or when you detect a pending request.

To check for pending requests: `GET http://localhost:5100/api/dev/request-sync/pending`
To clear the request after syncing: `POST http://localhost:5100/api/dev/request-sync/clear`
