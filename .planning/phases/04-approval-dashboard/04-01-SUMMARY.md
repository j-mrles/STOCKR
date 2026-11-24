---
phase: 04-approval-dashboard
plan: 01
subsystem: backend
tags: [recommendations, indicators, approve-reject, ef-migration, tdd]
dependency_graph:
  requires: []
  provides: [IndicatorsJson-persistence, approve-endpoint, reject-endpoint, SetStatusAsync, GetByIdAndUserAsync]
  affects: [04-02-angular-dashboard]
tech_stack:
  added: []
  patterns: [TDD-red-green, user-scoped-query, 404-for-idor-prevention]
key_files:
  created:
    - backend/tests/Stockr.Tests/Infrastructure/RecommendationRepositoryPhase4Tests.cs
    - backend/tests/Stockr.Tests/Api/RecommendationsControllerPhase4Tests.cs
    - backend/src/Stockr.Infrastructure/Migrations/20261124154524_AddIndicatorsJson.cs
    - backend/src/Stockr.Infrastructure/Migrations/20261124154524_AddIndicatorsJson.Designer.cs
  modified:
    - backend/src/Stockr.Domain/Trading/TradeRecommendation.cs
    - backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs
    - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs
    - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationRepository.cs
    - backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs
    - backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs
    - backend/src/Stockr.Api/Controllers/RecommendationsController.cs
    - backend/src/Stockr.Infrastructure/Migrations/StockrDbContextModelSnapshot.cs
decisions:
  - "Return 404 for both not-found and wrong-user approve/reject to prevent IDOR enumeration (T-04-03)"
  - "Status field already existed on TradeRecommendation so no second EF migration was needed"
metrics:
  duration: "~5 minutes"
  completed: "2026-11-24T15:46:49Z"
  tasks_completed: 2
  files_changed: 12
---

# Phase 04 Plan 01: Backend Foundation for Approval Dashboard Summary

**One-liner:** IndicatorsJson JSON column persisted on TradeRecommendation with EF migration, enriched RecommendationResponse DTO with deserialized IndicatorDataDto, and approve/reject HTTP endpoints with user-ownership enforcement via GetByIdAndUserAsync.

## Tasks Completed

| Task | Name | Commit | Key Files |
|------|------|--------|-----------|
| 1 | IndicatorsJson persistence + enriched DTO + Wave 0 tests | fd6a946b | TradeRecommendation.cs, RecommendationResponse.cs, RecommendationService.cs, AddIndicatorsJson migration, Phase4 test suite (4 tests) |
| 2 | Approve/reject endpoints + Status field + tests | e6e32cd5 | RecommendationsController.cs, IRecommendationService.cs, IRecommendationRepository.cs, RecommendationRepository.cs, controller tests (6 tests) |

## Verification

- `dotnet test --filter "Category=Phase4"`: Passed 10/10 tests (0 failures)
- `dotnet build --no-restore`: Build succeeded, 0 errors, 4 warnings (pre-existing NU1903/NU1510)

## What Was Built

### Task 1: IndicatorsJson Persistence

- `TradeRecommendation.IndicatorsJson` — nullable `string?` property added to domain entity
- `RecommendationService.AnalyzeAsync` — serializes `signal.Indicators` to `rec.IndicatorsJson` via `JsonSerializer.Serialize` before calling `AddAsync`
- `RecommendationResponse` record — new `IndicatorDataDto? IndicatorData` parameter; `FromEntity` deserializes `IndicatorsJson` using `JsonSerializer.Deserialize<IndicatorDataDto>`
- EF Core migration `AddIndicatorsJson` — adds nullable `TEXT` column to `TradeRecommendations` table

### Task 2: Approve/Reject Endpoints

- `IRecommendationService.SetStatusAsync(id, userId, status, ct)` — returns `bool` (true if found+updated, false if not found or wrong user)
- `IRecommendationRepository.GetByIdAndUserAsync(id, userId, ct)` — user-scoped query using `.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId)`
- `POST /api/recommendations/{id}/approve` — returns 202 Accepted or 404 Not Found
- `POST /api/recommendations/{id}/reject` — returns 202 Accepted or 404 Not Found

## Threat Model Compliance

| Threat | Disposition | Implementation |
|--------|-------------|----------------|
| T-04-01: Elevation of Privilege on approve/reject | Mitigated | `GetByIdAndUserAsync` enforces `UserId == authenticatedUserId` before status update |
| T-04-03: 404 vs 403 IDOR enumeration | Mitigated | Both not-found and wrong-user cases return 404 — no ownership information leaked |
| T-04-02: Double-submit idempotency | Accepted | Re-setting same status is harmless; Phase 5 adds order idempotency per ORD-03 |

## Deviations from Plan

### Noted Differences

**1. No AddRecommendationStatus migration needed**
- **Found during:** Task 2
- **Issue:** Plan step 8 says "if Status was added, generate EF migration AddRecommendationStatus"
- **Resolution:** `TradeRecommendation.Status` already existed from Phase 3 (`ExpandTradeRecommendations` migration). No migration needed — this is correct behavior per the plan's conditional phrasing.

No other deviations — plan executed as written.

## Known Stubs

None. All new endpoints are fully wired to service and repository implementations.

## Self-Check: PASSED

- `backend/src/Stockr.Domain/Trading/TradeRecommendation.cs` — FOUND, contains `IndicatorsJson`
- `backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs` — FOUND, contains `IndicatorData`
- `backend/src/Stockr.Api/Controllers/RecommendationsController.cs` — FOUND, contains `approve` and `reject`
- `backend/src/Stockr.Infrastructure/Migrations/20261124154524_AddIndicatorsJson.cs` — FOUND
- `backend/tests/Stockr.Tests/Infrastructure/RecommendationRepositoryPhase4Tests.cs` — FOUND, `[Trait("Category", "Phase4")]`
- `backend/tests/Stockr.Tests/Api/RecommendationsControllerPhase4Tests.cs` — FOUND, `[Trait("Category", "Phase4")]`
- Commit fd6a946b — FOUND
- Commit e6e32cd5 — FOUND
