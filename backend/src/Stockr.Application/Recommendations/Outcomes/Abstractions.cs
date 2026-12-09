namespace Stockr.Application.Recommendations.Outcomes;

/// <summary>Daily closing prices from the Python sidecar (yfinance, split/dividend adjusted).</summary>
public interface IDailyCloseClient
{
    Task<IReadOnlyDictionary<string, IReadOnlyList<DailyClose>>> GetDailyClosesAsync(
        IReadOnlyCollection<string> symbols, DateOnly start, CancellationToken ct = default);
}

/// <summary>Fills in realized returns for recent recommendations.</summary>
public interface IRecommendationOutcomeTracker
{
    /// <returns>Number of outcome rows created or updated.</returns>
    Task<int> RefreshAsync(CancellationToken ct = default);
}

/// <summary>Builds the system-wide track record from stored outcomes.</summary>
public interface IRecommendationPerformanceService
{
    Task<PerformanceReport> GetReportAsync(CancellationToken ct = default);
}
