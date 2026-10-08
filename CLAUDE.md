# STOCKR — Claude Code Instructions

## Critical Deployment Rules

**DO NOT change these files without understanding the deployment impact:**

- **`netlify.toml`**: The build command MUST use `cd frontend && npm install && npm run build -- --configuration production`. There is NO `base` directive — this is intentional. Setting `base = "frontend"` breaks the build because the Netlify UI overrides it. The publish directory MUST be `frontend/dist/stockr`.

- **`backend/Dockerfile`**: The SDK and runtime versions MUST match the project target framework. Projects target `net10.0`, so the Dockerfile MUST use `dotnet/sdk:10.0` and `dotnet/aspnet:10.0`. Mismatched versions will fail on Render.

- **Root `package.json`**: Only contains Playwright (for testing). It has NO `build` script. This is correct — the Angular app lives in `frontend/package.json`. Do not add a build script to the root package.json.

## Robinhood Token Migration Note

The `multi-user-auth-watchlist` branch changed `CurrentUserService` to return an integer user ID (e.g., `"1"`) instead of the username string (e.g., `"jmrles"`). `RobinhoodToken.UserId` is a `string` column, so existing tokens stored with the old username-based format are orphaned after this migration.

**Action required after deploying this branch:** Any user with a previously connected Robinhood account must go to **Settings → reconnect Robinhood** to re-link their account under the new numeric UserId format. The API logs a warning at startup if legacy (non-numeric UserId) tokens are detected.

## Dev Sync: Robinhood via Claude Code

When the user says "sync robinhood", "sync my robinhood", or "sync stockr":

1. Fetch portfolio data from Robinhood MCP using `get_portfolio` and `get_equity_positions` (account `701907230`)
2. POST the data to `http://localhost:5100/api/dev/sync`
3. Confirm the sync completed

This bridges the Robinhood MCP connection (available in Claude Code) to the STOCKR web app running locally.

The STOCKR Settings page has a "Connect via Claude Code" button that requests a sync. When clicked, the app polls for sync completion. Run the sync when the user asks or when you detect a pending request.

To check for pending requests: `GET http://localhost:5100/api/dev/request-sync/pending`
To clear the request after syncing: `POST http://localhost:5100/api/dev/request-sync/clear`
