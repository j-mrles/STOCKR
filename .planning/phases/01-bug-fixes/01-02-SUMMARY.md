---
phase: 01-bug-fixes
plan: 02
subsystem: backend
tags: [robinhood, oauth, logging, multi-user, ilogger]
dependency_graph:
  requires: [01-01]
  provides: [user-scoped OAuth token storage, structured ILogger logging]
  affects: [RobinhoodOAuthService, AgentController, RobinhoodAuthController]
tech_stack:
  added: []
  patterns: [ICurrentUserService injection in RobinhoodOAuthService, ILogger<T> structured logging, NullLogger in tests]
key_files:
  created: []
  modified:
    - backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs
    - backend/src/Stockr.Api/Controllers/AgentController.cs
    - backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs
    - backend/tests/Stockr.Tests/Api/AgentControllerTests.cs
decisions:
  - ILogger injected via constructor in all three classes — consistent with ASP.NET Core DI patterns; NullLogger used in tests (no log-output assertions needed)
  - RobinhoodOAuthService logger added in Task 1 together with ICurrentUserService — single constructor change instead of two
  - DiscoverAuthServerAsync fallbacks use LogInformation (expected flow, not errors); token exchange/refresh failures use LogWarning; caught exceptions use LogError
metrics:
  duration: ~10 minutes
  completed: 2026-11-23
  tasks_completed: 2
  files_changed: 4
---

# Phase 01 Plan 02: Robinhood OAuth user scoping and structured logging

**One-liner:** RobinhoodOAuthService tokens scoped to authenticated user via ICurrentUserService injection, plus all 9 Console.WriteLine calls across three files replaced with ILogger<T> structured logging using appropriate log levels.

## What Was Built

### Task 1: Fix RobinhoodOAuthService to use authenticated user ID instead of "default"

- Removed `private const string DefaultUserId = "default"` from `RobinhoodOAuthService`
- Added constructor parameters `ICurrentUserService currentUser` and `ILogger<RobinhoodOAuthService> logger`
- All 5 OAuth methods now call `_currentUser.GetUserId()` to scope token DB operations:
  - `ExchangeCodeAsync` — stores new token under real user ID
  - `RefreshTokenAsync` — reads/updates token for real user ID
  - `GetValidTokenAsync` — reads token for real user ID (two lookups: initial + post-refresh)
  - `IsConnectedAsync` — checks token existence for real user ID
  - `DisconnectAsync` — deletes tokens for real user ID
- Replaced 4 Console.WriteLine calls in RobinhoodOAuthService with structured ILogger calls:
  - `LogWarning` for token exchange failure (non-2xx HTTP status)
  - `LogWarning` for token refresh failure (non-2xx HTTP status)
  - `LogInformation` for RFC 9728 discovery fallback (expected flow)
  - `LogInformation` for WWW-Authenticate discovery fallback (expected flow)

### Task 2: Replace Console.WriteLine with ILogger in AgentController and RobinhoodAuthController

- **AgentController**: Added `ILogger<AgentController> logger` constructor parameter
  - `Chat` catch: `LogError(ex, "Agent chat error for message: {MessagePrefix}", ...)`
  - `ExecuteTrade` catch: `LogError(ex, "Trade recommendation creation failed for {Symbol}", ...)`
  - `GetSuggestions` catch: `LogError(ex, "Failed to retrieve trade suggestions")`
  - Updated `AgentControllerTests` to pass `NullLogger<AgentController>.Instance`

- **RobinhoodAuthController**: Added `ILogger<RobinhoodAuthController> logger` constructor parameter
  - `Login` catch: `LogError(ex, "Robinhood auth service login error")`
  - `SubmitMfa` catch: `LogError(ex, "Robinhood auth service MFA submission error")`

## Verification Results

```
dotnet build: 0 errors, 8 warnings (pre-existing vulnerability warnings only)
dotnet test: Passed 66/66
grep Console.WriteLine across 3 files: 0 matches
grep DefaultUserId in RobinhoodOAuthService.cs: 0 matches
grep _currentUser.GetUserId() in RobinhoodOAuthService.cs: 5 matches
grep ILogger<AgentController>: 2 matches (field + constructor)
grep ILogger<RobinhoodOAuthService>: 2 matches (field + constructor)
grep ILogger<RobinhoodAuthController>: 2 matches (field + constructor)
```

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] NuGet package restore needed in new worktree**
- **Found during:** Task 1 build verification
- **Issue:** Worktree had no `obj/project.assets.json` files; `dotnet build --no-restore` failed with NETSDK1004 errors
- **Fix:** Ran `dotnet restore` before build
- **Files modified:** None (runtime only)
- **Commit:** N/A

**2. [Rule 1 - Bug] AgentControllerTests missing ILogger parameter**
- **Found during:** Task 2 build verification
- **Issue:** After adding `ILogger<AgentController>` to the constructor, the existing test instantiation was missing the new argument (CS7036 error)
- **Fix:** Added `using Microsoft.Extensions.Logging.Abstractions;` and passed `NullLogger<AgentController>.Instance` to the constructor in test setup
- **Files modified:** `backend/tests/Stockr.Tests/Api/AgentControllerTests.cs`
- **Commit:** b1576429

**3. [Rule 3 - Blocking] .planning files dropped by soft reset**
- **Found during:** Task 1 commit
- **Issue:** The initial `git reset --soft` to reach the target base commit left .planning files staged as deletions (they existed in the target tree but not in the worktree's prior history), and they were accidentally included in the Task 1 commit
- **Fix:** Restored all .planning files from the target commit tree via `git checkout ad92ef3a -- .planning/` and committed as a separate chore commit
- **Files modified:** All .planning/ files
- **Commit:** c8a12a9e

## Known Stubs

None — this plan only modifies logging and token-scoping logic; no UI or data-flow stubs introduced.

## Threat Flags

None — changes address T-01-05 (token spoofing via DefaultUserId), T-01-06 (structured log templates prevent token leakage), T-01-07 (AgentController exceptions now logged), and T-01-08 (ExchangeCodeAsync stores under real user ID). No new threat surface introduced.

## Commits

| Task | Commit | Description |
|------|--------|-------------|
| Task 1 | d6ceb2a5 | fix(01-02): RobinhoodOAuthService uses authenticated user ID instead of 'default' |
| Deviation 3 | c8a12a9e | chore(01-02): restore .planning files accidentally dropped by soft reset |
| Task 2 | b1576429 | fix(01-02): replace Console.WriteLine with ILogger in AgentController and RobinhoodAuthController |

## Self-Check: PASSED

- `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` — FOUND
- `backend/src/Stockr.Api/Controllers/AgentController.cs` — FOUND
- `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs` — FOUND
- Commit d6ceb2a5 — FOUND
- Commit c8a12a9e — FOUND
- Commit b1576429 — FOUND
