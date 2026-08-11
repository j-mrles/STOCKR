# Robinhood OAuth 2.1 — Design Spec

## Overview

Add full OAuth 2.1 authentication to STOCKR so the production web app can connect to Robinhood's MCP server without manual token management. Users click "Connect Robinhood" on the Portfolio page, log in via Robinhood, and their portfolio data flows into the dashboard automatically.

## OAuth Flow

```
User clicks "Connect Robinhood" on Portfolio page
        │
        ▼
Frontend calls GET /api/robinhood/auth/login
        │
        ▼
Backend discovers Robinhood's auth server (RFC 9728 + RFC 8414)
Backend generates PKCE code_verifier + code_challenge
Backend stores state + verifier in DB
Backend returns redirect URL → Robinhood OAuth login
        │
        ▼
User logs in on Robinhood, authorizes STOCKR
        │
        ▼
Robinhood redirects to: https://stockr-sc3a.onrender.com/api/robinhood/auth/callback?code=XXX&state=YYY
        │
        ▼
Backend validates state, exchanges code + code_verifier for access_token + refresh_token
Backend stores tokens in SQLite (RobinhoodTokens table)
Backend redirects browser to frontend: https://<frontend>/portfolio?robinhood=connected
        │
        ▼
Frontend detects query param, shows success, loads real portfolio data
```

The existing `RobinhoodMcpClient` reads tokens from the DB instead of the env var. If the token is expired, it uses the refresh token automatically.

---

## Backend Components

### New Files

**`backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs`**

4 endpoints:
- `GET /api/robinhood/auth/login` — starts OAuth flow, returns JSON with redirect URL
- `GET /api/robinhood/auth/callback` — handles Robinhood's redirect, exchanges code for tokens, redirects browser to frontend
- `GET /api/robinhood/auth/status` — returns `{ connected: true/false }` based on whether valid tokens exist
- `DELETE /api/robinhood/auth/disconnect` — removes stored tokens

**`backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs`**

OAuth mechanics:
- **Discovery:** fetches `/.well-known/oauth-protected-resource` from `https://agent.robinhood.com/mcp/trading` to find the authorization server URL, then fetches `/.well-known/oauth-authorization-server` for endpoints (authorization_endpoint, token_endpoint, registration_endpoint)
- **Dynamic Client Registration:** POST to registration endpoint per RFC 7591 with client name "STOCKR", grant types `["authorization_code", "refresh_token"]`, redirect URI pointing to the callback endpoint. Stores the returned `client_id` in the DB for reuse.
- **PKCE:** generates `code_verifier` (random 43-128 URL-safe chars) and `code_challenge` (SHA256 hash, base64url-encoded). `code_challenge_method` = `S256`.
- **Authorization URL:** builds the full URL with `response_type=code`, `client_id`, `redirect_uri`, `code_challenge`, `code_challenge_method`, `state`, and `resource=https://agent.robinhood.com/mcp/trading` (per RFC 8707).
- **Token Exchange:** POST to token endpoint with `grant_type=authorization_code`, `code`, `redirect_uri`, `code_verifier`, `client_id`, `resource`.
- **Token Refresh:** POST with `grant_type=refresh_token`, `refresh_token`, `client_id`, `resource`. Called automatically when access token is expired.
- Interface: `IRobinhoodOAuthService` in Application layer.

**`backend/src/Stockr.Domain/Entities/RobinhoodToken.cs`**

EF Core entity:
```
Id: int (PK, auto-increment)
UserId: string (indexed, for multi-user future)
AccessToken: string
RefreshToken: string
ExpiresAt: DateTime
CreatedAt: DateTime
UpdatedAt: DateTime
```

**`backend/src/Stockr.Domain/Entities/RobinhoodAuthState.cs`**

EF Core entity for CSRF/PKCE state (short-lived, cleaned up after use):
```
Id: int (PK, auto-increment)
State: string (unique, indexed)
CodeVerifier: string
RedirectUri: string
CreatedAt: DateTime
ExpiresAt: DateTime (10 minutes after creation)
```

**`backend/src/Stockr.Domain/Entities/RobinhoodClientRegistration.cs`**

Stores dynamic client registration result:
```
Id: int (PK, auto-increment)
ClientId: string
ClientSecret: string? (null for public clients)
AuthorizationServerUrl: string
CreatedAt: DateTime
```

### Modified Files

**`backend/src/Stockr.Infrastructure/Robinhood/RobinhoodMcpClient.cs`**

Change token source: instead of reading `ROBINHOOD_TOKEN` env var, inject `StockrDbContext` and read the latest `RobinhoodToken` for the current user. If `ExpiresAt < DateTime.UtcNow`, call `IRobinhoodOAuthService.RefreshTokenAsync()` first. Fall back to env var if no DB token exists (backward compat for local dev).

**`backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs`**

Add:
- `DbSet<RobinhoodToken> RobinhoodTokens`
- `DbSet<RobinhoodAuthState> RobinhoodAuthStates`
- `DbSet<RobinhoodClientRegistration> RobinhoodClientRegistrations`

**`backend/src/Stockr.Infrastructure/DependencyInjection.cs`**

Register `IRobinhoodOAuthService` as scoped with `AddHttpClient`.

**`backend/src/Stockr.Api/Program.cs`**

Add frontend URL config for OAuth redirect (env var `FRONTEND_URL`, defaults to `http://localhost:4200`).

---

## Frontend Components

### New Files

**`frontend/src/app/pages/settings/settings.component.ts/html/scss`**

Settings page at `/settings`:
- Calls `GET /api/robinhood/auth/status` on init
- Shows Robinhood connection status (connected badge / disconnected state)
- "Connect Robinhood" button when disconnected — calls `/api/robinhood/auth/login`, redirects browser to returned URL
- "Disconnect" button when connected — calls `DELETE /api/robinhood/auth/disconnect`

### Modified Files

**`frontend/src/app/core/robinhood/robinhood.service.ts`**

Add 3 methods:
- `getAuthStatus(): Observable<{ connected: boolean }>` — calls `GET /api/robinhood/auth/status`
- `getLoginUrl(): Observable<{ url: string }>` — calls `GET /api/robinhood/auth/login`
- `disconnect(): Observable<void>` — calls `DELETE /api/robinhood/auth/disconnect`

**`frontend/src/app/pages/portfolio/portfolio.component.ts/html`**

Add connection check on init:
- Call `getAuthStatus()` before loading portfolio data
- If not connected, show "Connect Robinhood" banner with button instead of loading spinner
- If connected, load data as normal
- Check for `?robinhood=connected` query param on init — show brief success toast/message

**`frontend/src/app/app.routes.ts`**

Add: `{ path: 'settings', component: SettingsComponent, canActivate: [authGuard] }`

**`frontend/src/app/app.component.html`**

Add "Settings" link to the nav bar.

---

## Configuration

| Variable | Default | Purpose |
|----------|---------|---------|
| `FRONTEND_URL` | `http://localhost:4200` | Where to redirect after OAuth callback |
| `ROBINHOOD_TOKEN` | (none) | Fallback for local dev without OAuth |

The OAuth callback URL is derived from the backend's own URL: `{request.Scheme}://{request.Host}/api/robinhood/auth/callback`

---

## Security

- PKCE (S256) on every authorization request — prevents code interception
- `state` parameter validated on callback — prevents CSRF
- Auth states expire after 10 minutes and are deleted after use
- Tokens stored in SQLite — not exposed to frontend
- Refresh tokens rotated on each use (Robinhood enforces this for public clients)
- `resource` parameter included per RFC 8707 — binds tokens to the MCP server
- Auth code exchange happens server-side — code never touches the frontend

---

## Build Order

| Step | Scope |
|------|-------|
| 1 | Domain entities (RobinhoodToken, RobinhoodAuthState, RobinhoodClientRegistration) + DbContext migration |
| 2 | RobinhoodOAuthService (discovery, PKCE, registration, token exchange, refresh) |
| 3 | RobinhoodAuthController (login, callback, status, disconnect endpoints) |
| 4 | Modify RobinhoodMcpClient to read tokens from DB with auto-refresh |
| 5 | Frontend: add auth methods to RobinhoodService |
| 6 | Frontend: settings page |
| 7 | Frontend: portfolio page connection banner + callback handling |
| 8 | Frontend: nav link for settings |
