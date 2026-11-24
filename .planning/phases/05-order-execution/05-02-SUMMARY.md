---
phase: 05-order-execution
plan: 02
subsystem: backend
tags: [order-execution, dotnet, ef-core, tdd, idempotency, audit-log]
dependency_graph:
  requires: [05-01 — POST /orders/execute in auth_service]
  provides: [ApproveAndExecuteAsync in .NET backend, OrderAttempt audit log, EF migration AddOrderExecutionSchema]
  affects: [frontend approvals component — Approve endpoint now returns orderId and 422 on tradability failure]
tech_stack:
  added: []
  patterns: [TDD red-green, typed HttpClient, EF Core optimistic concurrency, audit-first write]
key_files:
  created:
    - backend/src/Stockr.Domain/Trading/OrderAttempt.cs
    - backend/src/Stockr.Application/Orders/Abstractions/IPythonOrderService.cs
    - backend/src/Stockr.Application/Recommendations/Abstractions/IOrderAttemptRepository.cs
    - backend/src/Stockr.Application/Recommendations/Dtos/ApproveResult.cs
    - backend/src/Stockr.Infrastructure/Orders/PythonOrderService.cs
    - backend/src/Stockr.Infrastructure/Persistence/OrderAttemptRepository.cs
    - backend/src/Stockr.Infrastructure/Migrations/20261124201655_AddOrderExecutionSchema.cs
    - backend/tests/Stockr.Tests/Api/RecommendationsApproveOrderTests.cs
    - backend/tests/Stockr.Tests/Infrastructure/OrderAttemptRepositoryTests.cs
  modified:
    - backend/src/Stockr.Domain/Trading/TradeRecommendation.cs
    - backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs
    - backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs
    - backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs
    - backend/src/Stockr.Infrastructure/DependencyInjection.cs
    - backend/src/Stockr.Api/Controllers/RecommendationsController.cs
    - backend/tests/Stockr.Tests/Recommendations/RecommendationServiceTests.cs
    - backend/tests/Stockr.Tests/Api/RecommendationsControllerPhase4Tests.cs
decisions:
  - TradeRecommendation.OrderId configured as IsConcurrencyToken in fluent config (not attribute) for clean domain model
  - Single migration AddOrderExecutionSchema covers both OrderAttempts table and OrderId column on TradeRecommendations
  - Audit write (OrderAttempt) committed before recommendation SaveChanges so audit survives concurrency exceptions
  - RecommendationService constructor extended with IPythonOrderService + IOrderAttemptRepository + StockrDbContext
metrics:
  duration: ~4 minutes
  completed: 2026-11-24T20:21:00Z
  tasks_completed: 2
  files_created: 9
  files_modified: 8
requirements: [ORD-01, ORD-02, ORD-03, ORD-04]
---

# Phase 05 Plan 02: .NET Order Execution Wiring Summary

**One-liner:** .NET backend wired to call POST /orders/execute via IPythonOrderService typed HttpClient, with OrderAttempt audit log, EF IsConcurrencyToken idempotency guard, and 6 xUnit tests covering all ORD requirements.

## What Was Built

### Task 1: Contracts

New types added to Application/Domain layers:

- **`OrderAttempt`** entity (`Stockr.Domain.Trading`) — audit record with `Outcome` (Placed/PreflightFailed/RobinhoodRejected/Error), `OrderId?`, `RejectionReason?`, `AttemptedAt`
- **`IPythonOrderService`** + **`OrderExecutionResult`** record — typed client interface returning `(Success, OrderId?, ErrorMessage?, IsTradabilityFailure)`
- **`IOrderAttemptRepository`** — `AddAsync` + `SaveChangesAsync`
- **`ApproveResult`** DTO record — `(Success, NotFound, AlreadyExecuted, OrderId?, ErrorMessage?)`
- `IRecommendationService.ApproveAndExecuteAsync` method signature added
- `TradeRecommendation.OrderId` nullable string added

### Task 2: Implementation

**PythonOrderService** (`Stockr.Infrastructure.Orders`):
- Sealed typed `HttpClient` class using same `SignalService:BaseUrl` config key as `SignalServiceClient`
- POSTs `{symbol, quantity, user_id}` to `/orders/execute`
- Maps HTTP 400 response to `IsTradabilityFailure=true`; all non-success to `Success=false` with `ErrorMessage` from `{"detail": "..."}`
- Wraps in try/catch — returns `Success=false` on network exception

**OrderAttemptRepository** (`Stockr.Infrastructure.Persistence`):
- Minimal repository: `AddAsync` + `SaveChangesAsync` delegating to `StockrDbContext`

**RecommendationService.ApproveAndExecuteAsync**:
1. `GetByIdAndUserAsync` → 404 guard (also covers wrong-user IDOR per T-05-05/T-05-08)
2. `rec.OrderId != null` → return `AlreadyExecuted=true` (idempotency, no Python call)
3. Call `IPythonOrderService.ExecuteOrderAsync`
4. Write `OrderAttempt` regardless of outcome (audit-first — satisfies T-05-07)
5. On success: set `rec.OrderId`, `rec.Status="Approved"`, `SaveChangesAsync()` with `DbUpdateConcurrencyException` catch (T-05-06)
6. Return typed `ApproveResult`

**RecommendationsController.Approve()**:
```
NotFound    → 404
AlreadyExecuted → 200 OK  {orderId, idempotent: true}
Success     → 202 Accepted {orderId}
_           → 422 Unprocessable {error}
```

**StockrDbContext**:
- `DbSet<OrderAttempt> OrderAttempts`
- `OrderAttempt` entity config: `ToTable("OrderAttempts")`, two indexes (RecommendationId; UserId+AttemptedAt), Symbol/Outcome max lengths
- `TradeRecommendation.OrderId` configured with `.HasMaxLength(50).IsConcurrencyToken()`

**EF Migration** `AddOrderExecutionSchema`:
- Adds `OrderId nvarchar(50)` to `TradeRecommendations` (nullable, concurrency token)
- Creates `OrderAttempts` table with all columns and indexes

**DependencyInjection**:
- `services.AddHttpClient<IPythonOrderService, PythonOrderService>()`
- `services.AddScoped<IOrderAttemptRepository, OrderAttemptRepository>()`

## TDD Execution

**RED commit:** `a3771ffd` — 6 failing tests (compilation error — interface not implemented)

**GREEN commit:** `d20e714e` — full implementation; all 117 tests pass (6 new + 111 pre-existing)

No REFACTOR phase needed — implementation matches plan spec.

## Test Coverage

| Test | Scenario | Result |
|------|----------|--------|
| Approve_ReturnsAccepted_WithOrderId_WhenPythonSucceeds | Success=true, OrderId="ord-1" | 202 Accepted with orderId |
| Approve_ReturnsOk_WithIdempotentTrue_WhenAlreadyExecuted | AlreadyExecuted=true | 200 OK with idempotent=true |
| Approve_ReturnsUnprocessableEntity_WhenTradabilityFails | Success=false, ErrorMessage set | 422 with error |
| Approve_ReturnsNotFound_WhenRecommendationNotFound | NotFound=true | 404 |
| AddAsync_PersistsOrderAttemptWithPlacedOutcome | Outcome="Placed", OrderId set | persisted correctly |
| AddAsync_PersistsOrderAttemptWithPreflightFailedOutcome | Outcome="PreflightFailed", RejectionReason set | persisted correctly |

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Phase4 controller tests broke when Approve() was updated to call ApproveAndExecuteAsync**
- **Found during:** GREEN phase (full suite run after implementation)
- **Issue:** 4 Phase4 tests mocked `SetStatusAsync` for the approve path, but `Approve()` now delegates to `ApproveAndExecuteAsync`. Tests threw `NullReferenceException` at the new result property access.
- **Fix:** Updated 4 Phase4 tests to mock `ApproveAndExecuteAsync` instead. `SetStatusAsync_SetsStatusApproved_AfterApprove` renamed to `ApproveAndExecuteAsync_CalledWithCorrectIds_AfterApprove` to reflect the new assertion.
- **Files modified:** `backend/tests/Stockr.Tests/Api/RecommendationsControllerPhase4Tests.cs`
- **Commit:** `d20e714e`

**2. [Rule 1 - Bug] Existing RecommendationServiceTests broke due to constructor signature change**
- **Found during:** GREEN phase build
- **Issue:** `RecommendationService` constructor extended with 3 new parameters; existing test factory method had no corresponding arguments.
- **Fix:** Added `Mock<IPythonOrderService>`, `Mock<IOrderAttemptRepository>`, and in-memory `StockrDbContext` to test class and `CreateService()` factory.
- **Files modified:** `backend/tests/Stockr.Tests/Recommendations/RecommendationServiceTests.cs`
- **Commit:** `d20e714e`

## Known Stubs

None — all wiring is complete. `RecommendationsController.Approve()` calls `ApproveAndExecuteAsync` which calls `IPythonOrderService`. The frontend approvals component receives the new response shape (orderId / idempotent / error) but displaying it inline is plan 05-03.

## Threat Flags

No new threat surface beyond plan's threat register. All mitigations from T-05-05 through T-05-09 implemented:
- T-05-05/T-05-08: `GetByIdAndUserAsync(id, userId)` returns null → 404 (no ownership leak)
- T-05-06: `IsConcurrencyToken()` on `OrderId`; `DbUpdateConcurrencyException` caught → idempotent response
- T-05-07: `OrderAttempt` written and committed before `SaveChanges` on recommendation
- T-05-09: Symbol comes from stored `TradeRecommendation`, not request body; quantity hardcoded to 1

## Self-Check: PASSED

- `backend/src/Stockr.Domain/Trading/OrderAttempt.cs` exists: FOUND
- `backend/src/Stockr.Application/Orders/Abstractions/IPythonOrderService.cs` exists: FOUND
- `backend/src/Stockr.Infrastructure/Orders/PythonOrderService.cs` exists: FOUND
- `backend/src/Stockr.Infrastructure/Persistence/OrderAttemptRepository.cs` exists: FOUND
- `backend/src/Stockr.Infrastructure/Migrations/20261124201655_AddOrderExecutionSchema.cs` exists: FOUND
- Contract commit `b6989e1c` exists: FOUND
- RED commit `a3771ffd` exists: FOUND
- GREEN commit `d20e714e` exists: FOUND
- All 6 Phase5 tests pass: CONFIRMED
- Full suite 117/117 pass: CONFIRMED
