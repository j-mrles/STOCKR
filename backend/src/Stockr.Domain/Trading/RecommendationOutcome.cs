namespace Stockr.Domain.Trading;

/// <summary>
/// What actually happened after a recommendation: the stock's return and the SPY
/// benchmark's return over 1, 5 and 20 trading days from the entry close.
/// Filled in progressively by the outcome tracker as those days pass.
/// </summary>
public class RecommendationOutcome
{
    public const string Benchmark = "SPY";
    public static readonly int[] HorizonsInTradingDays = { 1, 5, 20 };

    public int Id { get; set; }
    public int RecommendationId { get; set; }

    // Snapshot of the recommendation at the time it was made.
    public string Symbol { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public double? CompositeScore { get; set; }
    public DateTime GeneratedAt { get; set; }

    // Sentiment inputs, kept so models can be compared on the same recommendations.
    public string? SentimentModel { get; set; }
    public double? SentimentVader { get; set; }
    public double? SentimentFinbert { get; set; }

    // Entry: the first close at or after the recommendation was generated.
    public DateOnly? EntryDate { get; set; }
    public double? EntryClose { get; set; }
    public double? BenchmarkEntryClose { get; set; }

    // Simple returns as fractions (0.02 = +2%).
    public double? Return1d { get; set; }
    public double? Return5d { get; set; }
    public double? Return20d { get; set; }
    public double? BenchmarkReturn1d { get; set; }
    public double? BenchmarkReturn5d { get; set; }
    public double? BenchmarkReturn20d { get; set; }

    /// <summary>True once every horizon is filled, or the tracking window has passed.</summary>
    public bool IsComplete { get; set; }
    public DateTime UpdatedAt { get; set; }
}
