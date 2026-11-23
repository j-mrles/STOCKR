---
phase: 01-bug-fixes
plan: 01
subsystem: backend
tags: [trading, guardrails, agent, persistence, multi-user]
dependency_graph:
  requires: []
  provides: [TradeRecommendation entity, user-scoped guardrails, Pending trade persistence]
  affects: [AgentController, TradingGuardrails, StockrDbContext]
tech_stack:
  added: [TradeRecommendation domain entity, EF Core migration AddTradeRecommendations]
  patterns: [ICurrentUserService injection, DbContext persistence, Pending recommendation pattern]
key_files:
  created:
    - backend/src/Stockr.Domain/Trading/TradeRecommendation.cs
    - backend/src/Stockr.Infrastructure/Migrations/20261123181036_AddTradeRecommendations.cs
    - backend/src/Stockr.Infrastructure/Migrations/20261123181036_AddTradeRecommendations.Designer.cs
  modified:
    - backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs
    - backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs
    - backend/src/Stockr.Domain/Agent/TradingDailyLog.cs
    - backend/src/Stockr.Api/Controllers/AgentController.cs
    - backend/tests/Stockr.Tests/Infrastructure/TradingGuardrailsTests.cs
    - backend/tests/Stockr.Tests/Api/AgentControllerTests.cs
decisions:
  - TradeRecommendation Status is server-set to "Pending" — not user-controllable (T-01-02 mitigation)
  - ICurrentUserService injected into TradingGuardrails constructor — user ID sourced from JWT claims only
  - AgentController now requires StockrDbContext directly for recommendation persistence
metrics:
  duration: ~15 minutes
  completed: 2026-11-23
  tasks_completed: 2
  files_changed: 10
---

# Phase 01 Plan 01: Multi-user guardrails isolation and TradeRecommendation persistence

**One-liner:** User-scoped daily trading limits via ICurrentUserService injection, plus TradeRecommendation entity persisted with Status=Pending replacing the fake "submitted" stub.

## What Was Built

### Task 1: TradeRecommendation entity, DbContext registration, TradingGuardrails user isolation

- Created `TradeRecommendation` domain entity at `Stockr.Domain.Trading` with Id, UserId, Symbol, Side, Quantity, Status (default "Pending"), CreatedAt, UpdatedAt
- Registered `DbSet<TradeRecommendation> TradeRecommendations` in `StockrDbContext` with table config and composite index on `(UserId, Status)`
- Fixed `TradingGuardrails.ValidateTradeAsync`: replaced hardcoded `l.UserId == "default"` with `l.UserId == _currentUser.GetUserId()` via constructor-injected `ICurrentUserService`
- Fixed `TradingDailyLog.UserId` default from `"default"` to `string.Empty`
- Updated `TradingGuardrailsTests` to inject `Mock<ICurrentUserService>` returning `"testuser1"` and updated seeded log UserIds accordingly
- Generated EF Core migration `AddTradeRecommendations`
- All 11 guardrail tests pass

### Task 2: AgentController.ExecuteTrade persists Pending TradeRecommendation

- Added `StockrDbContext` and `ICurrentUserService` constructor injection to `AgentController`
- Removed fake "Trade submitted to Robinhood for execution." stub and dead duplicate `GetPositionsAsync` call
- `ExecuteTrade` now creates a `TradeRecommendation` with Status="Pending", saves to DB, calls `RecordTradeAsync` with the authenticated user ID
- Returns `{ status: "pending", recommendationId, symbol, side, quantity, message }` instead of old fake `status: "submitted"`
- Updated `AgentControllerTests` to inject DbContext (in-memory) and `ICurrentUserService` mock
- Added two new tests: `ExecuteTrade_ValidTrade_CreatesPendingRecommendationInDb` and `ExecuteTrade_ValidTrade_UsesAuthenticatedUserIdForRecordTrade`
- All 12 AgentController tests pass

## Verification Results

```
dotnet build: 0 errors, 8 warnings (pre-existing vulnerability warnings only)
dotnet test --filter TradingGuardrails: Passed 11/11
dotnet test --filter AgentController: Passed 12/12
grep '"default"' TradingGuardrails.cs: no matches
grep 'ICurrentUserService' TradingGuardrails.cs: found
grep 'TradeRecommendations' StockrDbContext.cs: found
grep 'status = "pending"' AgentController.cs: found
grep '"Trade submitted to Robinhood for execution."' AgentController.cs: no matches
```

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Anonymous object inaccessible via dynamic across assemblies in test**
- **Found during:** Task 2 test execution
- **Issue:** `ExecuteTrade_ValidTrade_CreatesPendingRecommendationInDb` used `dynamic` to access anonymous object properties, which throws `RuntimeBinderException` when the object is from a different assembly
- **Fix:** Replaced `dynamic` access with `System.Text.Json.JsonSerializer.Serialize` + `JsonDocument.Parse` to inspect response properties
- **Files modified:** `backend/tests/Stockr.Tests/Api/AgentControllerTests.cs`
- **Commit:** 6620f266

## Known Stubs

None — all behaviors wired to real DB persistence.

## Threat Flags

None — all new surface was accounted for in the plan's threat model (T-01-01 through T-01-04).

## Commits

| Task | Commit | Description |
|------|--------|-------------|
| Task 1 | eae6599e | feat(01-01): TradeRecommendation entity, DbContext registration, TradingGuardrails user isolation |
| Task 2 | 6620f266 | feat(01-01): AgentController.ExecuteTrade persists Pending TradeRecommendation |

## Self-Check: PASSED

- `backend/src/Stockr.Domain/Trading/TradeRecommendation.cs` — FOUND
- `backend/src/Stockr.Infrastructure/Migrations/20261123181036_AddTradeRecommendations.cs` — FOUND
- `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs` — FOUND (contains ICurrentUserService)
- `backend/src/Stockr.Api/Controllers/AgentController.cs` — FOUND (contains TradeRecommendations.Add, status="pending")
- Commit eae6599e — FOUND
- Commit 6620f266 — FOUND
