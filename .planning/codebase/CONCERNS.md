# Codebase Concerns

**Analysis Date:** 2026-11-23

## Tech Debt

**Console.WriteLine() Used for Logging:**
- Issue: Multiple controllers and services use `Console.WriteLine()` instead of proper ILogger interface. Production logs bypass structured logging and don't reach log aggregation systems.
- Files:
  - `backend/src/Stockr.Api/Controllers/AgentController.cs` (lines 42, 94)
  - `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs` (lines 67, 107)
  - `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` (lines 96, 166, 238, 269)
  - `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodDirectApiClient.cs` (implicit in exception paths)
- Impact: Critical errors go unseen in production; debugging production issues is severely hampered; no structured logging for log aggregation tools.
- Fix approach: Inject `ILogger<T>` into all controllers/services and replace `Console.WriteLine()` with `logger.LogError()`, `logger.LogWarning()`, etc. Create a consistent logging infrastructure.

**Incomplete Trade Execution (TODO Comment):**
- Issue: `ExecuteTrade` endpoint in `AgentController` records trades to daily log but does NOT actually place orders via Robinhood MCP.
- Files: `backend/src/Stockr.Api/Controllers/AgentController.cs` (line 75)
- Impact: User sees "Trade submitted to Robinhood for execution" but trade is never placed. Frontend receives false success. Users will lose confidence in the trading feature.
- Fix approach: Implement actual call to Robinhood MCP `place_equity_order` after guardrail validation passes. Requires testing with Robinhood sandbox environment.

**Multiple Auth Service Integration Points:**
- Issue: Robinhood authentication is implemented in THREE places with overlapping logic: (1) `RobinhoodDirectApiClient` in C# (direct API), (2) `RobinhoodOAuthService` in C# (OAuth flow), (3) `auth_service/main.py` (FastAPI with robin_stocks). Controllers call either the FastAPI service or use C# clients directly.
- Files:
  - `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodDirectApiClient.cs`
  - `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs`
  - `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs` (delegates to FastAPI)
  - `auth_service/main.py`
- Impact: Duplicated authentication logic is hard to maintain; inconsistent error handling; unclear which endpoint to call when; risk of token sync issues across services.
- Fix approach: Consolidate to single auth strategy (recommend: use OAuth via C# `RobinhoodOAuthService`, retire `RobinhoodDirectApiClient` and FastAPI service, or vice versa). Document which path is active in production.

## Known Bugs

**Orphaned Robinhood Tokens After User ID Migration:**
- Symptoms: Users who previously linked Robinhood see `connected: false` in Settings even if they had an active token. Reconnect is required.
- Files:
  - `backend/src/Stockr.Infrastructure/Auth/CurrentUserService.cs` (now returns numeric ID like "1")
  - `backend/src/Stockr.Domain/Robinhood/RobinhoodToken.cs` (UserId is string, formerly stored username)
- Trigger: Deploy of `multi-user-auth-watchlist` branch which changed user ID format from username string to integer ID.
- Workaround: User must manually re-link Robinhood in Settings → reconnect Robinhood. API logs warning at startup if legacy tokens detected (see `Program.cs` lines 258-278).
- Permanent fix: Create migration that re-maps existing tokens' UserId from old username format to new numeric format using user lookup table.

**Default User ID Hardcoded as "default":**
- Symptoms: When `RobinhoodOAuthService.ExchangeCodeAsync()` stores tokens (lines 108-129), it uses hardcoded `DefaultUserId = "default"` instead of calling `ICurrentUserService.GetUserId()`. Tokens stored with UserId="default" won't match current user's ID (e.g., "1").
- Files: `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` (lines 18, 109, 141, 187, 207, 214)
- Trigger: When OAuth callback completes after user grants Robinhood permission.
- Impact: Multi-user environment breaks; tokens belong to no actual user; frontend can't retrieve positions after OAuth callback succeeds.
- Fix approach: Pass current user ID through OAuth state, retrieve it in callback, use it instead of hardcoded "default". Inject `ICurrentUserService` into `RobinhoodOAuthService`.

## Security Considerations

**CORS Policy Too Permissive in Development:**
- Risk: `Program.cs` (lines 145-150) allows any localhost origin in development. If running on shared network, any app on `10.x.x.x` can make cross-origin requests to backend.
- Files: `backend/src/Stockr.Api/Program.cs` (lines 145-150)
- Current mitigation: Limited to localhost ranges in dev; stricter in production.
- Recommendations:
  - In development, use explicit origin list (e.g., `http://localhost:4200` only) rather than wildcard matching.
  - Add logging when CORS requests are rejected to catch misconfigurations early.

**CORS Wildcard on FastAPI Auth Service:**
- Risk: `auth_service/main.py` (line 15) allows all origins with `allow_origins=["*"]`. Any external site can call the auth login endpoint and trigger Robinhood login requests.
- Files: `auth_service/main.py` (lines 13-18)
- Current mitigation: None in code; depends on network isolation.
- Recommendations:
  - Restrict to known backend origin (e.g., `["http://localhost:5100"]` or deploy-specific origin).
  - Remove `allow_methods=["*"]` and `allow_headers=["*"]`; list only necessary methods and headers.

**Bearer Token Stored in localStorage:**
- Risk: `AuthService.setToken()` stores JWT in localStorage (line 86) if user checks "Remember me". localStorage is vulnerable to XSS attacks; any script injection steals the token.
- Files: `frontend/src/app/core/auth/auth.service.ts` (lines 85-91)
- Current mitigation: Token stored in sessionStorage by default if "Remember me" unchecked.
- Recommendations:
  - Consider token rotation on each app load.
  - Implement Content Security Policy (CSP) headers to prevent inline script execution.
  - Add HttpOnly flag to cookies as alternative (requires backend change to set auth cookie instead of returning token).

**No Input Validation on Trade Symbol:**
- Risk: `ExecuteTrade` validates symbol against hardcoded watchlist (lines 61-66 in `AgentController.cs`) but `ValidateTradeAsync` does not validate symbol format. Malformed ticker could reach Robinhood API.
- Files:
  - `backend/src/Stockr.Api/Controllers/AgentController.cs` (lines 54-66)
  - `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs` (line 30)
- Current mitigation: Watchlist validation provides loose protection.
- Recommendations: Add symbol format validation (e.g., 1-5 uppercase letters, no special chars).

**Password Stored Without Pepper:**
- Risk: Passwords hashed with BCrypt but no application-level pepper. If database leaked, hashes are still weak to rainbow tables if hash rounds insufficient.
- Files: `backend/src/Stockr.Infrastructure/Authentication/DatabaseCredentialValidator.cs` (implicit password hashing)
- Current mitigation: BCrypt with default rounds (unclear if configured).
- Recommendations: Verify BCrypt work factor is >= 12; consider adding application-level pepper stored in secrets manager.

## Performance Bottlenecks

**N+1 Queries in Robinhood Positions Fetch:**
- Problem: `auth_service/main.py` lines 141-184 iterates positions; for each position, calls `rh.stocks.get_instrument_by_url()` and `rh.stocks.get_latest_price()` individually. No batching.
- Files: `auth_service/main.py` (lines 155-163)
- Cause: Sequential HTTP calls to Robinhood API for each instrument; no caching.
- Improvement path:
  - Batch fetch instruments and prices in single request if Robinhood API supports it.
  - Cache prices for 5-10 minutes to avoid re-fetching during rapid requests.
  - Consider pagination if position list grows large.

**Synchronous Token Refresh Blocks Requests:**
- Problem: `RobinhoodOAuthService.GetValidTokenAsync()` synchronously calls `RefreshTokenAsync()` on every request if token is expired. If refresh fails or is slow, user request hangs.
- Files: `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` (lines 192-196)
- Cause: No async background refresh; all requests serialize on token refresh.
- Improvement path:
  - Refresh tokens in background before expiry (e.g., cron job or timer).
  - Cache valid tokens per user to avoid repeated lookups.
  - Return cached token if valid; fail fast if no token (don't wait for refresh).

**Database Query in Loop for Trading Guardrails:**
- Problem: `ValidateTradeAsync` and `RecordTradeAsync` both query daily log by date filter. No index on `(UserId, Date)` composite (index exists in schema but not verified in migrations).
- Files: `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs` (lines 34-35, 47-48)
- Cause: Potential full table scan if TradingDailyLogs table grows large.
- Improvement path: Verify composite index exists; if not, create migration to add it. Consider in-memory cache of daily totals per user.

## Fragile Areas

**RobinhoodToken.UserId Type Mismatch:**
- Files: `backend/src/Stockr.Domain/Robinhood/RobinhoodToken.cs` (line 6)
- Why fragile: `UserId` is `string` but `CurrentUserService.GetUserId()` now returns numeric string. Mismatch between how tokens are stored and retrieved creates silent bugs (tokens stored with "1" vs "default" vs username).
- Safe modification:
  1. Add migration to backfill numeric UserIds into existing tokens.
  2. Ensure all code paths that call `GetUserId()` use the result consistently.
  3. Add integration tests that verify token retrieval works for new and migrated users.
- Test coverage: No test verifies multi-user token isolation (each user sees only their own tokens).

**TradingGuardrails Hardcoded User ID:**
- Files: `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs` (lines 35, 48)
- Why fragile: Hardcoded `"default"` user breaks in multi-user environment. If guardrails are called from API without passing current user, wrong daily limits are applied (limits shared across all users or applied to wrong user).
- Safe modification:
  1. Add `ICurrentUserService` injection to `TradingGuardrails`.
  2. Replace hardcoded "default" with `_currentUser.GetUserId()`.
  3. Add test that verifies each user has independent daily limits.
- Test coverage: Tests mock guardrails but don't test user isolation.

**Console.WriteLine in Exception Handlers:**
- Files: Multiple (see Tech Debt section)
- Why fragile: Exceptions are caught, logged to console (lost in production), and execution continues. Caller gets generic error message. Original exception details lost.
- Safe modification: Inject ILogger; call `logger.LogError(ex, "message")` to preserve stack trace and context.
- Test coverage: No tests verify error handling paths.

## Scaling Limits

**SQLite Database in Production:**
- Current capacity: SQLite handles single-process access well up to ~100MB; contention appears after that.
- Limit: Render (backend host) uses SQLite at `stockr.db` file (default location). Multiple container instances or high concurrency will cause lock timeouts.
- Scaling path:
  1. Migrate to PostgreSQL (Render supports PostgreSQL add-on).
  2. Update connection string in `Program.cs` (line 63).
  3. Update EF Core provider from `UseSqlite()` to `UseNpgsql()`.
  4. Test migrations work with PostgreSQL.

**Single Auth Service Instance:**
- Current capacity: `auth_service/main.py` runs single FastAPI instance on port 8000. If backend deploys multiple containers, they all call same instance; bottleneck.
- Limit: Robin_stocks (the underlying library) may not be thread-safe across concurrent logins.
- Scaling path: Deploy auth service with auto-scaling (e.g., Render background worker scaled to 2-3 instances), or consolidate auth logic into C# backend to avoid inter-service call.

## Dependencies at Risk

**robin_stocks Unmaintained:**
- Risk: `robin_stocks` library (used in `auth_service/main.py`) is not actively maintained. Robinhood API changes may break the library without updates.
- Impact: Login flow breaks; users can't connect Robinhood accounts; feature becomes unusable.
- Migration plan:
  - Option 1: Move to official Robinhood SDK if available.
  - Option 2: Consolidate Robinhood auth into C# backend using HttpClient directly (already partially implemented in `RobinhoodDirectApiClient`).
  - Option 3: Monitor Robinhood API deprecation notices; patch `robin_stocks` fork if needed.

**FastAPI as Single Source of Truth for Robinhood Auth:**
- Risk: FastAPI service (`auth_service/main.py`) is in Python; backend is C#. Duplicates auth logic; language mismatch makes maintenance hard.
- Impact: When Robinhood changes auth flow, must update Python and C# code separately; risk of inconsistency.
- Migration plan: Retire FastAPI service; move all auth to C# using `RobinhoodOAuthService` or `RobinhoodDirectApiClient`. Consolidates to one language and reduces deployment complexity.

**Semantic Kernel (AI Agent):**
- Risk: Semantic Kernel is a newer framework; changes between versions may break `TradingAgentService` and `SemanticKernelTools`.
- Impact: Agent chat stops working; trading suggestions fail.
- Migration plan: Pin Semantic Kernel version in `backend/backend.csproj`; monitor releases and test before upgrading.

## Missing Critical Features

**No Persistent User Session Management:**
- Problem: JWTs have fixed expiry (1 minute clock skew allowed). No refresh token mechanism on backend. User is logged out when token expires.
- Blocks: Long-running trading sessions; background monitoring features that need to run after user closes browser.
- Recommendation: Implement refresh token endpoint that issues new JWT using stored refresh token. Update frontend auth interceptor to call refresh before 401 response.

**No Error Recovery for Failed Trades:**
- Problem: If trade execution fails (Robinhood API down, network error), user sees generic error. No retry mechanism; trade is lost.
- Blocks: Reliable trading; guaranteed order placement.
- Recommendation: Implement trade retry queue; store failed trades in database; provide admin UI or CLI to retry/cancel queued trades.

**No Audit Log for Trading Activity:**
- Problem: When a user places a trade (once implemented), no audit trail of who initiated it, when, with what guardrails result.
- Blocks: Compliance; forensics if trades go wrong; debugging guardrails violations.
- Recommendation: Log all trade requests + guardrail checks + results to separate `TradeAuditLog` table; include user ID, timestamp, symbol, quantity, guardrail result.

## Test Coverage Gaps

**Agent Trading Logic Not Tested Against Real Guardrails:**
- Untested area: `ExecuteTrade` endpoint calls both `ValidateTradeAsync` and `RecordTradeAsync` in sequence. No test verifies that (1) invalid trades are rejected, (2) daily limits correctly accumulate, (3) trade is not recorded if validation fails.
- Files: `backend/src/Stockr.Api/Controllers/AgentController.cs` (lines 50-97)
- Risk: Guardrails may silently fail to enforce limits; user could place unlimited trades.
- Priority: High

**Robinhood Token Refresh Not Tested:**
- Untested area: `RefreshTokenAsync` and token expiry logic. No test verifies that (1) expired tokens are refreshed, (2) refresh failure returns null token, (3) new token is persisted.
- Files: `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` (lines 138-182)
- Risk: Token refresh fails silently; users unable to access Robinhood data after token expires.
- Priority: High

**Multi-User Token Isolation Not Tested:**
- Untested area: When multiple users are connected to Robinhood, test that each user retrieves only their own tokens, not other users' tokens.
- Files:
  - `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs`
  - `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs`
- Risk: Users see other users' Robinhood data; major security issue.
- Priority: Critical

**OAuth Callback State Validation Not Tested:**
- Untested area: `ExchangeCodeAsync` validates state parameter (line 71), but no test verifies that (1) invalid state is rejected, (2) expired state is rejected, (3) state replay attacks are prevented.
- Files: `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` (lines 67-74)
- Risk: CSRF attacks; attacker can initiate OAuth flow and hijack user's Robinhood connection.
- Priority: High

**Frontend Token Storage Not Tested:**
- Untested area: `AuthService.setToken()` logic for localStorage vs sessionStorage selection. No test verifies that "Remember me" actually stores token persistently and retrieves it on page reload.
- Files: `frontend/src/app/core/auth/auth.service.ts`
- Risk: "Remember me" doesn't work; users are logged out on page reload.
- Priority: Medium

---

*Concerns audit: 2026-11-23*
