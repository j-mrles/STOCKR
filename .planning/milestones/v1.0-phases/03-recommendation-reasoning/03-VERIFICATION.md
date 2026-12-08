---
phase: 03-recommendation-reasoning
verified: 2026-11-23T00:00:00Z
status: human_needed
score: 5/5 must-haves verified
overrides_applied: 0
human_verification:
  - test: "POST /api/recommendations/analyze with a real GOOGLE_AI_API_KEY set and symbols on the watchlist"
    expected: "Returns 202 Accepted with a count > 0; persisted TradeRecommendation records appear in the database with Action one of Buy/Hold/Sell, Strength one of Strong/Moderate/Weak, Evidence containing at least one number, Reasoning as a single sentence, RiskLevel one of Low/Medium/High, and ExpiresAt within 4 hours or the next market close"
    why_human: "RecommendationService.InvokeGeminiAsync calls Gemini 2.5 Flash via Semantic Kernel at runtime. Unit tests mock the signal client and repository but cannot exercise the live Gemini path. The JSON parsing, evidence quality retry, enum validation, and markdown-fence stripping all execute inside the live path and cannot be verified programmatically without a real API key."
  - test: "GET /api/recommendations for the same user immediately after a successful analyze run"
    expected: "Returns the recommendations just persisted; repeating the GET call after ExpiresAt has passed returns an empty list (or fewer records)"
    why_human: "Verifies the ExpiresAt filter works end-to-end through the real Postgres database rather than the InMemory test database."
audit_acknowledged:
  milestone: v1.1
  at: 2026-12-08
  status: human_needed
---

# Phase 3: Recommendation & Reasoning Verification Report

**Phase Goal:** The .NET backend calls the Python signal engine, feeds the results to Gemini 2.5 Flash via Semantic Kernel, and persists structured Buy/Hold/Sell recommendations with expiry to the database.
**Verified:** 2026-11-23
**Status:** human_needed
**Re-verification:** No — initial verification

## Goal Achievement

### Observable Truths

| # | Truth | Status | Evidence |
|---|-------|--------|----------|
| 1 | For each symbol processed, the stored recommendation contains an action field that is exactly one of Buy, Hold, or Sell and a strength field that is exactly one of Strong, Moderate, or Weak | ✓ VERIFIED | `TradeRecommendation.IsValidAction` enforces `{"Buy","Hold","Sell"}`; `IsValidStrength` enforces `{"Strong","Moderate","Weak"}`; `RecommendationService.InvokeGeminiAsync` calls both validators and returns null (skipping persistence) on invalid values |
| 2 | The stored recommendation's evidence field contains text that quotes at least one specific signal value — a response with generic text is rejected and retried once | ✓ VERIFIED | `TradeRecommendation.HasNumericEvidence` checks `Regex.IsMatch(evidence, @"\d")`; `InvokeGeminiAsync` calls this after first Gemini response and retries once with `EvidenceCorrectionHint` appended if no digit found |
| 3 | The stored recommendation contains a one-sentence plain-English reasoning field | ✓ VERIFIED | `TradeRecommendation.IsValidReasoning` rejects null, empty, and strings containing `\n` or `\r`; validated in `InvokeGeminiAsync` before construction |
| 4 | The stored recommendation contains a risk_level field that is exactly one of Low, Medium, or High | ✓ VERIFIED | `TradeRecommendation.IsValidRiskLevel` enforces `{"Low","Medium","High"}`; `GeminiRecommendation` record uses `[JsonPropertyName("risk_level")]` to map snake_case JSON |
| 5 | Every recommendation record has GeneratedAt + ExpiresAt; GET /api/recommendations returns only non-expired records | ✓ VERIFIED | `GetExpiresAt` uses IANA `"America/New_York"` timezone; returns `min(+4h, market close)` on weekdays before close, else `+4h`; `RecommendationRepository.GetActiveAsync` filters `r.ExpiresAt > DateTime.UtcNow`; 37 unit tests (including ExpiryCalculationTests and RecommendationRepositoryTests) all pass |

**Score:** 5/5 truths verified

### Required Artifacts

| Artifact | Expected | Status | Details |
|----------|----------|--------|---------|
| `backend/src/Stockr.Domain/Trading/TradeRecommendation.cs` | Domain entity with all Gemini recommendation fields | ✓ VERIFIED | 14 properties, 5 static helpers (GetExpiresAt, IsValidAction, IsValidStrength, IsValidRiskLevel, IsValidReasoning, HasNumericEvidence) |
| `backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationRepository.cs` | Repository abstraction | ✓ VERIFIED | Contains `interface IRecommendationRepository` with GetActiveAsync, AddAsync, SaveChangesAsync |
| `backend/src/Stockr.Application/Recommendations/Abstractions/ISignalServiceClient.cs` | Signal engine HTTP client abstraction | ✓ VERIFIED | Contains `interface ISignalServiceClient` with ComputeSignalsAsync |
| `backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs` | Recommendation service abstraction | ✓ VERIFIED | Contains `interface IRecommendationService` with AnalyzeAsync and GetActiveRecommendationsAsync |
| `backend/src/Stockr.Application/Recommendations/Dtos/SignalDtos.cs` | Signal DTOs with snake_case mapping | ✓ VERIFIED | IndicatorDataDto (15 nullable double fields), SymbolSignalDto, SignalResponse — all with `[JsonPropertyName]` including `composite_score` |
| `backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs` | API response DTO | ✓ VERIFIED | Contains `static RecommendationResponse FromEntity(TradeRecommendation rec)` factory |
| `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs` | EF Core repository implementation | ✓ VERIFIED | `r.ExpiresAt > DateTime.UtcNow` and `OrderByDescending(r => r.CompositeScore)` |
| `backend/src/Stockr.Infrastructure/Recommendations/SignalServiceClient.cs` | HTTP client for Python signal engine | ✓ VERIFIED | `PostAsJsonAsync("/signals/compute", ...)`, `SignalService:BaseUrl` config key with `SIGNAL_SERVICE_URL` env fallback |
| `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs` | Gemini reasoning orchestrator | ✓ VERIFIED | `AddGoogleAIGeminiChatCompletion(modelId: "gemini-2.5-flash")`, system prompt, evidence retry, markdown fence stripping, enum validation |
| `backend/src/Stockr.Api/Controllers/RecommendationsController.cs` | HTTP endpoints | ✓ VERIFIED | `[ApiController]`, `[Route("api/[controller]")]`, `[Authorize]` on class; POST analyze returns 202; GET returns active recommendations |
| `backend/src/Stockr.Infrastructure/DependencyInjection.cs` | DI registrations | ✓ VERIFIED | `AddHttpClient<ISignalServiceClient, SignalServiceClient>()`, `AddScoped<IRecommendationRepository, RecommendationRepository>()`, `AddScoped<IRecommendationService, RecommendationService>()` |
| EF migration `ExpandTradeRecommendations` | Database table with index | ✓ VERIFIED | `20261123210108_ExpandTradeRecommendations.cs` contains `CreateTable("TradeRecommendations")` and `IX_TradeRecommendations_UserId_ExpiresAt` composite index |

### Key Link Verification

| From | To | Via | Status | Details |
|------|----|-----|--------|---------|
| `RecommendationRepository.cs` | `StockrDbContext.cs` | `DbSet<TradeRecommendation>` | ✓ WIRED | `_dbContext.TradeRecommendations` used in GetActiveAsync and AddAsync |
| `SignalServiceClient.cs` | Python signal engine | `POST /signals/compute` | ✓ WIRED | `PostAsJsonAsync("/signals/compute", new { symbols }, ct)` |
| `RecommendationService.cs` | `ISignalServiceClient` | dependency injection | ✓ WIRED | Constructor injects `ISignalServiceClient _signalClient`; called in `AnalyzeAsync` |
| `RecommendationService.cs` | `IRecommendationRepository` | dependency injection | ✓ WIRED | Constructor injects `IRecommendationRepository _repository`; `AddAsync` called per valid recommendation |
| `RecommendationsController.cs` | `IRecommendationService` | dependency injection | ✓ WIRED | `IRecommendationService _recommendationService` constructor-injected; called in both endpoints |
| `DependencyInjection.cs` | `RecommendationService.cs` | `AddScoped` registration | ✓ WIRED | `services.AddScoped<IRecommendationService, RecommendationService>()` present |

### Data-Flow Trace (Level 4)

| Artifact | Data Variable | Source | Produces Real Data | Status |
|----------|---------------|--------|--------------------|--------|
| `RecommendationsController.GetRecommendations` | `recommendations` (IReadOnlyList<RecommendationResponse>) | `_recommendationService.GetActiveRecommendationsAsync` → `_repository.GetActiveAsync` → `_dbContext.TradeRecommendations.Where(...).OrderByDescending(...).ToListAsync()` | Yes — EF Core query against real DB table | ✓ FLOWING |
| `RecommendationService.AnalyzeAsync` | `recommendations` (List<TradeRecommendation>) | `_signalClient.ComputeSignalsAsync` → HTTP POST to Python engine; Gemini via `BuildKernel().InvokePromptAsync` | Yes — live HTTP calls at runtime | ✓ FLOWING (requires runtime API key) |

### Behavioral Spot-Checks

| Behavior | Command | Result | Status |
|----------|---------|--------|--------|
| All 37 Phase3 unit tests pass | `dotnet test tests/Stockr.Tests --filter "Category=Phase3" -v q` | 37 passed, 0 failed | ✓ PASS |
| Full solution builds with no errors | `dotnet build -v q` | 0 errors, 8 pre-existing NuGet warnings | ✓ PASS |
| Full test suite (101 tests) passes | `dotnet test tests/Stockr.Tests -v q` | 101 passed, 0 failed | ✓ PASS |

### Requirements Coverage

| Requirement | Source Plan | Description | Status | Evidence |
|-------------|------------|-------------|--------|----------|
| REC-01 | 03-01-PLAN.md, 03-02-PLAN.md | Gemini produces a Buy/Hold/Sell verdict with Strong/Moderate/Weak strength per symbol | ✓ SATISFIED | `IsValidAction` + `IsValidStrength` enforce exact values; `RecommendationService` skips symbols with invalid Action/Strength; system prompt demands exact enum strings |
| REC-02 | 03-01-PLAN.md, 03-02-PLAN.md | Gemini's response includes an evidence field quoting specific signal values | ✓ SATISFIED | `HasNumericEvidence` checks for digits; evidence retry appends correction hint on failure; persisted only after passing the check |
| REC-03 | 03-02-PLAN.md | Gemini's response includes a one-sentence plain-English reasoning summary | ✓ SATISFIED | `IsValidReasoning` rejects null/empty/multi-line; system prompt demands single sentence |
| REC-04 | 03-01-PLAN.md, 03-02-PLAN.md | Gemini's response includes a Low/Medium/High risk level | ✓ SATISFIED | `IsValidRiskLevel` enforces `{"Low","Medium","High"}`; `GeminiRecommendation.RiskLevel` uses `[JsonPropertyName("risk_level")]` |
| REC-05 | 03-01-PLAN.md, 03-03-PLAN.md | Recommendations stored with expiry (GeneratedAt + 4hrs or market close, whichever first) | ✓ SATISFIED | `GetExpiresAt` implements ET-aware market close logic; `GetActiveAsync` filters `r.ExpiresAt > DateTime.UtcNow`; 4 edge-case tests in `ExpiryCalculationTests` pass |

### Anti-Patterns Found

| File | Line | Pattern | Severity | Impact |
|------|------|---------|----------|--------|
| None | — | — | — | — |

No TODO, FIXME, placeholder, stub, or hardcoded empty-data patterns found in any Phase 3 source files.

### Human Verification Required

#### 1. Live Gemini Pipeline End-to-End

**Test:** With `GOOGLE_AI_API_KEY` set in the environment, call `POST /api/recommendations/analyze` (with a valid JWT for a user who has at least one symbol on their watchlist and the Python signal engine running and reachable).

**Expected:** Returns `202 Accepted` with `{ "count": N }` where N > 0. Inspect the database — each `TradeRecommendations` row has:
- `Action` in `{Buy, Hold, Sell}`
- `Strength` in `{Strong, Moderate, Weak}`
- `Evidence` containing at least one digit
- `Reasoning` as a single sentence (no newlines)
- `RiskLevel` in `{Low, Medium, High}`
- `ExpiresAt` set to `GeneratedAt + 4h` or the next 4 PM ET market close, whichever is sooner

**Why human:** The Gemini call path (`BuildKernel().InvokePromptAsync`) is live-only — unit tests mock at the signal client and repository boundaries. The markdown fence stripping, JSON deserialization, evidence quality retry, and enum validation all run inside this live path and cannot be exercised without a real API key.

#### 2. Expiry Filter Live Verification

**Test:** Call `GET /api/recommendations` immediately after a successful analyze run.

**Expected:** Returns the recommendations just created, in CompositeScore descending order. After manually setting any record's `ExpiresAt` to a past time in the database, a subsequent GET should omit that record.

**Why human:** Verifies the `r.ExpiresAt > DateTime.UtcNow` filter works through the live Postgres database (the unit tests use EF InMemory). Also validates the ordering and the DTO mapping from entity to `RecommendationResponse`.

### Gaps Summary

No gaps. All 5 roadmap success criteria are satisfied by substantive, wired, data-flowing implementations. The only open items are live-runtime behaviors that require a real Gemini API key — these cannot be verified programmatically and are routed to human testing.

---

_Verified: 2026-11-23_
_Verifier: Claude (gsd-verifier)_
