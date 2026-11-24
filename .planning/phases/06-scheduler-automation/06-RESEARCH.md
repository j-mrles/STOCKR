# Phase 6: Scheduler & Automation - Research

**Researched:** 2026-11-24
**Domain:** ASP.NET Core minimal API, background tasks, secret-keyed endpoints, Render keepalive
**Confidence:** HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions
- Endpoint path is `POST /api/signals/run` (not negotiable — SCHED-01 names it)
- Endpoint path is `GET /health` (not `/healthz` — SCHED-02 names it; keep existing `/healthz` for backward compat)
- Secret key mechanism: `X-Cron-Secret` request header; env var `CRON_SECRET`
- Background task pattern: `_ = Task.Run(async () => ...)` with `IServiceScopeFactory` — no queue needed
- Multi-user query: `StockrDbContext.WatchlistItems.Select(w => w.UserId).Distinct()` via EF Core
- Error handling: catch per-user exceptions, log and continue — do not abort the whole run
- Logging: `RunId` (Guid) at start, per-user count at end, per-user errors with userId
- `/health` endpoint: simple liveness — `Results.Ok(new { ok = true })` — no DB check

### Claude's Discretion
All implementation choices for Phase 6 are at Claude's discretion. CONTEXT.md provides
the specific implementation approach for every significant decision. No alternate design
exploration is needed.

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within phase scope.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| SCHED-01 | Analysis pipeline runs daily pre-market via cron-job.org calling a secret-keyed endpoint | POST /api/signals/run with X-Cron-Secret header; 202 Accepted immediately; background Task.Run with IServiceScopeFactory iterating all users with watchlist items |
| SCHED-02 | A keepalive ping calls GET /health every 10 minutes to prevent Render container sleep | GET /health minimal liveness endpoint returning 200 OK added to Program.cs alongside /healthz |
</phase_requirements>

---

## Summary

Phase 6 adds two lightweight endpoints to enable external scheduling. The implementation
involves no new domain logic — it wires together existing infrastructure (`RecommendationService`,
`StockrDbContext`, `IServiceScopeFactory`) in a new controller and a minimal API route.

The only novel technical concern is the fire-and-forget background task pattern. In ASP.NET
Core, scoped services (DbContext, IRecommendationService) cannot be used after the HTTP request
scope ends. The `IServiceScopeFactory` pattern creates a new DI scope inside the background
task, resolving this lifetime mismatch. The CONTEXT.md has locked this pattern — research
confirms it is the standard .NET approach and aligns with what the codebase already uses
(see `Program.cs` startup seeding block at line 244 which creates a scope manually).

The `/health` liveness endpoint is a one-liner addition to `Program.cs`, placed alongside
the existing `/healthz` DB-connectivity endpoint. The two serve different purposes: `/healthz`
diagnoses backend health (hits DB), `/health` just tells cron-job.org the container is alive.
Render's free tier spins containers down after ~15 minutes of inactivity; pinging `/health`
every 10 minutes keeps the container warm during the trading day.

**Primary recommendation:** Implement `SignalsController` with `POST /api/signals/run` and add
`GET /health` to `Program.cs`. Both are small, well-scoped changes that reuse all existing
infrastructure.

---

## Standard Stack

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| Microsoft.AspNetCore (built-in) | .NET 10 | Minimal API MapGet, controller base | Already in use — no new packages |
| Microsoft.Extensions.DependencyInjection (built-in) | .NET 10 | IServiceScopeFactory for background task DI scope | Standard .NET pattern for scoped services in background work |
| Microsoft.Extensions.Configuration (built-in) | .NET 10 | Read CRON_SECRET from env var | Already used throughout Program.cs |
| Microsoft.Extensions.Logging (built-in) | .NET 10 | ILogger<T> for RunId, per-user count, errors | Required by CLAUDE.md — no Console.WriteLine |

No new NuGet packages are required. All dependencies are built-in .NET 10 framework components.
[VERIFIED: codebase grep — Stockr.Infrastructure/DependencyInjection.cs confirms all services already registered]

**Installation:**
```bash
# No new packages needed
```

---

## Architecture Patterns

### Recommended Project Structure
```
Stockr.Api/
├── Controllers/
│   └── SignalsController.cs    # new — POST /api/signals/run
└── Program.cs                  # add GET /health near line 239
```

### Pattern 1: Secret-Keyed Endpoint (no JWT auth)

**What:** A controller action that skips `[Authorize]` and instead validates a shared
secret from the `X-Cron-Secret` request header against a value from `IConfiguration`.

**When to use:** Machine-to-machine endpoints called by external services (cron-job.org)
where JWT tokens are impractical but some authentication is still required.

**Example:**
```csharp
// Source: CONTEXT.md + existing IConfiguration pattern in Program.cs
[ApiController]
[Route("api/[controller]")]
public class SignalsController : ControllerBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SignalsController> _logger;

    public SignalsController(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<SignalsController> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("run")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Run()
    {
        var expectedSecret = _configuration["CronSecret"]
            ?? Environment.GetEnvironmentVariable("CRON_SECRET");

        if (string.IsNullOrWhiteSpace(expectedSecret))
            return Unauthorized();

        var providedSecret = Request.Headers["X-Cron-Secret"].FirstOrDefault();
        if (providedSecret != expectedSecret)
            return Unauthorized();

        var runId = Guid.NewGuid();
        _logger.LogInformation("Pipeline run {RunId} started", runId);

        _ = Task.Run(async () => await RunPipelineAsync(runId));

        return Accepted(new { runId });
    }
    // ...
}
```
[VERIFIED: codebase — Pattern matches IConfiguration usage in Program.cs line 77 and env var fallback convention]

### Pattern 2: IServiceScopeFactory for Background Tasks

**What:** Create a new DI scope inside the fire-and-forget task to resolve scoped services
(DbContext, IRecommendationService) that would otherwise be disposed when the HTTP request
scope ends.

**When to use:** Any `Task.Run` or `IHostedService` that needs access to EF Core DbContext
or other scoped services after the originating HTTP request has returned.

**Example:**
```csharp
// Source: CONTEXT.md + existing pattern at Program.cs line 244
private async Task RunPipelineAsync(Guid runId)
{
    await using var scope = _scopeFactory.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();
    var svc = scope.ServiceProvider.GetRequiredService<IRecommendationService>();

    var userIds = await db.WatchlistItems
        .Select(w => w.UserId)
        .Distinct()
        .ToListAsync();

    var successCount = 0;
    foreach (var userId in userIds)
    {
        try
        {
            await svc.AnalyzeAsync(userId);
            successCount++;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Pipeline run {RunId} failed for user {UserId}", runId, userId);
        }
    }
    _logger.LogInformation(
        "Pipeline run {RunId} complete — {SuccessCount}/{Total} users processed",
        runId, successCount, userIds.Count);
}
```
[VERIFIED: codebase — StockrDbContext.WatchlistItems.Select(w => w.UserId).Distinct() confirmed from StockrDbContext.cs; IRecommendationService.AnalyzeAsync(int userId) signature confirmed from IRecommendationService.cs]

### Pattern 3: Liveness Endpoint in Program.cs

**What:** Minimal API `MapGet` for `/health` — a simple 200 OK response with no DB hit.
Placed alongside the existing `/healthz` block in `Program.cs`.

**When to use:** Keepalive pings from external services where any check on the DB would
itself add latency and load. Pure process liveness, not readiness.

**Example:**
```csharp
// Source: existing /healthz pattern in Program.cs line 226
app.MapGet("/health", () => Results.Ok(new { ok = true }));

// existing /healthz stays unchanged (DB connectivity check for readiness)
app.MapGet("/healthz", async (StockrDbContext dbContext, CancellationToken ct) => { /* ... */ });
```
[VERIFIED: codebase — Program.cs line 226 confirms /healthz pattern; /health is an additive change]

### Anti-Patterns to Avoid

- **Injecting scoped services directly into the controller for background use:** `IRecommendationService`
  is scoped. Capturing it in `Task.Run` after the HTTP scope ends causes "Cannot access a disposed
  object" on the DbContext. Always create a new scope via `IServiceScopeFactory` inside the task.

- **Using `HttpContext.RequestAborted` as CancellationToken in the background task:** The request
  CancellationToken is cancelled as soon as the response is sent (202 Accepted). Pass
  `CancellationToken.None` or a fresh token to the background work.

- **Applying `[Authorize]` to `POST /api/signals/run`:** The endpoint must be unauthenticated
  (no JWT). Authorization is performed manually via the `X-Cron-Secret` header check.

- **Rate limiter on `/api/signals/run`:** The existing `app.MapControllers().RequireRateLimiting(RateLimitPolicy)`
  applies the global rate limiter to all controller endpoints. The cron endpoint should either
  use a dedicated permissive policy or be excluded. Because rate-limiter policies in ASP.NET Core
  apply per-IP and cron-job.org uses fixed IPs, the existing 60 req/min limit is unlikely to
  block it in practice — but it should be noted in the plan as a potential issue to address if
  the job ever gets throttled. The simplest fix is to add `[DisableRateLimiting]` on the action.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| DI scope in background | Manual service resolution / static references | `IServiceScopeFactory.CreateAsyncScope()` | Handles scope lifetime correctly; prevents ObjectDisposedException on DbContext |
| Secret comparison | Custom timing-safe compare | `string ==` is fine here | Shared secret is not a user-supplied credential; timing attacks against a fixed secret from a known caller are not a realistic threat model for this use case |
| Multi-user query | Custom SQL or WatchlistRepository loop | EF Core `DbSet.Select().Distinct().ToListAsync()` | One query, no N+1 |

---

## Common Pitfalls

### Pitfall 1: ObjectDisposedException in Background Task

**What goes wrong:** Controller injects `IRecommendationService` or `StockrDbContext` as
constructor dependencies. The background `Task.Run` captures these references. When the
HTTP response is sent, the DI scope is disposed — by the time the background task runs any
async database work, the DbContext is gone.

**Why it happens:** Scoped services in ASP.NET Core are tied to the HTTP request scope.
Once the response pipeline completes, the scope is torn down.

**How to avoid:** Use `IServiceScopeFactory` (singleton — safe to inject into any class)
to create a new scope inside the background lambda. Resolve scoped services from that scope.

**Warning signs:** `System.ObjectDisposedException: Cannot access a disposed context instance`
in logs after a 202 Accepted response.

### Pitfall 2: Request CancellationToken Cancelled Immediately

**What goes wrong:** `CancellationToken ct` is passed from the controller action to the
background task. After `return Accepted(...)` the request completes and the token is
cancelled, interrupting the pipeline mid-run.

**How to avoid:** Pass `CancellationToken.None` to `AnalyzeAsync` inside the background task,
or create a linked token from `CancellationTokenSource` with a generous timeout.

**Warning signs:** Pipeline logs show partial runs — some users processed, then task silently
aborted.

### Pitfall 3: CRON_SECRET Not Set in Render

**What goes wrong:** `CRON_SECRET` env var is undefined in the Render dashboard. The endpoint
reads it as null and either returns 401 on every request (if null check fails) or accepts all
requests (if null check is bypassed).

**How to avoid:** Fail fast: if `expectedSecret` is null or empty, return 401. Add a startup
log warning if the secret is missing. Document the required env var in the plan task that
configures cron-job.org.

**Warning signs:** All cron requests return 401 and pipeline never runs; or Render logs show
the warning on startup.

### Pitfall 4: Rate Limiter Blocking cron-job.org

**What goes wrong:** `app.MapControllers().RequireRateLimiting(RateLimitPolicy)` applies
the fixed 60 req/min per-IP policy to all controller routes including `POST /api/signals/run`.
The cron endpoint only fires once per day, so this is unlikely to trigger — but the plan should
address it explicitly with `[DisableRateLimiting]` to avoid confusion.

**How to avoid:** Annotate the `Run()` action with `[DisableRateLimiting]` from
`Microsoft.AspNetCore.RateLimiting`.

### Pitfall 5: Background Exceptions Are Silently Swallowed

**What goes wrong:** `_ = Task.Run(...)` discards the Task. An unhandled exception in the
task is not surfaced (in .NET 10 it may be swallowed or trigger `TaskScheduler.UnobservedTaskException`).

**How to avoid:** Wrap the entire background method body in a `try/catch` and log at Error.
Per-user exceptions are already logged in the loop — but the outer task wrapper itself must
also be protected so that startup or query failures are not silently lost.

---

## Code Examples

### Full SignalsController Skeleton
```csharp
// Source: CONTEXT.md + codebase patterns verified above
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Infrastructure.Data;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SignalsController : ControllerBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SignalsController> _logger;

    public SignalsController(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<SignalsController> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("run")]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Run()
    {
        var expectedSecret = _configuration["CronSecret"]
            ?? Environment.GetEnvironmentVariable("CRON_SECRET");

        if (string.IsNullOrWhiteSpace(expectedSecret))
        {
            _logger.LogWarning("CRON_SECRET is not configured — rejecting pipeline run request");
            return Unauthorized();
        }

        var providedSecret = Request.Headers["X-Cron-Secret"].FirstOrDefault();
        if (providedSecret != expectedSecret)
            return Unauthorized();

        var runId = Guid.NewGuid();
        _logger.LogInformation("Pipeline run {RunId} started", runId);

        _ = Task.Run(async () =>
        {
            try
            {
                await RunPipelineAsync(runId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception in pipeline run {RunId}", runId);
            }
        });

        return Accepted(new { runId });
    }

    private async Task RunPipelineAsync(Guid runId)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();
        var svc = scope.ServiceProvider.GetRequiredService<IRecommendationService>();

        var userIds = await db.WatchlistItems
            .Select(w => w.UserId)
            .Distinct()
            .ToListAsync();

        _logger.LogInformation("Pipeline run {RunId} — processing {UserCount} users", runId, userIds.Count);

        var successCount = 0;
        foreach (var userId in userIds)
        {
            try
            {
                await svc.AnalyzeAsync(userId, CancellationToken.None);
                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Pipeline run {RunId} — error for user {UserId}", runId, userId);
            }
        }

        _logger.LogInformation(
            "Pipeline run {RunId} complete — {SuccessCount}/{TotalCount} users succeeded",
            runId, successCount, userIds.Count);
    }
}
```

### /health Minimal Endpoint in Program.cs
```csharp
// Source: existing /healthz pattern at Program.cs:226 — additive change only
// Place immediately after the existing /healthz block:
app.MapGet("/health", () => Results.Ok(new { ok = true }));
```

### cron-job.org Configuration (documentation)
```
Job 1 — daily pipeline:
  URL:       https://<render-service>.onrender.com/api/signals/run
  Method:    POST
  Schedule:  30 8 * * 1-5  (8:30 AM UTC = approx 3:30 AM ET; adjust for ET offset)
  Headers:   X-Cron-Secret: <value of CRON_SECRET>
  Note:      8:30 AM ET = 13:30 UTC in EST (UTC-5), 12:30 UTC in EDT (UTC-4)
             Use 13:30 UTC (1:30 PM UTC) for conservative ET year-round

Job 2 — keepalive:
  URL:       https://<render-service>.onrender.com/health
  Method:    GET
  Schedule:  */10 * * * *  (every 10 minutes)
  Headers:   (none)
```
[ASSUMED: cron-job.org UI/schedule configuration — not verified in this session; standard cron syntax is universal]

---

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| `IHostedService` / `BackgroundService` for simple one-off tasks | `_ = Task.Run(...)` with `IServiceScopeFactory` for infrequent, externally-triggered tasks | N/A — both are valid; choice is context-dependent | `Task.Run` is simpler for a single daily external trigger; no queue or state machine needed |
| Self-hosted CRON in .NET (Quartz.NET, Hangfire) | External trigger (cron-job.org) + secret-keyed endpoint | N/A | Render free tier has no persistent background worker; external cron is the correct approach here |

**Deprecated/outdated:**
- Quartz.NET / Hangfire for simple scheduled runs: adds significant infrastructure overhead; appropriate for complex scheduling, retries, and job history — not for a single daily trigger. [ASSUMED]

---

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | cron-job.org uses standard 5-field cron syntax (`*/10 * * * *`) | Code Examples | Low — if syntax differs, cron schedule needs adjustment; not a code change |
| A2 | Render free tier spins down after ~15 min of inactivity | Summary | Low — if threshold is different, ping interval may need to change; `/health` is correct regardless |
| A3 | `[DisableRateLimiting]` attribute is available from `Microsoft.AspNetCore.RateLimiting` | Anti-Patterns | Low — it is a built-in .NET 7+ attribute; project is .NET 10 |

---

## Open Questions

1. **ET timezone offset for cron-job.org schedule**
   - What we know: Pre-market means before 9:30 AM ET; 8:30 AM ET is SCHED-01's target
   - What's unclear: Whether to target EST (UTC-5, 13:30 UTC) or EDT (UTC-4, 12:30 UTC); US markets shift seasonally
   - Recommendation: Use 13:30 UTC (conservative — fires at 8:30 ET during EST, 9:30 ET during EDT). The plan task should document this and note that the user can adjust once the cron is live. If cron-job.org supports timezone-aware scheduling, use `America/New_York` directly.

2. **IRecommendationService.AnalyzeAsync CancellationToken parameter**
   - What we know: Signature is `Task<IReadOnlyList<TradeRecommendation>> AnalyzeAsync(int userId, CancellationToken ct = default)` — ct is optional with default
   - What's unclear: Nothing — confirmed from IRecommendationService.cs. Pass `CancellationToken.None` explicitly in the background task to prevent request cancellation from aborting the pipeline.

---

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET 10 SDK | Build | Yes | 10.0.201 (verified) | — |
| xUnit + Moq | Test suite | Yes | xunit 2.9.3, Moq 4.20.72 | — |
| cron-job.org | SCHED-01, SCHED-02 | External | — | Any external cron service with header support |
| `CRON_SECRET` env var | POST /api/signals/run auth | Not yet set | — | Must be set in Render dashboard before first cron run |

**Missing dependencies with no fallback:**
- `CRON_SECRET` env var must be added to the Render dashboard for the endpoint to accept requests. The plan must include a task for this.

**Missing dependencies with fallback:**
- cron-job.org: any external HTTP cron service works (EasyCron, GitHub Actions, etc.)

---

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit 2.9.3 + Moq 4.20.72 |
| Config file | none (implicit xUnit runner) |
| Quick run command | `cd backend && dotnet test tests/Stockr.Tests/ --filter "Category=Phase6" -x` |
| Full suite command | `cd backend && dotnet test tests/Stockr.Tests/` |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| SCHED-01 | Valid secret returns 202 Accepted | unit | `dotnet test --filter "Category=Phase6&FullyQualifiedName~SignalsController"` | Wave 0 |
| SCHED-01 | Missing/wrong secret returns 401 | unit | same filter | Wave 0 |
| SCHED-01 | Background task processes all users | unit (mock service) | same filter | Wave 0 |
| SCHED-01 | Per-user exception does not abort the run | unit | same filter | Wave 0 |
| SCHED-02 | GET /health returns 200 OK | unit (minimal API) | `dotnet test --filter "Category=Phase6&FullyQualifiedName~HealthEndpoint"` | Wave 0 |

### Sampling Rate
- **Per task commit:** `cd backend && dotnet test tests/Stockr.Tests/ --filter "Category=Phase6" -x`
- **Per wave merge:** `cd backend && dotnet test tests/Stockr.Tests/`
- **Phase gate:** Full suite green before `/gsd-verify-work`

### Wave 0 Gaps
- [ ] `backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs` — covers SCHED-01 (secret validation, 202 response, background pipeline dispatch)
- [ ] `backend/tests/Stockr.Tests/Api/HealthEndpointTests.cs` — covers SCHED-02 (GET /health returns 200)

---

## Security Domain

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | yes | X-Cron-Secret header check against CRON_SECRET env var |
| V3 Session Management | no | Stateless endpoint — no session |
| V4 Access Control | yes | No JWT [Authorize]; manual secret guard only |
| V5 Input Validation | no | POST body has no body — trigger-only endpoint |
| V6 Cryptography | no | Pre-shared secret is not a cryptographic key; no hand-roll crypto |

### Known Threat Patterns for secret-keyed HTTP endpoints

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Secret brute-force via repeated POST | Tampering | `[DisableRateLimiting]` removes the existing limiter — add an explicit stricter limit for the `/api/signals/run` path, OR rely on cron-job.org being the only caller and accept the low brute-force risk for a 202 endpoint that does no user data writes |
| Secret exposure in logs | Information Disclosure | Do NOT log the provided secret value — only log success/failure. Existing pattern uses header value only for comparison; it is never logged |
| Replay attack (cron fires twice) | Tampering | The pipeline is idempotent: running AnalyzeAsync twice on the same day overwrites recommendations with fresh data. Acceptable for this use case |

**Rate limiter note:** `[DisableRateLimiting]` removes the global 60 req/min guard from
the cron endpoint. The secret acts as the access control. If additional protection is desired,
a named rate-limit policy with a low limit (e.g., 5 req/min) could be applied specifically to
this route instead of disabling entirely. The plan should make this choice explicit.

---

## Sources

### Primary (HIGH confidence)
- Codebase — `backend/src/Stockr.Api/Program.cs` — confirmed /healthz pattern, IConfiguration usage, rate limiter, DI wiring
- Codebase — `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs` — confirmed WatchlistItems DbSet with UserId
- Codebase — `backend/src/Stockr.Application/Recommendations/Abstractions/IRecommendationService.cs` — confirmed AnalyzeAsync(int userId, CancellationToken ct) signature
- Codebase — `backend/src/Stockr.Infrastructure/DependencyInjection.cs` — confirmed IRecommendationService, StockrDbContext registrations
- Codebase — `backend/tests/Stockr.Tests/Stockr.Tests.csproj` — confirmed xUnit 2.9.3, Moq 4.20.72, net10.0

### Secondary (MEDIUM confidence)
- .NET 10 documentation pattern for IServiceScopeFactory in background tasks — standard, well-established since .NET Core 2.x; confirmed by existing usage at Program.cs:244

### Tertiary (LOW confidence)
- None

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — no new packages; all built-in .NET 10 framework
- Architecture: HIGH — patterns verified against codebase; IServiceScopeFactory pattern confirmed in existing code
- Pitfalls: HIGH — ObjectDisposedException and CancellationToken cancellation are well-known, confirmed from codebase analysis
- Security: MEDIUM — ASVS categories standard; rate-limiter tradeoff is a judgment call flagged for planner

**Research date:** 2026-11-24
**Valid until:** 2027-01-24 (stable domain — .NET built-ins; no external API dependencies introduced)
