namespace Stockr.Infrastructure.Signals;

/// <summary>Configuration for the background signals pipeline (section "SignalsPipeline").</summary>
public sealed class SignalPipelineOptions
{
    public const string SectionName = "SignalsPipeline";

    /// <summary>How many users are analyzed in parallel. Each user gets its own DI scope.</summary>
    public int MaxConcurrency { get; set; } = 2;

    /// <summary>
    /// How many times a run may be started/resumed before it is abandoned as Failed.
    /// Guards against a crash loop where the same run kills the process on every restart.
    /// </summary>
    public int MaxAttempts { get; set; } = 5;
}
