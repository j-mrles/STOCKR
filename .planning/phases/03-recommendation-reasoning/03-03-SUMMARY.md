---
phase: 03-recommendation-reasoning
plan: "03"
subsystem: backend
tags: [controller, di-registration, http-endpoints, authorization, jwt]
dependency_graph:
  requires:
    - IRecommendationService interface (Plan 01)
    - RecommendationResponse DTO (Plan 01)
    - RecommendationService implementation (Plan 02)
    - RecommendationRepository implementation (Plan 01)
    - SignalServiceClient implementation (Plan 01)
  provides:
    - RecommendationsController — POST /api/recommendations/analyze + GET /api/recommendations
    - DI registrations for all Phase 3 services (ISignalServiceClient, IRecommendationRepository, IRecommendationService)
  affects:
    - backend/src/Stockr.Api/Controllers/RecommendationsController.cs
    - backend/src/Stockr.Infrastructure/DependencyInjection.cs
tech_stack:
  added: []
  patterns:
    - "[Authorize] on controller class (class-level auth, same pattern as WatchlistController)"
    - "GetUserId() via ClaimTypes.NameIdentifier — never from request body"
    - "return Accepted(new { count }) for 202 fire-and-collect pattern"
    - "Generic error messages in catch blocks (no stack trace exposure)"
    - "AddHttpClient<ISignalServiceClient, SignalServiceClient>() for typed HTTP client DI"
key_files:
  created:
    - backend/src/Stockr.Api/Controllers/RecommendationsController.cs
  modified:
    - backend/src/Stockr.Infrastructure/DependencyInjection.cs
decisions:
  - "Used class-level [Authorize] (not method-level) to match WatchlistController pattern and ensure both endpoints are protected by default"
  - "Kept Analyze endpoint synchronous from caller perspective (202 Accepted) rather than adding background queue — matches plan spec and defers scheduling concerns to Phase 6"
  - "Generic error messages in 500 responses per T-03-09 threat mitigation (no internal detail exposure)"
metrics:
  duration: "~5 minutes"
  completed: "2026-11-23"
  tasks_completed: 2
  files_created: 1
  files_modified: 1
  tests_added: 0
---

# Phase 3 Plan 03: HTTP API Layer Summary

**One-liner:** RecommendationsController exposes JWT-protected POST /analyze (202) and GET / endpoints, with all Phase 3 services wired into DI — completing the backend recommendation pipeline.

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 | RecommendationsController with POST analyze and GET list | 41f7ffca | RecommendationsController.cs (created) |
| 2 | Register Phase 3 services in DI container | 10df7061 | DependencyInjection.cs (modified) |

## What Was Built

### RecommendationsController

`backend/src/Stockr.Api/Controllers/RecommendationsController.cs`:

- Class decorated with `[ApiController]`, `[Route("api/[controller]")]`, `[Authorize]`
- Constructor injection of `IRecommendationService` and `ILogger<RecommendationsController>`
- `GetUserId()` extracts integer UserId from `ClaimTypes.NameIdentifier` JWT claim — never reads from request body
- **POST /api/recommendations/analyze** — calls `AnalyzeAsync(userId, ct)`, returns `202 Accepted` with `{ count }`, logs errors with generic 500 message
- **GET /api/recommendations** — calls `GetActiveRecommendationsAsync(userId, ct)`, returns `200 OK` with `IReadOnlyList<RecommendationResponse>`, logs errors with generic 500 message
- Both endpoints return `401 Unauthorized` if `GetUserId()` returns 0 (defensive check beyond `[Authorize]`)

### DependencyInjection.cs Updates

Three Phase 3 registrations added after `IWatchlistRepository`:

```csharp
// Phase 3: Recommendation & Reasoning
services.AddHttpClient<ISignalServiceClient, SignalServiceClient>();
services.AddScoped<IRecommendationRepository, RecommendationRepository>();
services.AddScoped<IRecommendationService, RecommendationService>();
```

New using statements added:
- `using Stockr.Application.Recommendations.Abstractions;`
- `using Stockr.Infrastructure.Recommendations;`

### Verification Results

- `dotnet build -v q` — 0 errors, 8 warnings (pre-existing NuGet vulnerability warnings)
- `dotnet test tests/Stockr.Tests -v q` — 101 passed, 0 failed (37 Phase3 + 64 pre-existing)

## Deviations from Plan

None — plan executed exactly as written.

## Known Stubs

None — both endpoints are fully wired to live `IRecommendationService` implementations. No hardcoded returns or placeholder responses.

## Threat Flags

None — no new trust boundaries introduced beyond what the plan's threat model covers. `RecommendationsController` endpoints follow established patterns from `WatchlistController`.

The plan's threat model is fully addressed:
- **T-03-08 (Spoofing):** Both endpoints require class-level `[Authorize]`; UserId extracted from JWT `ClaimTypes.NameIdentifier`, never from request body or query params.
- **T-03-09 (Information Disclosure):** Underlying `RecommendationRepository` filters by UserId; error responses use generic messages (`"Analysis failed. Please try again."`, `"Failed to load recommendations."`), no stack traces.
- **T-03-10 (DoS):** Accepted per plan — existing rate limiter applies, no additional mitigation needed here.

## Self-Check: PASSED

- [x] `backend/src/Stockr.Api/Controllers/RecommendationsController.cs` — FOUND
- [x] File contains `[ApiController]` — CONFIRMED
- [x] File contains `[Route("api/[controller]")]` — CONFIRMED
- [x] File contains `[Authorize]` on class — CONFIRMED
- [x] File contains `[HttpPost("analyze")]` — CONFIRMED
- [x] File contains `return Accepted(new { count = recommendations.Count })` — CONFIRMED
- [x] File contains `[HttpGet]` — CONFIRMED
- [x] File contains `GetUserId()` using `ClaimTypes.NameIdentifier` — CONFIRMED
- [x] File contains `_logger.LogError(ex,` for both endpoints — CONFIRMED
- [x] `backend/src/Stockr.Infrastructure/DependencyInjection.cs` contains `using Stockr.Application.Recommendations.Abstractions;` — CONFIRMED
- [x] File contains `using Stockr.Infrastructure.Recommendations;` — CONFIRMED
- [x] File contains `services.AddHttpClient<ISignalServiceClient, SignalServiceClient>()` — CONFIRMED
- [x] File contains `services.AddScoped<IRecommendationRepository, RecommendationRepository>()` — CONFIRMED
- [x] File contains `services.AddScoped<IRecommendationService, RecommendationService>()` — CONFIRMED
- [x] `dotnet build -v q` exits 0 — CONFIRMED
- [x] `dotnet test tests/Stockr.Tests -v q` exits 0 (101 passed) — CONFIRMED
- [x] Commit 41f7ffca — FOUND
- [x] Commit 10df7061 — FOUND
