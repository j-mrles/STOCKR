# External Integrations

**Analysis Date:** 2025-02-10

## APIs & External Services

**Robinhood Trading:**
- **Service:** Robinhood Investment Platform
- **What it's used for:** User portfolio data, trading account positions, real-time holdings
- **SDK/Client:** `robin_stocks` (Python) in auth service + `RobinhoodMcpClient` via HTTP
- **Auth:** Robinhood username/password → OAuth 2.0 with PKCE + device approval + MFA handling
- **Implementation:**
  - `auth_service/main.py` - FastAPI service using `robin_stocks` library
  - `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` - OAuth flow with PKCE
  - `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodMcpClient.cs` - Fetches portfolio data
  - Config: `_mcpUrl = "https://agent.robinhood.com/mcp/trading"` (MCP endpoint for trading operations)

**Stock Pricing:**
- **Service:** MarketStack API
- **What it's used for:** Current and historical end-of-day (EOD) stock prices
- **SDK/Client:** HttpClient with direct REST calls
- **Auth:** API key via `ApiKeys:MarketStack` or `MARKETSTACK_KEY` env var
- **Endpoint:** `http://api.marketstack.com/v1/eod/latest`
- **Implementation:** `backend/src/Stockr.Infrastructure/Stocks/FinnhubStockPriceService.cs`
- **Data fetched:** Symbol, current price, open, high, low, volume, timestamp

**News Aggregation:**
- **Service:** TheNewsAPI
- **What it's used for:** Stock-related news articles for market sentiment analysis
- **Auth:** API key via `ApiKeys:TheNewsApi` or `THENEWSAPI_KEY` env var
- **Implementation:** Referenced in `TradingAgentService` for fetching news context
- **Used by:** AI trading agent for market analysis and trade reasoning

**AI & LLM:**
- **Service:** Google Gemini AI
- **What it's used for:** Trading recommendations, sentiment analysis, market insights, chat-based assistant
- **SDK/Client:** Microsoft.SemanticKernel 1.79.0 + Connectors.Google 1.79.0-alpha
- **Auth:** API key via `GoogleAI:ApiKey` or `GOOGLE_AI_API_KEY` env var
- **Implementation:** `backend/src/Stockr.Infrastructure/Agent/TradingAgentService.cs`
  - Chat completion with function calling
  - Tools: `SemanticKernelTools` (portfolio, quotes, news retrieval)
  - System prompt guides trade suggestions and analysis
  - Response includes structured JSON trade proposals: `[TRADE_PROPOSAL]{"symbol":"AAPL","side":"buy",...}[/TRADE_PROPOSAL]`

## Data Storage

**Databases:**
- **Type/Provider:** SQLite (file-based)
- **Connection:** `Data Source=stockr.db` (default in `appsettings.json`)
- **Client:** Entity Framework Core 9.0.0
- **Schema:** Managed via EF Core migrations
- **Tables:**
  - `Users` - App accounts (username, email, password hash)
  - `RobinhoodTokens` - User Robinhood OAuth tokens (UserId mapped to numeric ID)
  - `RobinhoodAuthStates` - Temporary OAuth state/verifier for PKCE flow
  - `RobinhoodClientRegistrations` - Robinhood OAuth client metadata
  - `TradingDailyLogs` - Daily trading activity per user
  - `WatchlistItems` - Per-user watchlist of symbols
- **Implementation:** `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs`
- **Seeding:** `DatabaseSeeder.SeedAsync()` runs on backend startup

**File Storage:**
- Not used (stateless design)

**Caching:**
- Not detected (stateless design, real-time queries to Robinhood/MarketStack)

## Authentication & Identity

**Auth Provider:** Custom JWT + Database
- **Implementation:**
  - Backend JWT: `JwtTokenService` in `backend/src/Stockr.Infrastructure/Authentication/JwtTokenService.cs`
  - Database credentials: `DatabaseCredentialValidator` validates username/password against `Users` table
  - Password hashing: BCrypt.Net-Next 4.0.3
- **Token Flow:**
  - User logs in with username/password → backend validates against DB → JWT token issued
  - Token claims: User ID, username (mapped from JWT `sub` claim to `NameIdentifier`)
  - Validation: Issuer, audience, expiration, signing key (minimum 32-char secret)
- **Middleware:** JWT Bearer scheme in `Program.cs` with token validation parameters

**Robinhood OAuth:**
- **Flow:** OAuth 2.0 PKCE (Proof Key for Code Exchange)
- **Steps:**
  1. Frontend requests auth URL from backend
  2. Backend generates PKCE parameters (code_verifier, code_challenge)
  3. Backend stores state + verifier in `RobinhoodAuthStates` table (10-min expiry)
  4. User redirected to Robinhood authorization endpoint
  5. User logs in and approves (may require MFA/device approval)
  6. Robinhood redirects back with authorization code
  7. Backend exchanges code + verifier for access/refresh tokens
  8. Tokens stored in `RobinhoodTokens` table
- **Implementation:** `RobinhoodOAuthService.cs` (GetAuthorizationUrlAsync, ExchangeCodeAsync)
- **Legacy Token Handling:** Program.cs logs warning if non-numeric UserId tokens detected (old username-based format)

**Current User Context:**
- Determined from JWT claims via `CurrentUserService`
- Returns numeric user ID (changed from username string in multi-user-auth-watchlist branch)
- Accessible via `ICurrentUserService` injection

## Monitoring & Observability

**Error Tracking:**
- Not detected (custom error handling in services)

**Logs:**
- Backend: ASP.NET Core built-in logging
  - Console output in development
  - Configured in `appsettings.json` - LogLevel: "Information" (default), "Warning" for ASP.NET
  - Legacy Robinhood token check logs warning at startup
- Auth Service: Uvicorn default logging
- Frontend: Browser console logs

**Health Checks:**
- Backend: `GET /healthz` endpoint - checks database connectivity
- Returns: `{"ok": true}` if DB reachable, 500 error otherwise

## CI/CD & Deployment

**Hosting:**
- **Frontend:** Netlify
  - Build: `cd frontend && npm install && npm run build -- --configuration production`
  - Publish: `frontend/dist/stockr`
  - Node 22, npm flags: `--legacy-peer-deps`
  - Redirect rule: SPA routing fallback (`/*` → `/index.html`)
- **Backend:** Render
  - Container: Docker image built from `backend/Dockerfile`
  - Runtime: ASP.NET 10.0 on port 8080
  - Database: SQLite file (included in image)
- **Auth Service:** Docker container (not auto-deployed in current config, manual or CI pipeline assumed)

**CI Pipeline:**
- Not detected (no GitHub Actions, GitLab CI, or Jenkins config in repo)

**Deployment Triggers:**
- Netlify: GitHub push to main (implicit from netlify.toml)
- Backend/Auth: Manual Docker build or external CI system

## Environment Configuration

**Required env vars for Backend:**
- `JWT__SECRET` - JWT signing key (minimum 32 characters, required)
- `FRONTEND_URL` - Frontend origin for CORS (falls back to `http://localhost:4200`)
- `GOOGLE_AI_API_KEY` - Google Gemini API key (required for AI agent)
- `THENEWSAPI_KEY` - News API key (optional, empty string if missing)
- `MARKETSTACK_KEY` - MarketStack API key (required for stock prices)
- `ALLOWED_ORIGINS` - Comma-separated CORS origins (production only)

**Required env vars for Auth Service:**
- None required (uses `robin_stocks` internals for session management)

**Required env vars for Frontend:**
- None - configuration determined at runtime from hostname and optional `window.__API_URL__`

**Secrets location:**
- Backend: `.env` file (not committed) or Render/cloud platform secrets manager
- Auth Service: `robin_stocks` manages Robinhood session internally
- Frontend: Secrets never stored client-side; uses public API endpoints

## Webhooks & Callbacks

**Incoming:**
- Not detected (stateless REST API, no event subscriptions)

**Outgoing:**
- Robinhood OAuth: Callback redirect from `https://api.robinhood.com/oauth2/authorize?...redirect_uri=[backend-callback-url]`
- Backend handles callback at endpoint (assumed `/api/auth/robinhood/callback` or similar based on OAuth flow)

## CORS Configuration

**Development:**
- Allowed origins: `http://localhost*`, `http://127.0.0.1*`, `http://192.168.*`, `http://10.*` (private networks)
- Methods: GET, POST, PUT, DELETE, OPTIONS
- Headers: Any

**Production:**
- Allowed origins: Explicit list from config
  - Default: `http://localhost:4200`
  - Configured: `FrontendUrl` from appsettings or env var
  - Additional: `ALLOWED_ORIGINS` env var (comma-separated)
- Methods: GET, POST, PUT, DELETE, OPTIONS
- Headers: Any

## Rate Limiting

**Backend API:**
- **Global:** 60 requests per minute per IP address (fixed window, 5 request queue)
- **Login endpoint:** 10 attempts per 5 minutes (brute force protection)
- Response: 429 Too Many Requests with JSON error message

## Security Headers

**Backend Response Headers:**
- `X-Content-Type-Options: nosniff` - Prevent MIME sniffing
- `X-Frame-Options: DENY` - Prevent clickjacking
- `Referrer-Policy: strict-origin-when-cross-origin` - Control referrer info
- `X-XSS-Protection: 1; mode=block` - XSS protection (legacy)
- `Permissions-Policy: camera=(), microphone=(), geolocation=()` - Disable APIs

## Development Integration Features

**Robinhood Sync via Claude Code (documented in CLAUDE.md):**
- Endpoint: `GET http://localhost:5100/api/dev/request-sync/pending` - Check for pending sync request
- Endpoint: `POST http://localhost:5100/api/dev/sync` - Sync Robinhood portfolio (expects portfolio JSON)
- Endpoint: `POST http://localhost:5100/api/dev/request-sync/clear` - Clear pending request after sync
- Use case: When running locally, frontend "Connect via Claude Code" button triggers these endpoints

---

*Integration audit: 2025-02-10*
