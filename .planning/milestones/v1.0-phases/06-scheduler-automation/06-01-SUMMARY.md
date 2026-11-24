---
phase: 06-scheduler-automation
plan: "01"
subsystem: backend
tags: [scheduler, cron, automation, liveness, security]
dependency_graph:
  requires: []
  provides: [POST /api/signals/run, GET /health]
  affects: [backend/src/Stockr.Api/Controllers/SignalsController.cs, backend/src/Stockr.Api/Program.cs]
tech_stack:
  added: [Microsoft.AspNetCore.TestHost]
  patterns: [fire-and-forget Task.Run with IServiceScopeFactory, shared-secret header auth, minimal API liveness endpoint]
key_files:
  created:
    - backend/src/Stockr.Api/Controllers/SignalsController.cs
    - backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs
    - backend/tests/Stockr.Tests/Api/HealthEndpointTests.cs
  modified:
    - backend/src/Stockr.Api/Program.cs
    - backend/tests/Stockr.Tests/Stockr.Tests.csproj
decisions:
  - Used AcceptedResult (not ObjectResult) for 202 response — AcceptedResult is the exact MVC type returned by Accepted()
  - Used CreateAsyncScope() for background DI scope to ensure proper async disposal
  - X-Cron-Secret header checked against IConfiguration["CronSecret"] ?? CRON_SECRET env var fallback
  - Never log the secret value itself (T-6-02 mitigation)
metrics:
  duration: "~15 minutes"
  completed: "2026-11-24"
  tasks_completed: 3
  files_changed: 5
---

# Phase 6 Plan 01: Scheduler Automation Summary

**One-liner:** Secret-keyed POST /api/signals/run triggers full per-user analysis pipeline in background; GET /health provides unauthenticated liveness ping for Render keepalive.

## What Was Built

### Task 1 — TDD RED: Test stubs
Created `SignalsControllerTests.cs` (5 tests) and `HealthEndpointTests.cs` (1 test), all with `[Trait("Category", "Phase6")]`. Tests verified failing before production code existed.

### Task 2 — TDD GREEN: SignalsController (SCHED-01)
Created `backend/src/Stockr.Api/Controllers/SignalsController.cs`:
- `POST /api/signals/run` with `[DisableRateLimiting]` — bypasses the global rate limiter so cron-job.org is never blocked
- Validates `X-Cron-Secret` header against `IConfiguration["CronSecret"] ?? CRON_SECRET` env var; returns 401 if missing, empty, or mismatched
- Returns `202 Accepted` with `{ runId: Guid }` immediately; fires background pipeline via `Task.Run`
- `RunPipelineAsync`: queries `WatchlistItems.Select(w => w.UserId).Distinct()`, calls `AnalyzeAsync(userId, CancellationToken.None)` per user with per-user try/catch
- No `[Authorize]` — uses manual secret validation instead of JWT

### Task 3 — /health liveness endpoint (SCHED-02)
Added one-liner to `Program.cs` after the `/healthz` block:
```csharp
app.MapGet("/health", () => Results.Ok(new { ok = true }));
```
Pure liveness check — no DB hit. Existing `/healthz` DB connectivity check preserved unchanged.

## Verification Results

- Phase6 tests: **6/6 passed**
- Full backend suite: **123/123 passed** (no regressions)
- Build: **0 errors**
- `grep -c "MapGet.*health" Program.cs` = **2** (both endpoints present)
- `grep -c "Authorize" SignalsController.cs` = **0** (no JWT auth on cron endpoint)

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Wrong DTO namespace for TradeRecommendation**
- **Found during:** Task 2 test compilation
- **Issue:** Test referenced `Stockr.Application.Recommendations.Dtos.TradeRecommendation` but the type lives in `Stockr.Domain.Trading.TradeRecommendation`
- **Fix:** Updated mock setup to use correct fully-qualified type with explicit `IReadOnlyList<>` cast
- **Files modified:** `backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs`
- **Commit:** 562be955

**2. [Rule 1 - Bug] Test asserted ObjectResult instead of AcceptedResult**
- **Found during:** Task 2 GREEN phase test run
- **Issue:** `Accepted()` returns `AcceptedResult` (a subtype of `ObjectResult`); `Assert.IsType<ObjectResult>` requires exact type match in xUnit
- **Fix:** Changed assertions to `Assert.IsType<AcceptedResult>` in both affected tests
- **Files modified:** `backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs`
- **Commit:** 562be955

## Known Stubs

None — all endpoints return real data or perform real operations.

## Threat Flags

None — all STRIDE mitigations from the plan's threat model were implemented as specified (T-6-01 secret validation, T-6-02 no secret logging, T-6-05 scoped DI, T-6-06 CancellationToken.None).

## User Setup Required

Before the automation works end-to-end, two manual steps are needed:

1. **Render dashboard:** Add env var `CRON_SECRET` = random 32+ character string
2. **cron-job.org:** Create two cron jobs:
   - `POST https://<render-service>.onrender.com/api/signals/run` at `0 13 * * 1-5` (8–9 AM ET on market days); header `X-Cron-Secret: <same value as CRON_SECRET>`
   - `GET https://<render-service>.onrender.com/health` at `*/10 * * * *` (every 10 min keepalive)

## Self-Check: PASSED

- `/backend/src/Stockr.Api/Controllers/SignalsController.cs` — FOUND
- `/backend/src/Stockr.Api/Program.cs` contains `MapGet("/health"` — FOUND
- `/backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs` — FOUND
- `/backend/tests/Stockr.Tests/Api/HealthEndpointTests.cs` — FOUND
- Commit 5042cb16 (test stubs) — FOUND
- Commit 562be955 (SignalsController) — FOUND
- Commit be691254 (/health endpoint) — FOUND
