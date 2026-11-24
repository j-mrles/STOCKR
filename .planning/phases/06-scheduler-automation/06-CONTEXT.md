# Phase 6: Scheduler & Automation - Context

**Gathered:** 2026-11-24
**Status:** Ready for planning
**Mode:** Auto-generated (infrastructure phase — discuss skipped, --auto flag)

<domain>
## Phase Boundary

Phase 6 exposes two endpoints to enable external scheduling via cron-job.org:

1. `POST /api/signals/run` — secret-keyed endpoint (no JWT auth) that runs the full pipeline (signal computation → Gemini reasoning → recommendation persistence) for ALL users with active watchlists. Returns 202 Accepted immediately and runs the pipeline in a background task.

2. `GET /health` — simple liveness endpoint (alias/complement to existing `/healthz`) that returns 200 OK to prevent Render container sleep when pinged every 10 minutes.

**Requirements covered:** SCHED-01, SCHED-02

**Success criteria:**
1. POST /api/signals/run with correct secret key triggers full pipeline for all users with active watchlists, returns 202 Accepted immediately, runs in background task; cron-job.org configured at 8:30 AM ET on market days
2. GET /health called every 10 minutes returns 200 and prevents Render container sleep; logs confirm container stays warm

</domain>

<decisions>
## Implementation Decisions

### Claude's Discretion
All implementation choices are at Claude's discretion — infrastructure phase. Use codebase conventions and ROADMAP phase goal to guide decisions.

Key technical decisions Claude should make:
- Secret key passed as `X-Cron-Secret` header (matches common convention; env var `CRON_SECRET`)
- Background task: `_ = Task.Run(async () => ...)` with `IServiceScopeFactory` to get scoped services — simple, no queue needed for single daily trigger
- Multi-user iteration: query `SELECT DISTINCT UserId FROM WatchlistItems` via `StockrDbContext.WatchlistItems.Select(w => w.UserId).Distinct()`
- `/health` endpoint: add alongside existing `/healthz` in Program.cs (simple `MapGet("/health", () => Results.Ok(new { ok = true }))` — no DB check needed for keepalive)
- Error handling per user: catch per-user exceptions and log, continue to next user (don't abort the whole run)
- Logging: log `RunId` (Guid) at start, per-user count at end, any per-user errors with userId

</decisions>

<code_context>
## Existing Code Insights

### Reusable Assets
- `RecommendationService.AnalyzeAsync(userId, ct)` — the full pipeline entry point; already handles signal fetch + Gemini + persistence
- `IRecommendationService` interface — inject into new controller
- `StockrDbContext.WatchlistItems` — query distinct UserIds from here
- `/healthz` endpoint at `Program.cs:226` — existing health check with DB connectivity test; `/health` will be a simpler liveness ping alongside it
- `IServiceScopeFactory` — standard .NET pattern for background tasks needing scoped services

### Established Patterns
- Minimal API endpoints in `Program.cs` (see `/healthz` pattern)
- Controllers in `Stockr.Api/Controllers/` with `[ApiController]`, `[Route("api/[controller]")]`
- Secret key validation pattern: `IConfiguration` + header check (no existing pattern — Claude decides)
- Background fire-and-forget: `_ = Task.Run(...)` or `IHostedService` (Claude decides; `Task.Run` simpler for single daily trigger)

### Integration Points
- `Program.cs` — add `MapGet("/health", ...)` near existing `/healthz`
- New `SignalsController.cs` (or add to existing controllers) — `POST /api/signals/run`
- DI registration already set up for `IRecommendationService` → `RecommendationService`
- `StockrDbContext` already registered as scoped service

</code_context>

<specifics>
## Specific Ideas

- cron-job.org configuration: set up at 8:30 AM ET on market days (Mon-Fri), pass secret in `X-Cron-Secret` header
- SCHED-01 specifically names the endpoint `/api/signals/run` — do not use a different path
- SCHED-02 says `/health` (not `/healthz`) — add the new path; keep `/healthz` for backward compatibility
- Background task must use `IServiceScopeFactory` to avoid "Cannot access a disposed object" on scoped DbContext

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope.

</deferred>
