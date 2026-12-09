namespace Stockr.Application.Recommendations.Outcomes;

public sealed record DailyClose(DateOnly Date, double Close);

public sealed record HorizonReturn(int TradingDays, double? Return, double? BenchmarkReturn);

public sealed record OutcomeResult(
    DateOnly? EntryDate,
    double? EntryClose,
    double? BenchmarkEntryClose,
    IReadOnlyList<HorizonReturn> Horizons);

/// <summary>
/// Pure functions that turn daily closes into a recommendation's realized returns.
/// </summary>
public static class OutcomeCalculator
{
    private static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly TimeSpan MarketClose = new(16, 0, 0);

    /// <summary>
    /// The earliest trading date whose close a user could have acted on. A recommendation made
    /// before 4:00 pm ET can be filled at that day's close; one made at or after the close
    /// (or on a weekend/holiday) gets the next available close.
    /// </summary>
    public static DateOnly EarliestEntryDate(DateTime generatedAtUtc)
    {
        var utc = DateTime.SpecifyKind(generatedAtUtc, DateTimeKind.Utc);
        var et = TimeZoneInfo.ConvertTimeFromUtc(utc, Eastern);
        var date = DateOnly.FromDateTime(et);
        return et.TimeOfDay >= MarketClose ? date.AddDays(1) : date;
    }

    /// <summary>
    /// Computes returns for each horizon (in trading days, counted on the stock's own calendar).
    /// The benchmark is measured between the same two dates; if it has no close on either
    /// date, its return for that horizon is null.
    /// </summary>
    public static OutcomeResult Compute(
        IReadOnlyList<DailyClose> stock,
        IReadOnlyList<DailyClose> benchmark,
        DateOnly earliestEntry,
        IReadOnlyList<int> horizons)
    {
        var ordered = stock.Where(c => c.Close > 0).OrderBy(c => c.Date).ToList();
        var entryIndex = ordered.FindIndex(c => c.Date >= earliestEntry);
        if (entryIndex < 0)
            return new OutcomeResult(null, null, null, horizons.Select(h => new HorizonReturn(h, null, null)).ToList());

        var bench = benchmark.Where(c => c.Close > 0)
            .GroupBy(c => c.Date)
            .ToDictionary(g => g.Key, g => g.Last().Close);

        var entry = ordered[entryIndex];
        double? benchEntry = bench.TryGetValue(entry.Date, out var be) ? be : null;

        var results = new List<HorizonReturn>(horizons.Count);
        foreach (var h in horizons)
        {
            var exitIndex = entryIndex + h;
            if (exitIndex >= ordered.Count)
            {
                results.Add(new HorizonReturn(h, null, null));
                continue;
            }

            var exit = ordered[exitIndex];
            double? benchReturn = benchEntry is { } b0 && bench.TryGetValue(exit.Date, out var b1)
                ? b1 / b0 - 1
                : null;
            results.Add(new HorizonReturn(h, exit.Close / entry.Close - 1, benchReturn));
        }

        return new OutcomeResult(entry.Date, entry.Close, benchEntry, results);
    }
}
