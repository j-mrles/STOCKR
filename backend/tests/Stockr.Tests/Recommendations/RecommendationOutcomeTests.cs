using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Stockr.Application.Recommendations.Outcomes;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;
using Stockr.Infrastructure.Recommendations.Outcomes;

namespace Stockr.Tests.Recommendations;

public class OutcomeCalculatorTests
{
    private static DateTime EtToUtc(int y, int m, int d, int h, int min) =>
        TimeZoneInfo.ConvertTimeToUtc(new DateTime(y, m, d, h, min, 0), TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));

    [Fact]
    public void EarliestEntry_BeforeClose_IsSameDay()
    {
        Assert.Equal(new DateOnly(2026, 12, 1), OutcomeCalculator.EarliestEntryDate(EtToUtc(2026, 12, 1, 10, 30)));
    }

    [Fact]
    public void EarliestEntry_AtOrAfterClose_IsNextDay()
    {
        Assert.Equal(new DateOnly(2026, 12, 2), OutcomeCalculator.EarliestEntryDate(EtToUtc(2026, 12, 1, 16, 0)));
        Assert.Equal(new DateOnly(2026, 12, 2), OutcomeCalculator.EarliestEntryDate(EtToUtc(2026, 12, 1, 21, 15)));
    }

    private static List<DailyClose> Series(DateOnly start, params double[] closes)
    {
        // consecutive weekdays starting at `start`
        var list = new List<DailyClose>();
        var d = start;
        foreach (var c in closes)
        {
            while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1);
            list.Add(new DailyClose(d, c));
            d = d.AddDays(1);
        }
        return list;
    }

    [Fact]
    public void Compute_UsesFirstCloseOnOrAfterEntry_AndCountsTradingDays()
    {
        // Sat 2026-11-28 recommendation -> entry Mon 11-30
        var stock = Series(new DateOnly(2026, 11, 26), 90, 100, 101, 102, 103, 104, 110);
        var spy = Series(new DateOnly(2026, 11, 26), 500, 600, 606, 606, 606, 606, 612);

        var r = OutcomeCalculator.Compute(stock, spy, new DateOnly(2026, 11, 28), new[] { 1, 5, 20 });

        Assert.Equal(new DateOnly(2026, 11, 30), r.EntryDate);
        Assert.Equal(101, r.EntryClose);
        var h1 = r.Horizons.Single(h => h.TradingDays == 1);
        Assert.Equal(102.0 / 101 - 1, h1.Return!.Value, 10);
        Assert.Equal(0.0, h1.BenchmarkReturn!.Value, 10);
        Assert.Null(r.Horizons.Single(h => h.TradingDays == 5).Return); // only 4 later closes
        Assert.Null(r.Horizons.Single(h => h.TradingDays == 20).Return);
    }

    [Fact]
    public void Compute_BenchmarkMissingOnExitDate_GivesNullBenchmarkReturn()
    {
        var stock = Series(new DateOnly(2026, 12, 1), 100, 110);
        var spy = new List<DailyClose> { new(new DateOnly(2026, 12, 1), 600) };

        var r = OutcomeCalculator.Compute(stock, spy, new DateOnly(2026, 12, 1), new[] { 1 });

        Assert.Equal(0.1, r.Horizons[0].Return!.Value, 10);
        Assert.Null(r.Horizons[0].BenchmarkReturn);
    }

    [Fact]
    public void Compute_NoCloseYet_ReturnsNoEntry()
    {
        var r = OutcomeCalculator.Compute(Series(new DateOnly(2026, 12, 1), 100), Array.Empty<DailyClose>(),
            new DateOnly(2026, 12, 5), new[] { 1 });
        Assert.Null(r.EntryDate);
    }
}

public class PerformanceReportCalculatorTests
{
    private static OutcomeSample S(string sym, int day, string action, double? score, double ret, double bench,
        double? vader = null, double? finbert = null) =>
        new(sym, new DateOnly(2026, 11, day), action, score, vader, finbert,
            new Dictionary<int, (double?, double?)> { [5] = (ret, bench) });

    [Fact]
    public void HitRates_AreRelativeToBenchmark()
    {
        var samples = new[]
        {
            S("AAPL", 2, "Buy", 0.8, 0.05, 0.01),   // buy hit (+4%)
            S("MSFT", 2, "Buy", 0.7, 0.00, 0.01),   // buy miss (-1%)
            S("TSLA", 2, "Sell", 0.2, -0.03, 0.01), // sell hit (-4%)
            S("NVDA", 2, "Hold", 0.5, 0.02, 0.01),
        };

        var h = PerformanceReportCalculator.Build(samples, new[] { 5 }, "SPY", DateTime.UtcNow).Horizons.Single();

        Assert.Equal(4, h.Samples);
        Assert.Equal(2, h.Buy.Count);
        Assert.Equal(0.5, h.Buy.HitRate);
        Assert.Equal(1.0, h.Sell.HitRate);
        Assert.Null(h.Hold.HitRate);
        Assert.Equal(2.0 / 3, h.DirectionalHitRate!.Value, 10);
        Assert.Equal(((0.04) + (-0.01) + (-0.04) + 0.01) / 4, h.AvgExcessReturn!.Value, 10);
        Assert.False(h.EnoughData);
    }

    [Fact]
    public void DuplicateRecommendationsAcrossUsers_CountOnce()
    {
        var samples = new[]
        {
            S("AAPL", 2, "Buy", 0.8, 0.05, 0.01),
            S("aapl", 2, "buy", 0.8, 0.05, 0.01), // second user, same signal
            S("AAPL", 3, "Buy", 0.8, 0.05, 0.01),
        };

        var report = PerformanceReportCalculator.Build(samples, new[] { 5 }, "SPY", DateTime.UtcNow);

        Assert.Equal(3, report.TrackedRecommendations);
        Assert.Equal(2, report.UniqueSignals);
        Assert.Equal(2, report.Horizons.Single().Samples);
    }

    [Fact]
    public void ScoreCorrelation_PositiveWhenHigherScoresDoBetter()
    {
        var samples = Enumerable.Range(1, 10)
            .Select(i => S($"S{i}", 2, "Buy", i / 10.0, i / 100.0, 0, vader: -i / 10.0, finbert: i / 10.0))
            .ToList();

        var h = PerformanceReportCalculator.Build(samples, new[] { 5 }, "SPY", DateTime.UtcNow).Horizons.Single();

        Assert.Equal(1.0, h.ScoreCorrelation!.Value, 10);
        Assert.Equal(-1.0, h.Sentiment.Single(s => s.Model == "vader").Correlation!.Value, 10);
        Assert.Equal(1.0, h.Sentiment.Single(s => s.Model == "finbert").Correlation!.Value, 10);
    }

    [Fact]
    public void Spearman_HandlesTiesAndSmallSamples()
    {
        Assert.Null(PerformanceReportCalculator.Spearman(new[] { 1.0, 2.0 }, new[] { 1.0, 2.0 }));
        Assert.Null(PerformanceReportCalculator.Spearman(new[] { 1.0, 1.0, 1.0 }, new[] { 1.0, 2.0, 3.0 }));
        var rho = PerformanceReportCalculator.Spearman(new[] { 1.0, 2.0, 2.0, 3.0 }, new[] { 10.0, 20.0, 20.0, 30.0 });
        Assert.Equal(1.0, rho!.Value, 10);
    }

    [Fact]
    public void MissingHorizonData_IsExcluded()
    {
        var pending = new OutcomeSample("AAPL", new DateOnly(2026, 11, 2), "Buy", 0.5, null, null,
            new Dictionary<int, (double?, double?)> { [5] = (null, null) });

        var h = PerformanceReportCalculator.Build(new[] { pending }, new[] { 5 }, "SPY", DateTime.UtcNow).Horizons.Single();

        Assert.Equal(0, h.Samples);
        Assert.Null(h.AvgExcessReturn);
    }
}

public class RecommendationOutcomeTrackerTests
{
    private sealed class FixedTime(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc, TimeSpan.Zero);
    }

    private sealed class FakeCloses : IDailyCloseClient
    {
        public Dictionary<string, IReadOnlyList<DailyClose>> Data { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool Fail { get; set; }
        public List<(IReadOnlyCollection<string> Symbols, DateOnly Start)> Calls { get; } = new();

        public Task<IReadOnlyDictionary<string, IReadOnlyList<DailyClose>>> GetDailyClosesAsync(
            IReadOnlyCollection<string> symbols, DateOnly start, CancellationToken ct = default)
        {
            Calls.Add((symbols, start));
            if (Fail) throw new HttpRequestException("sidecar down");
            return Task.FromResult<IReadOnlyDictionary<string, IReadOnlyList<DailyClose>>>(Data);
        }
    }

    private static readonly DateTime Now = new(2026, 12, 31, 18, 0, 0, DateTimeKind.Utc);
    // Mon 2026-11-30 10:00 ET
    private static readonly DateTime Generated = new(2026, 11, 30, 15, 0, 0, DateTimeKind.Utc);

    private static StockrDbContext NewDb() =>
        new(new DbContextOptionsBuilder<StockrDbContext>().UseInMemoryDatabase($"outcomes-{Guid.NewGuid()}").Options);

    private static TradeRecommendation Rec(int userId, string symbol, string action, DateTime generatedAt, string? indicatorsJson = null) => new()
    {
        UserId = userId, Symbol = symbol, Side = action.ToLowerInvariant(), Action = action, Status = "Active",
        Strength = "Strong", Evidence = "e", Reasoning = "r", RiskLevel = "Low", CompositeScore = 0.7,
        IndicatorsJson = indicatorsJson, GeneratedAt = generatedAt, ExpiresAt = generatedAt.AddHours(4),
        CreatedAt = generatedAt, UpdatedAt = generatedAt,
    };

    private static List<DailyClose> Weekdays(DateOnly start, int count, Func<int, double> close)
    {
        var list = new List<DailyClose>();
        var d = start;
        for (var i = 0; list.Count < count; d = d.AddDays(1))
        {
            if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            list.Add(new DailyClose(d, close(i++)));
        }
        return list;
    }

    private static RecommendationOutcomeTracker Tracker(StockrDbContext db, IDailyCloseClient closes) =>
        new(db, closes, Options.Create(new OutcomeTrackingOptions()), NullLogger<RecommendationOutcomeTracker>.Instance, new FixedTime(Now));

    [Fact]
    public async Task Refresh_CreatesCompleteOutcomeWithAllHorizons_AndReadsLegacySentiment()
    {
        using var db = NewDb();
        db.TradeRecommendations.Add(Rec(1, "AAPL", "Buy", Generated, """{"sentiment_score":0.42}"""));
        await db.SaveChangesAsync();
        var closes = new FakeCloses();
        closes.Data["AAPL"] = Weekdays(new DateOnly(2026, 11, 30), 25, i => 100 + i);
        closes.Data["SPY"] = Weekdays(new DateOnly(2026, 11, 30), 25, _ => 600);

        var updated = await Tracker(db, closes).RefreshAsync();

        Assert.Equal(1, updated);
        var o = await db.RecommendationOutcomes.SingleAsync();
        Assert.Equal(new DateOnly(2026, 11, 30), o.EntryDate);
        Assert.Equal(0.01, o.Return1d!.Value, 10);
        Assert.Equal(0.05, o.Return5d!.Value, 10);
        Assert.Equal(0.20, o.Return20d!.Value, 10);
        Assert.Equal(0.0, o.BenchmarkReturn20d!.Value, 10);
        Assert.True(o.IsComplete);
        Assert.Equal("vader", o.SentimentModel);
        Assert.Equal(0.42, o.SentimentVader);
        Assert.Null(o.SentimentFinbert);
        Assert.Contains("SPY", closes.Calls.Single().Symbols);
    }

    [Fact]
    public async Task Refresh_PartialData_StaysIncomplete_ThenCompletesOnLaterRun()
    {
        using var db = NewDb();
        db.TradeRecommendations.Add(Rec(1, "MSFT", "Sell", Generated,
            """{"sentiment_score":0.1,"sentiment_vader":0.1,"sentiment_finbert":-0.3,"sentiment_model":"vader"}"""));
        await db.SaveChangesAsync();
        var closes = new FakeCloses();
        closes.Data["MSFT"] = Weekdays(new DateOnly(2026, 11, 30), 8, i => 100 - i);
        closes.Data["SPY"] = Weekdays(new DateOnly(2026, 11, 30), 8, _ => 600);
        var tracker = Tracker(db, closes);

        await tracker.RefreshAsync();
        var o = await db.RecommendationOutcomes.SingleAsync();
        Assert.NotNull(o.Return5d);
        Assert.Null(o.Return20d);
        Assert.False(o.IsComplete);
        Assert.Equal(-0.3, o.SentimentFinbert);

        closes.Data["MSFT"] = Weekdays(new DateOnly(2026, 11, 30), 22, i => 100 - i);
        closes.Data["SPY"] = Weekdays(new DateOnly(2026, 11, 30), 22, _ => 600);
        await tracker.RefreshAsync();

        o = await db.RecommendationOutcomes.SingleAsync();
        Assert.Equal(-0.20, o.Return20d!.Value, 10);
        Assert.True(o.IsComplete);
        Assert.Equal(1, await db.RecommendationOutcomes.CountAsync());
    }

    [Fact]
    public async Task Refresh_SkipsCompletedAndOldRecommendations()
    {
        using var db = NewDb();
        var done = Rec(1, "AAPL", "Buy", Generated);
        var old = Rec(1, "OLD", "Buy", Now.AddDays(-90));
        db.TradeRecommendations.AddRange(done, old);
        await db.SaveChangesAsync();
        db.RecommendationOutcomes.Add(new RecommendationOutcome
        {
            RecommendationId = done.Id, Symbol = "AAPL", Action = "Buy", GeneratedAt = Generated, IsComplete = true,
        });
        await db.SaveChangesAsync();
        var closes = new FakeCloses();

        var updated = await Tracker(db, closes).RefreshAsync();

        Assert.Equal(0, updated);
        Assert.Empty(closes.Calls);
    }

    [Fact]
    public async Task Refresh_ClosesStaleIncompleteOutcomes()
    {
        using var db = NewDb();
        var old = Rec(1, "GONE", "Buy", Now.AddDays(-60));
        db.TradeRecommendations.Add(old);
        await db.SaveChangesAsync();
        db.RecommendationOutcomes.Add(new RecommendationOutcome
        {
            RecommendationId = old.Id, Symbol = "GONE", Action = "Buy", GeneratedAt = old.GeneratedAt, IsComplete = false,
        });
        await db.SaveChangesAsync();

        await Tracker(db, new FakeCloses()).RefreshAsync();

        Assert.True((await db.RecommendationOutcomes.SingleAsync()).IsComplete);
    }

    [Fact]
    public async Task Refresh_SidecarFailure_DoesNotThrowOrWrite()
    {
        using var db = NewDb();
        db.TradeRecommendations.Add(Rec(1, "AAPL", "Buy", Generated));
        await db.SaveChangesAsync();

        var updated = await Tracker(db, new FakeCloses { Fail = true }).RefreshAsync();

        Assert.Equal(0, updated);
        Assert.Empty(db.RecommendationOutcomes);
    }

    [Fact]
    public async Task PerformanceService_ReportsFromStoredOutcomes()
    {
        using var db = NewDb();
        db.TradeRecommendations.Add(Rec(1, "AAPL", "Buy", Generated));
        await db.SaveChangesAsync();
        var closes = new FakeCloses();
        closes.Data["AAPL"] = Weekdays(new DateOnly(2026, 11, 30), 25, i => 100 + i);
        closes.Data["SPY"] = Weekdays(new DateOnly(2026, 11, 30), 25, _ => 600);
        await Tracker(db, closes).RefreshAsync();

        var report = await new RecommendationPerformanceService(db, new FixedTime(Now)).GetReportAsync();

        Assert.Equal(1, report.UniqueSignals);
        var h5 = report.Horizons.Single(h => h.TradingDays == 5);
        Assert.Equal(1, h5.Buy.Count);
        Assert.Equal(1.0, h5.Buy.HitRate);
        Assert.Equal(0.05, h5.AvgExcessReturn!.Value, 10);
    }
}
