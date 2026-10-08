# Multi-User Auth & Watchlist Design

**Date:** 2026-10-08
**Status:** Approved

## Problem

STOCKR currently has a fake authentication token (base64-encoded `username:timestamp`), no user registration, and a watchlist stored only in memory (lost on page refresh). It effectively supports only one hardcoded user.

## Goals

1. Real JWT authentication (signed, expiring, carrying userId claim)
2. Self-service user registration
3. Per-user watchlist persisted to the database

## What We Are NOT Changing

- Auth flow UX (login page stays the same)
- Portfolio data (Robinhood-connected, already user-scoped via `UserId`)
- News, analytics, or trading pages

---

## Architecture

### JWT Strategy

Use ASP.NET Core JWT Bearer middleware (`Microsoft.NET.Sdk.Web` shared framework — no extra NuGet needed). Token is HS256, signed with a secret key from config/env var, carries `sub` (userId) and `name` (username) claims, expires in 24 hours (configurable).

`IJwtTokenService` interface lives in the Application layer. `JwtTokenService` implementation lives in Infrastructure. `LoginCommandHandler` calls it after credential validation.

`CurrentUserService` reads `User.FindFirstValue(ClaimTypes.NameIdentifier)` from `HttpContext` — no more base64 decode.

### Registration

`POST /api/auth/register` — username, email, password. Handler checks for duplicates, BCrypt-hashes the password, saves the user. Returns a JWT immediately (user is logged in after registering).

`IUserRepository` interface in Application. `UserRepository` implementation in Infrastructure.

### Watchlist Persistence

New `WatchlistItem` entity: `Id`, `UserId` (FK to Users), `Symbol`, `AddedAt`. Three endpoints, all `[Authorize]`:

- `GET /api/watchlist` — returns current user's symbols
- `POST /api/watchlist` — adds a symbol (idempotent — no error if exists)
- `DELETE /api/watchlist/{symbol}` — removes a symbol

### Frontend

- HTTP interceptor attaches `Authorization: Bearer <token>` to every outbound request
- `WatchlistService` wraps the three watchlist endpoints
- `HomeComponent` loads watchlist from API on init; add/remove call the API
- `RegisterComponent` at `/register` — username, email, password form with link from login page

---

## Data Model

```
WatchlistItem
  Id          int PK
  UserId      int FK → Users.Id (cascade delete)
  Symbol      string (max 10, required)
  AddedAt     datetime

Index: (UserId, Symbol) UNIQUE
```

---

## Config

```json
"Jwt": {
  "Secret": "<32+ char secret>",
  "Issuer": "stockr-api",
  "Audience": "stockr-app",
  "ExpirationHours": 24
}
```

Production: override `Jwt__Secret` via environment variable.

---

## Security Notes

- JWT secret must be 32+ characters; shorter keys are rejected at startup
- Rate limiter already limits `/api/auth/login` to 10 req/5 min — apply same policy to `/api/auth/register`
- Username and email uniqueness enforced at DB level (existing unique indexes)
- Symbol input validated: 1-10 alphanumeric + dot characters (same as StockController)
