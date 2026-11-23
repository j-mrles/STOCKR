---
phase: 03-recommendation-reasoning
plan: "02"
subsystem: backend
tags: [recommendation-service, gemini, semantic-kernel, tdd, signal-pipeline, validation]
dependency_graph:
  requires:
    - TradeRecommendation domain entity (Plan 01)
    - IRecommendationRepository interface (Plan 01)
    - ISignalServiceClient interface (Plan 01)
    - IRecommendationService interface (Plan 01)
    - SignalDtos (Plan 01)
    - RecommendationResponse DTO (Plan 01)
  provides:
    - RecommendationService — full Gemini reasoning pipeline implementation
    - RecommendationServiceTests — 3 service-level unit tests
  affects:
    - backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs
tech_stack:
  added: []
  patterns:
    - Semantic Kernel InvokePromptAsync for single-turn Gemini JSON requests
    - Regex.Replace to strip markdown fences before JSON deserialization
    - Null-forgiving operator (!) after explicit enum validation guards
    - private record GeminiRecommendation with JsonPropertyName for snake_case risk_level
    - Evidence quality retry: single retry with correction hint appended to prompt
key_files:
  created:
    - backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs
    - backend/tests/Stockr.Tests/Recommendations/RecommendationServiceTests.cs
  modified: []
decisions:
  - "Used InvokePromptAsync (not ChatCompletion) for single-turn structured JSON — simpler than ChatHistory, no function calling needed"
  - "GeminiRecommendation fields declared nullable (string?) to handle JSON deserialization; validated before TradeRecommendation construction with ! operator"
  - "Evidence retry appends correction hint to same prompt; second response accepted regardless of evidence quality (retry-once policy per plan spec)"
metrics:
  duration: "~5 minutes"
  completed: "2026-11-23"
  tasks_completed: 1
  files_created: 2
  tests_added: 3
---

# Phase 3 Plan 02: RecommendationService Summary

**One-liner:** RecommendationService orchestrates signals-to-Gemini pipeline with structured JSON parsing, evidence quality retry, enum validation, and markdown fence stripping.

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 (RED) | Failing tests for RecommendationService | 877fe8ea | RecommendationServiceTests.cs |
| 1 (GREEN) | RecommendationService implementation | 4339f848 | RecommendationService.cs |

## What Was Built

### RecommendationService
Full implementation of `IRecommendationService` at `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs`:

**AnalyzeAsync pipeline:**
1. Fetch symbols from watchlist — empty watchlist returns immediately (no signal call)
2. Guard: `symbols.Count > 50` throws `ArgumentException`
3. Call signal engine — filter to `signal == "ok"` symbols only; log skipped count
4. Build Semantic Kernel once per analysis run
5. For each valid signal, call `InvokeGeminiAsync` sequentially
6. Validate all enum fields (`Action`, `Strength`, `RiskLevel`, `Reasoning`) — invalid values skip the symbol with a Warning log
7. `AddAsync` each valid recommendation, return persisted list

**InvokeGeminiAsync:**
- Formats 15 indicator values into a structured prompt block
- Calls `CallGeminiAsync` with `SystemPrompt + "\n\n" + userPrompt`
- Evidence quality check: `TradeRecommendation.HasNumericEvidence` — retries once with correction hint if no digits found
- Validates Action/Strength/RiskLevel/Reasoning — returns null on any failure

**CallGeminiAsync:**
- `kernel.InvokePromptAsync` for single-turn inference
- Strips markdown fences: `Regex.Replace(raw, @"` ``` `[a-z]*\n?|` ``` `", "")`
- JSON deserializes into `GeminiRecommendation` private record with `PropertyNameCaseInsensitive`

**GetActiveRecommendationsAsync:**
- Delegates to `_repository.GetActiveAsync(userId, ct)`
- Maps each entity via `RecommendationResponse.FromEntity`

**BuildKernel:**
- `AddGoogleAIGeminiChatCompletion(modelId: "gemini-2.5-flash", apiKey: _apiKey)`
- `#pragma warning disable SKEXP0070` as required by Semantic Kernel experimental API

### Tests (3 new, 37 total Phase3 passing)
- `AnalyzeAsync_EmptyWatchlist_ReturnsEmptyList` — verifies signal client never called
- `AnalyzeAsync_AllInsufficientData_ReturnsEmptyList` — verifies AddAsync never called when all signals are insufficient_data
- `GetActiveRecommendationsAsync_ReturnsMappedDtos` — verifies 2 entity records map correctly to RecommendationResponse DTOs

## Deviations from Plan

None — plan executed exactly as written.

## Known Stubs

None — all methods contain real implementation logic. The Gemini call path is live (requires GOOGLE_AI_API_KEY at runtime). Tests mock at the service boundary (watchlist, signal client, repository) rather than mocking Gemini, per plan specification.

## Threat Surface

The plan's threat model is fully addressed:
- **T-03-04 (Tampering — Gemini response):** All 5 response fields validated against enum sets before construction; `null` fields cause symbol skip; markdown fences stripped before JSON parsing.
- **T-03-05 (Symbol injection):** Only symbols from `IWatchlistRepository.GetSymbolsAsync` reach the Gemini prompt; upstream WatchlistController regex `^[A-Za-z0-9.]{1,10}$` ensures no freeform user text.
- **T-03-07 (DoS):** `symbols.Count > 50` guard applied before signal engine call; sequential per-symbol Gemini invocations prevent burst.

## Self-Check: PASSED

- [x] `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs` — FOUND
- [x] `backend/tests/Stockr.Tests/Recommendations/RecommendationServiceTests.cs` — FOUND
- [x] Commit 877fe8ea (RED tests) — FOUND
- [x] Commit 4339f848 (GREEN implementation) — FOUND
- [x] All 37 Phase3 tests pass (`dotnet test --filter "Category=Phase3"` exits 0)
- [x] `dotnet build src/Stockr.Infrastructure -v q` exits 0
