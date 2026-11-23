---
phase: 01-bug-fixes
reviewed: 2026-11-23T00:00:00Z
depth: standard
files_reviewed: 11
files_reviewed_list:
  - backend/src/Stockr.Api/Controllers/AgentController.cs
  - backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs
  - backend/src/Stockr.Domain/Agent/TradingDailyLog.cs
  - backend/src/Stockr.Domain/Trading/TradeRecommendation.cs
  - backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs
  - backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs
  - backend/src/Stockr.Infrastructure/Migrations/20261123181036_AddTradeRecommendations.Designer.cs
  - backend/src/Stockr.Infrastructure/Migrations/20261123181036_AddTradeRecommendations.cs
  - backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs
  - backend/tests/Stockr.Tests/Api/AgentControllerTests.cs
  - backend/tests/Stockr.Tests/Infrastructure/TradingGuardrailsTests.cs
findings:
  critical: 4
  warning: 3
  info: 2
  total: 9
status: issues_found
---

# Phase 01: Code Review Report

**Reviewed:** 2026-11-23T00:00:00Z
**Depth:** standard
**Files Reviewed:** 11
**Status:** issues_found

## Summary

This review covers the new trading agent feature: `AgentController`, `TradingGuardrails`, `TradeRecommendation`, `TradingDailyLog`, the Robinhood OAuth service, and their associated tests.

The most critical issue is a logic bug in the guardrail amount calculation that makes the per-trade dollar limit completely ineffective for market orders. A related missing-authorization issue means the trade execution endpoint is reachable by unauthenticated callers, and a `FirstAsync` call in the OAuth exchange path will throw instead of returning a clean error when no client registration exists.

The test suite is well-structured and covers the happy path and several edge cases, but the market-order guardrail bypass is not tested, which is why it was missed.

---

## Critical Issues

### CR-01: Market orders bypass the per-trade dollar guardrail

**File:** `backend/src/Stockr.Api/Controllers/AgentController.cs:70`

**Issue:** `estimatedAmount` is computed as `request.Quantity * (request.LimitPrice ?? 0)`. When a caller submits a market order (`LimitPrice` is `null`), `estimatedAmount` evaluates to `0`. The subsequent guardrail call receives `$0`, which passes both the "must be positive" check and the per-trade ceiling check. A caller can submit a market order for any quantity (e.g., 1000 shares of a $500 stock) and the guardrails will silently approve it. The intent of the limits is entirely defeated for market orders.

**Fix:** Reject market orders until a price estimate is available, or require `LimitPrice` when `OrderType` is `"market"` and use a reasonable fallback (e.g., last known price from `IRobinhoodService`). At minimum, refuse market orders with no price estimate rather than defaulting to zero:

```csharp
// Option A: Require a price for guardrail evaluation
if (request.LimitPrice is null or <= 0)
    return BadRequest(new { error = "A limit price (or estimated price) is required for guardrail evaluation." });

var estimatedAmount = request.Quantity * request.LimitPrice.Value;
```

---

### CR-02: `AgentController` and `RobinhoodAuthController` have no authentication requirement

**File:** `backend/src/Stockr.Api/Controllers/AgentController.cs:14`
**File:** `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs:14`

**Issue:** Neither controller has an `[Authorize]` attribute. If the application does not apply a global authorization policy (via middleware or a default policy in `Program.cs`), every endpoint — including `POST /api/agent/execute-trade` and `GET /api/robinhood/auth/status` — is accessible to anonymous callers. The `_currentUser.GetUserId()` call inside `ExecuteTrade`, `StoreTokenAsync`, and `Disconnect` will return whatever the unauthenticated identity resolves to, potentially writing trade recommendations or deleting tokens for the wrong user.

**Fix:** Add `[Authorize]` to both controllers:

```csharp
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AgentController : ControllerBase { ... }
```

```csharp
[ApiController]
[Route("api/robinhood/auth")]
[Authorize]
public class RobinhoodAuthController : ControllerBase { ... }
```

The `/api/robinhood/auth/login` and `/api/robinhood/auth/mfa` endpoints accept credentials and should remain anonymous, so add `[AllowAnonymous]` explicitly on those two actions if the class-level `[Authorize]` is applied.

---

### CR-03: `FirstAsync` throws when no client registration exists during OAuth code exchange

**File:** `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs:83`

**Issue:** `ExchangeCodeAsync` calls `_dbContext.RobinhoodClientRegistrations.FirstAsync(cancellationToken)` with no predicate. If no registration row exists (e.g., the dynamic registration step was never reached, or the database was reset), EF Core throws `InvalidOperationException: Sequence contains no elements`. This unhandled exception propagates out of `ExchangeCodeAsync`, bypasses the `return false` error path, and surfaces as an unhandled 500 to the caller.

**Fix:** Use `FirstOrDefaultAsync` and handle the null case gracefully:

```csharp
var registration = await _dbContext.RobinhoodClientRegistrations
    .FirstOrDefaultAsync(cancellationToken);

if (registration is null)
{
    _logger.LogWarning("No Robinhood client registration found during code exchange");
    return false;
}
```

---

### CR-04: `RobinhoodAuthController.Login` / `SubmitMfa` store empty-string tokens on partial auth-service responses

**File:** `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs:53-57`
**File:** `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs:95-99`

**Issue:** When the upstream auth service returns `success: true` but omits `access_token` or `refresh_token` from the JSON response, the code falls back to `""`. `StoreTokenAsync` then persists empty-string tokens to the database. Any subsequent call to `GetValidTokenAsync` will return an empty string instead of `null`, causing Robinhood API requests to fail with an opaque auth error rather than triggering a proper reconnect flow.

**Fix:** Validate that the tokens are non-empty before calling `StoreTokenAsync`, and treat empty tokens as a failed login:

```csharp
var accessToken = result.TryGetProperty("access_token", out var at) ? at.GetString() ?? "" : "";
var refreshToken = result.TryGetProperty("refresh_token", out var rt) ? rt.GetString() ?? "" : "";

if (string.IsNullOrEmpty(accessToken))
{
    // Treat as failure — auth service signaled success but returned no token
    success = false;
}
else
{
    await StoreTokenAsync(accessToken, refreshToken, expiresIn, ct);
}
```

---

## Warnings

### WR-01: `IsConnectedAsync` does not check token expiry, inconsistent with `Status` endpoint

**File:** `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs:213-218`

**Issue:** `IsConnectedAsync` returns `true` if any `RobinhoodToken` row exists for the user, regardless of whether it is expired. The `RobinhoodAuthController.Status` endpoint performs the correct check (`t.ExpiresAt > DateTime.UtcNow`). Any consumer of `IRobinhoodOAuthService.IsConnectedAsync` will receive stale "connected" state for users whose tokens have expired but not been refreshed.

**Fix:**
```csharp
public async Task<bool> IsConnectedAsync(CancellationToken cancellationToken = default)
{
    var userId = _currentUser.GetUserId();
    return await _dbContext.RobinhoodTokens
        .AnyAsync(t => t.UserId == userId && t.ExpiresAt > DateTime.UtcNow, cancellationToken);
}
```

---

### WR-02: `ValidateTradeAsync` and `RecordTradeAsync` use different user ID sources — inconsistency risk

**File:** `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs:38`
**File:** `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs:47`

**Issue:** `ValidateTradeAsync` reads the current user from `_currentUser.GetUserId()` internally. `RecordTradeAsync` accepts `userId` as a parameter. The controller passes `_currentUser.GetUserId()` to `RecordTradeAsync` (matching the validate call), but nothing enforces that callers use the same user ID for both operations. A future caller could validate for user A and record for user B, allowing user A's trade to bypass the daily limit while charging user B's quota. The interface contract is fragile.

**Fix:** Remove the `userId` parameter from `RecordTradeAsync` and read it from `_currentUser` internally, mirroring the pattern used in `ValidateTradeAsync`:

```csharp
public async Task RecordTradeAsync(double amount, CancellationToken cancellationToken = default)
{
    var userId = _currentUser.GetUserId();
    // ... rest of method unchanged
}
```

Update the interface and all callers accordingly.

---

### WR-03: `DiscoverAuthServerAsync` swallows all exceptions broadly, masking misconfiguration

**File:** `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs:235-249`
**File:** `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs:253-279`

**Issue:** Both discovery fallback blocks catch `Exception` (the base type). A programming error such as a `NullReferenceException` inside the discovery logic, or a configuration issue causing `_mcpUrl` to be malformed, will be silently swallowed and logged only at `Information` level. The code proceeds to the next fallback step, potentially making a request to a hardcoded URL that also fails, resulting in a confusing final error rather than an actionable diagnostic.

**Fix:** Narrow the catch clauses to `HttpRequestException` and `JsonException` (the expected failure modes for network/parse errors), or at minimum log at `Warning` level to ensure the information is surfaced in production alerting:

```csharp
catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
{
    _logger.LogWarning(ex, "RFC 9728 discovery failed, trying WWW-Authenticate fallback");
}
```

---

## Info

### IN-01: `TradingDailyLog.UserId` default value of `"default"` could silently bucket unauthenticated writes

**File:** `backend/src/Stockr.Domain/Agent/TradingDailyLog.cs:6`

**Issue:** The property initializer `UserId = "default"` means that if an entity is ever constructed without explicitly setting `UserId`, trades will be attributed to the string `"default"`. This is not a current bug (all callers set UserId), but it creates a silent failure mode that is hard to detect. Using `string.Empty` (matching `TradeRecommendation`) or omitting the default entirely would make an accidental omission fail loudly.

**Fix:**
```csharp
public string UserId { get; set; } = string.Empty;
```

---

### IN-02: Test `ExecuteTrade_ValidTrade_CreatesPendingRecommendationInDb` asserts `recommendationId > 0` but in-memory EF may assign ID 0

**File:** `backend/tests/Stockr.Tests/Api/AgentControllerTests.cs:210`

**Issue:** The test asserts `doc.RootElement.GetProperty("recommendationId").GetInt32() > 0`. The EF Core in-memory provider assigns auto-increment IDs starting at 1, so this passes today. However, the assertion is testing EF identity generation behavior rather than the application's response contract. If the database provider or seeding changes, this assertion could give a false negative. The more important assertion — that a recommendation was persisted — is already covered by the DB query on line 213.

**Fix:** Assert that `recommendationId` is a non-negative integer (or just that the property exists), and rely on the DB query assertion for correctness:

```csharp
Assert.True(doc.RootElement.GetProperty("recommendationId").GetInt32() >= 0);
```

---

_Reviewed: 2026-11-23T00:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
