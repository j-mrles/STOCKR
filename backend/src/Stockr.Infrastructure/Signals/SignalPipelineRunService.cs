using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Stockr.Application.Signals;
using Stockr.Domain.Signals;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Signals;

/// <summary>
/// Singleton that persists pipeline runs and hands their ids to <see cref="SignalPipelineWorker"/>
/// through an in-process channel. The database row is the source of truth: the channel is only a
/// wake-up signal, so anything lost from it on restart is recovered from Queued/Running rows.
/// </summary>
public sealed class SignalPipelineRunService : ISignalPipelineRunService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SignalPipelineRunService> _logger;
    private readonly Channel<Guid> _channel =
        Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    // Runs that are queued in the channel or being processed by this process.
    private readonly ConcurrentDictionary<Guid, byte> _scheduled = new();

    // Serializes the "is a run active? otherwise insert one" check within this process.
    // The partial unique index IX_PipelineRuns_SingleActive enforces it across processes.
    private readonly SemaphoreSlim _enqueueLock = new(1, 1);

    public SignalPipelineRunService(IServiceScopeFactory scopeFactory, ILogger<SignalPipelineRunService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public ChannelReader<Guid> Reader => _channel.Reader;

    /// <summary>Hands a run to the worker unless this process already has it queued/in flight.</summary>
    public bool Schedule(Guid runId)
    {
        if (!_scheduled.TryAdd(runId, 0))
            return false;

        _channel.Writer.TryWrite(runId);
        return true;
    }

    /// <summary>Called by the worker once it is done with a run (finished or abandoned).</summary>
    public void MarkDone(Guid runId) => _scheduled.TryRemove(runId, out _);

    public async Task<EnqueuePipelineRunResult> EnqueueAsync(CancellationToken ct = default)
    {
        await _enqueueLock.WaitAsync(ct);
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();

            var active = await FindActiveRunAsync(db, ct);
            if (active is not null)
            {
                // Self-heal: if the run is active in the DB but this process is not working on it
                // (e.g. startup recovery failed because the DB was briefly unreachable), pick it up.
                if (Schedule(active.Id))
                    _logger.LogWarning("Pipeline run {RunId} was {Status} but not scheduled — resuming it", active.Id, active.Status);

                return new EnqueuePipelineRunResult(active.Id, Created: false, active.Status);
            }

            var run = new PipelineRun
            {
                Id = Guid.NewGuid(),
                Status = PipelineRunStatus.Queued,
                CreatedAt = DateTime.UtcNow,
            };
            db.PipelineRuns.Add(run);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                // Another process inserted an active run between our check and insert.
                db.ChangeTracker.Clear();
                var winner = await FindActiveRunAsync(db, ct);
                if (winner is null)
                    throw;

                _logger.LogInformation(ex, "Pipeline run {RunId} already active (concurrent enqueue)", winner.Id);
                return new EnqueuePipelineRunResult(winner.Id, Created: false, winner.Status);
            }

            Schedule(run.Id);
            _logger.LogInformation("Pipeline run {RunId} queued", run.Id);
            return new EnqueuePipelineRunResult(run.Id, Created: true, run.Status);
        }
        finally
        {
            _enqueueLock.Release();
        }
    }

    public async Task<PipelineRunStatusDto?> GetAsync(Guid runId, CancellationToken ct = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();

        var run = await db.PipelineRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null)
            return null;

        int succeeded = run.SucceededUsers;
        int failed = run.FailedUsers;

        if (PipelineRunStatus.IsActive(run.Status))
        {
            // Counters on the run row are only finalized at completion; report live progress.
            var results = await db.PipelineRunUserResults.AsNoTracking()
                .Where(r => r.PipelineRunId == runId)
                .GroupBy(r => r.Succeeded)
                .Select(g => new { Succeeded = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            succeeded = results.Where(r => r.Succeeded).Sum(r => r.Count);
            failed = results.Where(r => !r.Succeeded).Sum(r => r.Count);
        }

        return new PipelineRunStatusDto(
            run.Id,
            run.Status,
            run.CreatedAt,
            run.StartedAt,
            run.CompletedAt,
            run.TotalUsers,
            succeeded + failed,
            succeeded,
            failed,
            run.AttemptCount,
            run.LastError);
    }

    internal static Task<PipelineRun?> FindActiveRunAsync(StockrDbContext db, CancellationToken ct) =>
        db.PipelineRuns
            .Where(r => r.Status == PipelineRunStatus.Queued || r.Status == PipelineRunStatus.Running)
            .OrderBy(r => r.CreatedAt)
            .FirstOrDefaultAsync(ct);
}
