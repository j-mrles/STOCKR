namespace Stockr.Domain.Signals;

/// <summary>
/// A persisted run of the signals/recommendation pipeline (triggered by the cron endpoint).
/// Persisting the run lets a restarted process resume work instead of silently dropping it.
/// </summary>
public class PipelineRun
{
    public Guid Id { get; set; }

    /// <summary>One of the <see cref="PipelineRunStatus"/> values, stored as a string.</summary>
    public string Status { get; set; } = PipelineRunStatus.Queued;

    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public int TotalUsers { get; set; }
    public int SucceededUsers { get; set; }
    public int FailedUsers { get; set; }

    /// <summary>Number of times a worker has started (or resumed) processing this run.</summary>
    public int AttemptCount { get; set; }

    public string? LastError { get; set; }

    public List<PipelineRunUserResult> UserResults { get; set; } = new();
}

public static class PipelineRunStatus
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Succeeded = "Succeeded";
    public const string PartiallyFailed = "PartiallyFailed";
    public const string Failed = "Failed";

    public static bool IsActive(string status) => status == Queued || status == Running;
}

/// <summary>
/// Per-user progress for a <see cref="PipelineRun"/>. A row exists once a user has been
/// processed (successfully or not); a resumed run skips users that already have a row.
/// </summary>
public class PipelineRunUserResult
{
    public long Id { get; set; }
    public Guid PipelineRunId { get; set; }
    public int UserId { get; set; }
    public bool Succeeded { get; set; }
    public string? Error { get; set; }
    public DateTime CompletedAt { get; set; }
}
