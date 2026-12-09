using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Domain.Signals;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Signals;

/// <summary>
/// Executes (or resumes) a single persisted pipeline run: analyzes every user with a watchlist,
/// with bounded concurrency, recording a per-user result row so a restart can skip finished users.
/// </summary>
public sealed class SignalPipelineProcessor
{
    private const int MaxErrorLength = 2000;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SignalPipelineOptions _options;
    private readonly ILogger<SignalPipelineProcessor> _logger;

    public SignalPipelineProcessor(
        IServiceScopeFactory scopeFactory,
        IOptions<SignalPipelineOptions> options,
        ILogger<SignalPipelineProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task ProcessAsync(Guid runId, CancellationToken ct)
    {
        List<int> remaining;

        await using (var scope = _scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();
            var run = await db.PipelineRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
            if (run is null || !PipelineRunStatus.IsActive(run.Status))
                return;

            run.AttemptCount++;
            var maxAttempts = Math.Max(1, _options.MaxAttempts);
            if (run.AttemptCount > maxAttempts)
            {
                await db.SaveChangesAsync(ct);
                await FinalizeAsync(runId, $"Run abandoned after {maxAttempts} interrupted attempts.", ct);
                return;
            }

            var resuming = run.Status == PipelineRunStatus.Running;
            run.Status = PipelineRunStatus.Running;
            run.StartedAt ??= DateTime.UtcNow;

            var userIds = await db.WatchlistItems.Select(w => w.UserId).Distinct().ToListAsync(ct);
            var processed = await db.PipelineRunUserResults
                .Where(r => r.PipelineRunId == runId)
                .Select(r => r.UserId)
                .ToListAsync(ct);

            run.TotalUsers = userIds.Union(processed).Count();
            remaining = userIds.Except(processed).OrderBy(id => id).ToList();
            await db.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Pipeline run {RunId} {Action} (attempt {Attempt}) — {Remaining}/{Total} users to process, concurrency {Concurrency}",
                runId, resuming ? "resumed" : "started", run.AttemptCount, remaining.Count, run.TotalUsers,
                Math.Max(1, _options.MaxConcurrency));
        }

        await Parallel.ForEachAsync(
            remaining,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Max(1, _options.MaxConcurrency),
                CancellationToken = ct,
            },
            async (userId, token) => await ProcessUserAsync(runId, userId, token));

        await FinalizeAsync(runId, runError: null, ct);
    }

    private async Task ProcessUserAsync(Guid runId, int userId, CancellationToken ct)
    {
        bool succeeded;
        string? error = null;

        try
        {
            // Own scope per user: DbContext and the services built on it are not thread-safe.
            await using var scope = _scopeFactory.CreateAsyncScope();
            var svc = scope.ServiceProvider.GetRequiredService<IRecommendationService>();
            await svc.AnalyzeAsync(userId, ct);
            succeeded = true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutdown: leave the user unrecorded so the resumed run picks it up again.
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Pipeline run {RunId} — error for user {UserId}", runId, userId);
            succeeded = false;
            error = Truncate(ex.Message);
        }

        // Record in a fresh scope (the analysis scope's DbContext may be in a bad state after a failure).
        // Not cancellable: once the work is done, persist it even if shutdown has begun.
        await using var recordScope = _scopeFactory.CreateAsyncScope();
        var db = recordScope.ServiceProvider.GetRequiredService<StockrDbContext>();
        db.PipelineRunUserResults.Add(new PipelineRunUserResult
        {
            PipelineRunId = runId,
            UserId = userId,
            Succeeded = succeeded,
            Error = error,
            CompletedAt = DateTime.UtcNow,
        });

        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (DbUpdateException ex)
        {
            // Unique (PipelineRunId, UserId): already recorded by an earlier attempt.
            _logger.LogWarning(ex, "Pipeline run {RunId} — result for user {UserId} already recorded", runId, userId);
        }
    }

    /// <summary>
    /// Computes the final status from the per-user results. When <paramref name="runError"/> is set
    /// the run is marked Failed regardless of per-user outcomes.
    /// </summary>
    public async Task FinalizeAsync(Guid runId, string? runError, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();

        var run = await db.PipelineRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null)
            return;

        var results = await db.PipelineRunUserResults.AsNoTracking()
            .Where(r => r.PipelineRunId == runId)
            .ToListAsync(ct);

        run.SucceededUsers = results.Count(r => r.Succeeded);
        run.FailedUsers = results.Count(r => !r.Succeeded);
        run.TotalUsers = Math.Max(run.TotalUsers, results.Count);
        run.CompletedAt = DateTime.UtcNow;

        if (runError is not null)
        {
            run.Status = PipelineRunStatus.Failed;
            run.LastError = Truncate(runError);
        }
        else if (run.FailedUsers == 0)
        {
            run.Status = PipelineRunStatus.Succeeded;
        }
        else
        {
            run.Status = run.SucceededUsers == 0 ? PipelineRunStatus.Failed : PipelineRunStatus.PartiallyFailed;
            run.LastError = results
                .Where(r => !r.Succeeded)
                .OrderByDescending(r => r.CompletedAt)
                .Select(r => $"User {r.UserId}: {r.Error}")
                .FirstOrDefault();
        }

        await db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Pipeline run {RunId} {Status} — {Succeeded}/{Total} users succeeded, {Failed} failed",
            runId, run.Status, run.SucceededUsers, run.TotalUsers, run.FailedUsers);
    }

    private static string Truncate(string value) =>
        value.Length <= MaxErrorLength ? value : value[..MaxErrorLength];
}
