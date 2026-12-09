namespace Stockr.Application.Signals;

/// <summary>Enqueues and reports on persisted signal pipeline runs.</summary>
public interface ISignalPipelineRunService
{
    /// <summary>
    /// Creates a Queued run and hands it to the background worker. If a run is already
    /// Queued/Running, no new run is created and the existing run is returned instead.
    /// </summary>
    Task<EnqueuePipelineRunResult> EnqueueAsync(CancellationToken ct = default);

    Task<PipelineRunStatusDto?> GetAsync(Guid runId, CancellationToken ct = default);
}

public sealed record EnqueuePipelineRunResult(Guid RunId, bool Created, string Status);

public sealed record PipelineRunStatusDto(
    Guid RunId,
    string Status,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    int TotalUsers,
    int ProcessedUsers,
    int SucceededUsers,
    int FailedUsers,
    int AttemptCount,
    string? LastError);
