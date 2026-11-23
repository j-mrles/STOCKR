---
phase: 03-recommendation-reasoning
plan: "01"
subsystem: backend
tags: [domain-entity, repository, signal-client, ef-migration, unit-tests, tdd]
dependency_graph:
  requires: []
  provides:
    - TradeRecommendation domain entity with expiry calculation and validation helpers
    - IRecommendationRepository interface
    - ISignalServiceClient interface
    - IRecommendationService interface
    - SignalDtos (IndicatorDataDto, SymbolSignalDto, SignalResponse) with snake_case mapping
    - RecommendationResponse DTO with FromEntity factory
    - RecommendationRepository EF Core implementation
    - SignalServiceClient HTTP client implementation
    - EF migration ExpandTradeRecommendations (TradeRecommendations table with composite index)
  affects:
    - backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs
    - backend/src/Stockr.Infrastructure/Migrations/
tech_stack:
  added: []
  patterns:
    - EF Core InMemory for repository tests
    - JsonPropertyName attributes for Python snake_case JSON mapping
    - TimeZoneInfo.FindSystemTimeZoneById("America/New_York") for ET market hours
    - xUnit with [Trait("Category", "Phase3")] for test categorization
key_files:
  created:
    - backend/src/Stockr.Domain/Trading/TradeRecommendation.cs
    - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationRepository.cs
    - backend/src/Stockr.Application/Recommendations/Abstractions/ISignalServiceClient.cs
    - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs
    - backend/src/Stockr.Application/Recommendations/Dtos/SignalDtos.cs
    - backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs
    - backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs
    - backend/src/Stockr.Infrastructure/Recommendations/SignalServiceClient.cs
    - backend/src/Stockr.Infrastructure/Migrations/20261123210108_ExpandTradeRecommendations.cs
    - backend/tests/Stockr.Tests/Recommendations/ExpiryCalculationTests.cs
    - backend/tests/Stockr.Tests/Recommendations/RecommendationValidationTests.cs
    - backend/tests/Stockr.Tests/Recommendations/EvidenceQualityTests.cs
    - backend/tests/Stockr.Tests/Recommendations/RecommendationRepositoryTests.cs
  modified:
    - backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs
    - backend/src/Stockr.Infrastructure/Migrations/StockrDbContextModelSnapshot.cs
decisions:
  - "Used IANA timezone ID America/New_York (not Windows ID) for cross-platform compatibility on Linux Docker containers"
  - "Expiry logic: min(generatedAt + 4h, market close) on weekdays before 4 PM ET; plain +4h otherwise"
  - "Infrastructure classes (RecommendationRepository, SignalServiceClient, DbContext update) created in Task 1 as Rule 3 deviation to unblock test compilation"
  - "SignalResponse uses record type with JsonPropertyName for clean snake_case deserialization without a custom converter"
metrics:
  duration: "~15 minutes"
  completed: "2026-11-23"
  tasks_completed: 2
  files_created: 15
  tests_added: 34
---

# Phase 3 Plan 01: Foundation Layer Summary

**One-liner:** TradeRecommendation domain entity, all repository/service interfaces, EF Core migration, signal client, and 34 green Phase3 unit tests.

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 | Domain entity, interfaces, DTOs, test suite | 3938119f | 10 files created |
| 2 | Repository, signal client, DbContext, EF migration | 9462bef7 | 6 files created/modified |

## What Was Built

### Domain Entity
`TradeRecommendation` has 14 properties (Id, UserId, Symbol, Side, Quantity, Status, Action, Strength, Evidence, Reasoning, RiskLevel, CompositeScore, GeneratedAt, ExpiresAt, CreatedAt, UpdatedAt) and 5 static helpers:
- `GetExpiresAt(DateTime generatedAtUtc)` — ET-aware market close expiry calculation
- `IsValidAction`, `IsValidStrength`, `IsValidRiskLevel` — case-sensitive enum validation
- `IsValidReasoning` — rejects null/empty/multi-line strings
- `HasNumericEvidence` — Regex check for at least one digit

### Interfaces
- `IRecommendationRepository` — GetActiveAsync, AddAsync, SaveChangesAsync
- `ISignalServiceClient` — ComputeSignalsAsync(IReadOnlyList<string> symbols)
- `IRecommendationService` — AnalyzeAsync, GetActiveRecommendationsAsync

### DTOs
- `SignalDtos.cs` — `IndicatorDataDto` (15 nullable double fields), `SymbolSignalDto`, `SignalResponse` — all with `[JsonPropertyName]` for Python snake_case compatibility
- `RecommendationResponse.cs` — API response DTO with `FromEntity` factory

### Infrastructure
- `RecommendationRepository` — EF Core implementation with strict `r.ExpiresAt > DateTime.UtcNow` and `OrderByDescending(r => r.CompositeScore)`
- `SignalServiceClient` — HTTP client using `SignalService:BaseUrl` config key with `SIGNAL_SERVICE_URL` env fallback
- `StockrDbContext` updated — `DbSet<TradeRecommendation>` + entity config with composite index on `(UserId, ExpiresAt)`
- EF migration `ExpandTradeRecommendations` created and applied

### Tests (34 total, all passing)
- `ExpiryCalculationTests` — 4 edge cases (10AM weekday, 1PM weekday, after-close, weekend)
- `RecommendationValidationTests` — 15 cases covering all IsValid* methods
- `EvidenceQualityTests` — 5 cases for HasNumericEvidence
- `RecommendationRepositoryTests` — 4 cases: active/expired filtering, strict expiry boundary, ordering, userId isolation

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Created infrastructure classes in Task 1 to unblock test compilation**
- **Found during:** Task 1 test compilation
- **Issue:** `RecommendationRepositoryTests` imports `RecommendationRepository` and references `DbSet<TradeRecommendation>` — both required the infrastructure implementations that were planned for Task 2
- **Fix:** Created `RecommendationRepository`, `SignalServiceClient`, and updated `StockrDbContext` as part of making Task 1's acceptance criteria achievable (tests must pass green)
- **Files modified:** `StockrDbContext.cs`, `RecommendationRepository.cs`, `SignalServiceClient.cs`
- **Impact:** Task 2 work was already complete when reached; Task 2 commit added the EF migration (the only remaining work)

## Known Stubs

None — all implemented classes contain real logic, not stubs.

## Threat Surface

The plan's threat model is fully addressed:
- **T-03-01 (Tampering):** `SignalServiceClient.ComputeSignalsAsync` validates non-null response (throws `InvalidOperationException` on null). Signal value validation before passing to Gemini is Plan 02's responsibility.
- **T-03-02 (Information Disclosure):** `RecommendationRepository.GetActiveAsync` always filters by `userId` parameter, never accepts from request body.
- **T-03-03 (DoS):** Accepted — no additional mitigation needed per threat register.

## Self-Check: PASSED

- [x] `backend/src/Stockr.Domain/Trading/TradeRecommendation.cs` — FOUND
- [x] `backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationRepository.cs` — FOUND
- [x] `backend/src/Stockr.Application/Recommendations/Abstractions/ISignalServiceClient.cs` — FOUND
- [x] `backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs` — FOUND
- [x] `backend/src/Stockr.Application/Recommendations/Dtos/SignalDtos.cs` — FOUND
- [x] `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs` — FOUND
- [x] `backend/src/Stockr.Infrastructure/Recommendations/SignalServiceClient.cs` — FOUND
- [x] Migration `20261123210108_ExpandTradeRecommendations.cs` — FOUND
- [x] All 34 Phase3 tests pass (`dotnet test --filter "Category=Phase3"` exits 0)
- [x] Commits 3938119f and 9462bef7 — FOUND
