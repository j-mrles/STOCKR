using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Stockr.Domain.Signals;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Signals;

/// <summary>
/// Hosted worker that executes pipeline runs one at a time. On startup it re-schedules runs left
/// Queued/Running by a previous process (crash/restart/spin-down recovery); the processor then
/// skips users that already have a result row.
/// </summary>
public sealed class SignalPipelineWorker : BackgroundService
{
    private static readonly TimeSpan[] RecoveryRetryDelays =
        { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30) };

    private readonly SignalPipelineRunService _runs;
    private readonly SignalPipelineProcessor _processor;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SignalPipelineWorker> _logger;

    public SignalPipelineWorker(
        SignalPipelineRunService runs,
        SignalPipelineProcessor processor,
        IServiceScopeFactory scopeFactory,
        ILogger<SignalPipelineWorker> logger)
    {
        _runs = runs;
        _processor = processor;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Don't block host startup.
        await Task.Yield();

        try
        {
            await RecoverAsync(stoppingToken);

            await foreach (var runId in _runs.Reader.ReadAllAsync(stoppingToken))
            {
                await RunOneAsync(runId, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    /// <summary>Re-schedules runs a previous process left Queued/Running. Returns how many were found.</summary>
    public async Task<int> RecoverAsync(CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();
                var pending = await db.PipelineRuns.AsNoTracking()
                    .Where(r => r.Status == PipelineRunStatus.Queued || r.Status == PipelineRunStatus.Running)
                    .OrderBy(r => r.CreatedAt)
                    .Select(r => new { r.Id, r.Status })
                    .ToListAsync(ct);

                foreach (var run in pending)
                {
                    _logger.LogWarning("Recovering pipeline run {RunId} left {Status} by a previous process", run.Id, run.Status);
                    _runs.Schedule(run.Id);
                }

                return pending.Count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException && attempt < RecoveryRetryDelays.Length)
            {
                _logger.LogWarning(ex, "Pipeline run recovery failed (attempt {Attempt}); retrying", attempt + 1);
                await Task.Delay(RecoveryRetryDelays[attempt], ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Give up; the next POST /api/signals/run self-heals by scheduling any active run.
                _logger.LogError(ex, "Pipeline run recovery failed; active runs will be resumed on next enqueue");
                return 0;
            }
        }
    }

    public async Task RunOneAsync(Guid runId, CancellationToken stoppingToken)
    {
        try
        {
            await _processor.ProcessAsync(runId, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Pipeline run {RunId} interrupted by shutdown; it will resume on next start", runId);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Pipeline run {RunId} failed", runId);
            try
            {
                await _processor.FinalizeAsync(runId, ex.Message, CancellationToken.None);
            }
            catch (Exception finalizeEx)
            {
                // Left Running in the DB: recovered on next start or next enqueue.
                _logger.LogError(finalizeEx, "Could not mark pipeline run {RunId} as failed", runId);
            }
        }
        finally
        {
            _runs.MarkDone(runId);
        }
    }
}
