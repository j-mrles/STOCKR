---
phase: 03-recommendation-reasoning
reviewed: 2026-11-23T00:00:00Z
depth: standard
files_reviewed: 18
files_reviewed_list:
  - backend/src/Stockr.Api/Controllers/RecommendationsController.cs
  - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationRepository.cs
  - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs
  - backend/src/Stockr.Application/Recommendations/Abstractions/ISignalServiceClient.cs
  - backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs
  - backend/src/Stockr.Application/Recommendations/Dtos/SignalDtos.cs
  - backend/src/Stockr.Domain/Trading/TradeRecommendation.cs
  - backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs
  - backend/src/Stockr.Infrastructure/DependencyInjection.cs
  - backend/src/Stockr.Infrastructure/Migrations/20261123210108_ExpandTradeRecommendations.cs
  - backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs
  - backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs
  - backend/src/Stockr.Infrastructure/Recommendations/SignalServiceClient.cs
  - backend/tests/Stockr.Tests/Recommendations/EvidenceQualityTests.cs
  - backend/tests/Stockr.Tests/Recommendations/ExpiryCalculationTests.cs
  - backend/tests/Stockr.Tests/Recommendations/RecommendationRepositoryTests.cs
  - backend/tests/Stockr.Tests/Recommendations/RecommendationServiceTests.cs
  - backend/tests/Stockr.Tests/Recommendations/RecommendationValidationTests.cs
findings:
  critical: 1
  warning: 4
  info: 3
  total: 8
status: issues_found
---

# Phase 03: Code Review Report

**Reviewed:** 2026-11-23T00:00:00Z
**Depth:** standard
**Files Reviewed:** 18
**Status:** issues_found

## Summary

This phase introduces the Recommendation & Reasoning engine: a signal service client, a Gemini-backed reasoning service, a repository layer, and a REST controller. The architecture is clean — proper interface abstractions, DI registration, domain validation, and a retry pattern for evidence quality. The test suite is thorough on domain logic and repository behavior.

Three concerns warrant attention. The most serious is that `AddAsync` in the repository calls `SaveChangesAsync` immediately but the interface also exposes a separate `SaveChangesAsync`, creating a double-save path that is never used by the calling service. The current behavior (auto-save per record) is functionally correct but introduces unexpected semantics and a silent risk if the save-then-add ordering is ever swapped. The second concern is the Kernel being rebuilt on every call to `AnalyzeAsync`, which also silently swallows exceptions during Gemini invocation (the per-symbol `catch` block drops errors without propagating them, so a failure of the AI key or network is indistinguishable from a legitimately skipped symbol). The third is a missing null guard in `GetUserId()` when the claim is absent, which silently returns `0` and causes the controller to return `Unauthorized` rather than a meaningful error — this is safe today but fragile.

---

## Critical Issues

### CR-01: `RecommendationRepository.AddAsync` Calls `SaveChangesAsync` Internally, Defeating Batching and Creating Duplicate-Save Risk

**File:** `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs:25-29`

**Issue:** `AddAsync` calls `_dbContext.SaveChangesAsync(ct)` immediately after adding the entity. The interface (`IRecommendationRepository`) also declares a standalone `SaveChangesAsync` method. The service (`RecommendationService.AnalyzeAsync`) calls `_repository.AddAsync(rec, ct)` in a loop — this causes one `SaveChanges` call per symbol processed rather than a single commit at the end of the loop. More dangerously, if future callers follow the "add then SaveChangesAsync" pattern expected by the interface (since the method exists), they will trigger a second database write, potentially duplicating records or violating unique constraints. The interface contract is internally inconsistent.

The save-per-add pattern also means a partial failure mid-loop leaves some recommendations persisted and some not, with no rollback.

**Fix:** Remove the `SaveChangesAsync` call from inside `AddAsync` — it should only stage the entity with `_dbContext.TradeRecommendations.Add(recommendation)`. Then have the service (or a unit-of-work wrapper) call `SaveChangesAsync` once after the loop completes. If the intent is truly auto-save per entity, remove the separate `SaveChangesAsync` from the interface entirely to avoid ambiguity.

```csharp
// Option A: Stage only, let caller commit
public async Task AddAsync(TradeRecommendation recommendation, CancellationToken ct = default)
{
    _dbContext.TradeRecommendations.Add(recommendation);
    // No SaveChanges here — caller calls SaveChangesAsync after the loop
}

// In RecommendationService.AnalyzeAsync, after the foreach loop:
await _repository.SaveChangesAsync(ct);
```

---

## Warnings

### WR-01: Kernel Rebuilt on Every `AnalyzeAsync` Call — Gemini Client Is Not Reused

**File:** `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs:90`

**Issue:** `BuildKernel()` is called inside `AnalyzeAsync` on every request, constructing a new `Kernel` and a new Google AI chat completion client each time. Semantic Kernel's `AddGoogleAIGeminiChatCompletion` registers an `HttpClient`-backed service internally. Rebuilding it per-request bypasses `IHttpClientFactory`'s connection pooling, can exhaust sockets under load, and wastes initialization overhead. The `RecommendationService` is registered as `Scoped`, so the kernel lifetime matches the request — building it once in the constructor would be correct here.

**Fix:** Build the kernel once in the constructor and store it as a field.

```csharp
private readonly Kernel _kernel;

public RecommendationService(...)
{
    // ... other assignments ...
    _kernel = BuildKernel();
}

public async Task<IReadOnlyList<TradeRecommendation>> AnalyzeAsync(...)
{
    // ...
    // Remove: var kernel = BuildKernel();
    foreach (var signal in validSignals)
    {
        var geminiResult = await InvokeGeminiAsync(_kernel, signal, ct);
        // ...
    }
}
```

### WR-02: `CallGeminiAsync` Swallows All Exceptions — Gemini Failures Are Indistinguishable from Invalid Responses

**File:** `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs:204-230`

**Issue:** The `catch (Exception ex)` block in `CallGeminiAsync` logs a warning and returns `null`. At the call site in `InvokeGeminiAsync` (line 96-99 in `AnalyzeAsync`), a `null` result causes the symbol to be silently skipped with a `LogWarning`. This means a misconfigured or revoked API key, a network outage, or a Gemini quota exhaustion all look identical to a "symbol with no valid response." The service returns an empty list with no indication that anything went wrong at the infrastructure level. Users and operators have no way to distinguish "Gemini worked but the model declined" from "the AI service is down."

**Fix:** Distinguish transient infrastructure failures from model-level validation failures. At minimum, re-throw `OperationCanceledException` to honor cancellation tokens, and consider logging at `Error` level (not `Warning`) for non-JSON-parse failures (e.g., `HttpRequestException`).

```csharp
catch (OperationCanceledException)
{
    throw; // Always re-throw cancellation
}
catch (JsonException ex)
{
    _logger.LogWarning(ex, "Gemini returned unparseable JSON");
    return null;
}
catch (Exception ex)
{
    _logger.LogError(ex, "Gemini invocation failed with infrastructure error");
    return null; // or throw if you want the whole Analyze to fail fast
}
```

### WR-03: `GetUserId()` Returns `0` on Missing Claim — Silently Fails Authorization

**File:** `backend/src/Stockr.Api/Controllers/RecommendationsController.cs:25-26`

**Issue:** `GetUserId()` returns `0` when `ClaimTypes.NameIdentifier` is absent or non-numeric. Both `Analyze` and `GetRecommendations` check `if (userId == 0) return Unauthorized()`. This is safe as a guard but fragile: `0` is a magic sentinel that could collide with a legitimate userId if the user store ever seeded records starting from `0` (SQLite auto-increment starts at `1`, so this is currently safe, but the logic is not documented). Additionally, if the JWT is valid but the `NameIdentifier` claim is missing (e.g., a misconfigured token issuer), the controller silently returns `401` with no log, making misconfiguration hard to diagnose.

**Fix:** Log a warning when `int.TryParse` fails on a non-null claim value, to surface token configuration issues.

```csharp
private int GetUserId()
{
    var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (raw is null) return 0;
    if (!int.TryParse(raw, out var id))
    {
        _logger.LogWarning("NameIdentifier claim '{Value}' is not a valid integer", raw);
        return 0;
    }
    return id;
}
```

### WR-04: `SignalServiceClient` Sets `BaseAddress` After `HttpClient` May Already Have Been Used

**File:** `backend/src/Stockr.Infrastructure/Recommendations/SignalServiceClient.cs:17-21`

**Issue:** `_httpClient.BaseAddress` is assigned in the constructor. When `IHttpClientFactory` (via `AddHttpClient<ISignalServiceClient, SignalServiceClient>()`) provides a named client that has already been used, assigning `BaseAddress` on a client that has made a prior request throws an `InvalidOperationException`. This is the standard pitfall of configuring `HttpClient` in a constructor rather than via `IHttpClientFactory` named/typed client configuration. Here it is registered as a typed client, which means ASP.NET creates a fresh `HttpClient` per injection — so it works today. But if the DI registration ever changes (e.g., moves to a named client shared across services), this will fail silently at runtime.

The safer pattern is to configure `BaseAddress` at registration time.

**Fix:** Configure the base address in `DependencyInjection.cs` using the factory overload.

```csharp
// In DependencyInjection.cs
services.AddHttpClient<ISignalServiceClient, SignalServiceClient>((sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var baseUrl = config["SignalService:BaseUrl"]
        ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
        ?? "http://localhost:8000";
    client.BaseAddress = new Uri(baseUrl);
});
```

---

## Info

### IN-01: `TradeRecommendation` Domain Entity Has Legacy Fields (`Side`, `Quantity`, `Status`) with No Business Logic

**File:** `backend/src/Stockr.Domain/Trading/TradeRecommendation.cs:10-12`

**Issue:** `Side`, `Quantity`, and `Status` appear to be legacy trade-execution fields that are populated with hardcoded defaults (`Side = side`, `Quantity = 0`, `Status = "Active"`) in the service. They are persisted to the database but never read by the query path (`GetActiveAsync` → `RecommendationResponse`). `Side` is derived mechanically from `Action` (e.g., `"Buy"` → `"buy"`) and adds no information. These fields inflate the domain model and add confusion about what a `TradeRecommendation` represents.

**Fix:** Consider removing `Side`, `Quantity`, and `Status` from `TradeRecommendation` if they are not used by any business logic, or document their intended future use. If `Status` is needed for state management (e.g., marking a recommendation as acted upon), it should have validation logic similar to `IsValidAction`.

### IN-02: `HasNumericEvidence` Regex Is Compiled per Call

**File:** `backend/src/Stockr.Domain/Trading/TradeRecommendation.cs:66-68`

**Issue:** `Regex.IsMatch(evidence, @"\d")` compiles a new `Regex` object on every invocation. For a hot path (called once per symbol per analysis run), this is acceptable but wasteful. The standard .NET practice is to use a static compiled regex.

**Fix:**
```csharp
private static readonly Regex NumericPattern = new(@"\d", RegexOptions.Compiled);

public static bool HasNumericEvidence(string evidence) =>
    NumericPattern.IsMatch(evidence);
```

### IN-03: `RecommendationValidationTests` Does Not Test `IsValidAction(null)` or `IsValidStrength(null)`

**File:** `backend/tests/Stockr.Tests/Recommendations/RecommendationValidationTests.cs:1-95`

**Issue:** The test suite covers `IsValidRiskLevel(null!)` and `IsValidReasoning(null!)` but omits null inputs for `IsValidAction` and `IsValidStrength`. Both methods call `.Contains()` on a string array — passing `null` will throw `NullReferenceException` via LINQ (since `null` is a valid element to match in `Enumerable.Contains` for reference types, it will not throw, but it will return false since the array has no `null` entries). The behavior is correct but untested, leaving a gap if the implementations ever change.

**Fix:** Add null-guard tests for `IsValidAction` and `IsValidStrength`, or update the implementations to explicitly guard against null.

```csharp
[Fact]
public void IsValidAction_Null_ReturnsFalse()
    => Assert.False(TradeRecommendation.IsValidAction(null!));

[Fact]
public void IsValidStrength_Null_ReturnsFalse()
    => Assert.False(TradeRecommendation.IsValidStrength(null!));
```

---

_Reviewed: 2026-11-23T00:00:00Z_
_Reviewer: Claude (gsd-code-reviewer)_
_Depth: standard_
