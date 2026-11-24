---
phase: 06-scheduler-automation
reviewed: 2026-11-24T00:00:00Z
depth: standard
files_reviewed: 5
files_reviewed_list:
  - backend/src/Stockr.Api/Controllers/SignalsController.cs
  - backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs
  - backend/tests/Stockr.Tests/Api/HealthEndpointTests.cs
  - backend/src/Stockr.Api/Program.cs
  - backend/tests/Stockr.Tests/Stockr.Tests.csproj
findings:
  critical: 1
  warning: 3
  info: 2
  total: 6
status: issues_found
---

# Phase 06: Code Review Report

**Reviewed:** 2026-11-24
**Depth:** standard
**Files Reviewed:** 5
**Status:** issues_found

## Summary

This phase introduces `SignalsController` — an authenticated cron-triggered endpoint that fires a background pipeline to generate recommendations for all users. The core design is sound: `IServiceScopeFactory` is used correctly for the scoped DB and service resolution inside the fire-and-forget task, and all per-user exceptions are caught and logged without halting the run.

Two issues require attention before shipping. First, the pipeline integration test (`RunPipeline_PerUserException_ContinuesProcessing`) is silently broken — it sets up a `CreateScope()` mock but the production code calls `CreateAsyncScope()`, so the mock is never invoked and the background task resolves nothing. The test passes vacuously and does not exercise the pipeline at all. Second, the secret comparison uses plain string equality, which is vulnerable to timing attacks.

---

## Critical Issues

### CR-01: Timing Attack on Cron Secret Comparison

**File:** `backend/src/Stockr.Api/Controllers/SignalsController.cs:43`
**Issue:** The cron secret is compared with `!=` (plain string equality). String equality short-circuits on the first differing byte, allowing an attacker to measure response time differences and brute-force the secret one character at a time. This is a known vulnerability for any secret compared over a network interface.
**Fix:** Use `CryptographicOperations.FixedTimeEquals` for a constant-time comparison:
```csharp
using System.Security.Cryptography;
using System.Text;

var providedBytes = Encoding.UTF8.GetBytes(providedSecret ?? "");
var expectedBytes = Encoding.UTF8.GetBytes(expectedSecret);

if (!CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
{
    return Unauthorized();
}
```

---

## Warnings

### WR-01: Pipeline Integration Test Does Not Execute (Silent Broken Test)

**File:** `backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs:156-158`
**Issue:** `mockScopeFactory` is set up with `.Setup(f => f.CreateScope())` but `RunPipelineAsync` calls `_scopeFactory.CreateAsyncScope()` (an extension method on `IServiceScopeFactory`). The mock setup for `CreateScope()` is never invoked. `CreateAsyncScope()` falls through to the unset mock, returning a default `AsyncServiceScope` whose `ServiceProvider` is null. The background task will throw a `NullReferenceException` internally (caught and swallowed by the outer try/catch in `Task.Run`), and `AnalyzeAsync` is never called. The final assertion `mockService.Verify(... Times.AtLeastOnce)` then fails — or if it somehow passes, the test is not measuring what it claims. The test does not validate the fault-tolerance behavior it describes.
**Fix:** `IAsyncDisposable`-based scope mocking requires a different approach. The simplest correct approach is to use a real in-memory `ServiceProvider` that includes both the in-memory `StockrDbContext` and the `mockService`:
```csharp
var services = new ServiceCollection();
services.AddDbContext<StockrDbContext>(o => o.UseInMemoryDatabase(...));
services.AddSingleton<IRecommendationService>(mockService.Object);
// ... seed db ...
var sp = services.BuildServiceProvider();
var scopeFactory = sp.GetRequiredService<IServiceScopeFactory>();
var controller = new SignalsController(scopeFactory, config.Object, logger.Object);
```
This avoids mocking `IServiceScopeFactory` entirely and exercises the real async scope path.

### WR-02: `Task.Delay(500)` as Synchronization in Test is Flaky

**File:** `backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs:175`
**Issue:** The test waits 500 ms for the background `Task.Run` to complete before asserting. On a loaded CI runner this delay may be insufficient, causing intermittent failures. This is a timing-based race condition in the test.
**Fix:** Expose `RunPipelineAsync` as `internal` (with `InternalsVisibleTo`) and test it directly as an async method, eliminating the fire-and-forget indirection in tests. If the fire-and-forget path must be tested, use a `TaskCompletionSource` as a synchronization gate signalled from inside a mock callback instead of a fixed delay.

### WR-03: `http://localhost:4200` Hardcoded in Production CORS Allow-List

**File:** `backend/src/Stockr.Api/Program.cs:158`
**Issue:** The production CORS policy seeds the allowed origins list with `http://localhost:4200`. In a production environment this means any page served from `localhost:4200` on any machine (including an attacker's) can make credentialed cross-origin requests to the production API. While JWT tokens still gate the actual data, this widens the attack surface unnecessarily.
**Fix:** Remove the hardcoded localhost seed from the production branch. The development branch already handles localhost separately. Production should derive all allowed origins from configuration only:
```csharp
// Production: origins come only from configuration
var allowedOrigins = new List<string>();
if (!string.IsNullOrEmpty(configuredFrontendUrl))
    allowedOrigins.Add(configuredFrontendUrl);
// ... ALLOWED_ORIGINS env var additions ...
```

---

## Info

### IN-01: EF InMemory Package Version Mismatch

**File:** `backend/tests/Stockr.Tests/Stockr.Tests.csproj:13`
**Issue:** `Microsoft.EntityFrameworkCore.InMemory` is pinned to `9.0.0` while the project targets `net10.0` and `Microsoft.AspNetCore.TestHost` is at `10.0.0`. EF Core 9.x and EF Core 10.x are separate major versions with different behaviors. This mismatch may cause unexpected query behavior in tests that differ from production (which uses EF Core 10.x via the main project).
**Fix:** Update the package version to match the rest of the stack:
```xml
<PackageReference Include="Microsoft.EntityFrameworkCore.InMemory" Version="10.0.0" />
```

### IN-02: Dual Secret Lookup Redundancy

**File:** `backend/src/Stockr.Api/Controllers/SignalsController.cs:33`
**Issue:** The controller reads `_configuration["CronSecret"]` and then falls back to `Environment.GetEnvironmentVariable("CRON_SECRET")` manually. In .NET, `AddEnvironmentVariables()` (included by default in `WebApplication.CreateBuilder`) already maps environment variables into `IConfiguration` using the `__` separator convention. The manual `GetEnvironmentVariable` fallback is redundant and creates a potential inconsistency if both are set to different values (config wins).
**Fix:** Remove the manual fallback and rely solely on configuration, then map `CRON_SECRET` to `CronSecret` in the environment variable prefix or via `appsettings` mapping. If the current naming must be preserved, document why both lookups are needed.

---

_Reviewed: 2026-11-24_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
