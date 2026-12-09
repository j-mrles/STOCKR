namespace Stockr.Application.Recommendations.Outcomes;

/// <summary>One tracked recommendation, reduced to what the report needs.</summary>
public sealed record OutcomeSample(
    string Symbol,
    DateOnly EntryDate,
    string Action,
    double? CompositeScore,
    double? SentimentVader,
    double? SentimentFinbert,
    IReadOnlyDictionary<int, (double? Return, double? BenchmarkReturn)> Horizons);

public sealed record ActionStats(int Count, double? HitRate, double? AvgExcessReturn);

public sealed record SentimentModelStats(string Model, int Samples, double? Correlation);

public sealed record HorizonPerformance(
    int TradingDays,
    int Samples,
    bool EnoughData,
    double? AvgExcessReturn,
    double? DirectionalHitRate,
    double? ScoreCorrelation,
    ActionStats Buy,
    ActionStats Sell,
    ActionStats Hold,
    IReadOnlyList<SentimentModelStats> Sentiment);

public sealed record PerformanceReport(
    DateTime GeneratedAt,
    string Benchmark,
    int TrackedRecommendations,
    int UniqueSignals,
    int MinimumSamplesForConclusions,
    IReadOnlyList<HorizonPerformance> Horizons);

/// <summary>
/// Turns tracked outcomes into a track record.
///
/// Excess return = stock return − SPY return over the same days. A Buy is a hit when excess
/// is positive, a Sell when it is negative. ScoreCorrelation is the Spearman rank correlation
/// between the composite score and excess return: above 0 means higher scores were followed by
/// better relative returns. In finance an "information coefficient" of 0.05 is already useful
/// and anything near 0 means no measurable edge.
///
/// Several users can watch the same symbol, which creates identical recommendations; those are
/// counted once per (symbol, entry date, action) so popular stocks don't dominate.
/// </summary>
public static class PerformanceReportCalculator
{
    public const int MinimumSamples = 30;

    public static PerformanceReport Build(
        IReadOnlyList<OutcomeSample> samples,
        IReadOnlyList<int> horizons,
        string benchmark,
        DateTime generatedAtUtc)
    {
        var unique = samples
            .GroupBy(s => (s.Symbol.ToUpperInvariant(), s.EntryDate, Normalize(s.Action)))
            .Select(g => g.First())
            .ToList();

        var perHorizon = horizons.Select(h => BuildHorizon(unique, h)).ToList();

        return new PerformanceReport(generatedAtUtc, benchmark, samples.Count, unique.Count, MinimumSamples, perHorizon);
    }

    private static HorizonPerformance BuildHorizon(IReadOnlyList<OutcomeSample> unique, int h)
    {
        var rows = unique
            .Select(s => (Sample: s, Excess: Excess(s, h)))
            .Where(x => x.Excess.HasValue)
            .Select(x => (x.Sample, Excess: x.Excess!.Value))
            .ToList();

        ActionStats Stats(string action, Func<double, bool>? isHit)
        {
            var group = rows.Where(r => Normalize(r.Sample.Action) == action).ToList();
            if (group.Count == 0) return new ActionStats(0, null, null);
            double? hitRate = isHit is null ? null : group.Count(r => isHit(r.Excess)) / (double)group.Count;
            return new ActionStats(group.Count, hitRate, group.Average(r => r.Excess));
        }

        var buy = Stats("buy", e => e > 0);
        var sell = Stats("sell", e => e < 0);
        var hold = Stats("hold", null);

        var directional = rows.Where(r => Normalize(r.Sample.Action) is "buy" or "sell").ToList();
        double? directionalHitRate = directional.Count == 0
            ? null
            : directional.Count(r => Normalize(r.Sample.Action) == "buy" ? r.Excess > 0 : r.Excess < 0) / (double)directional.Count;

        var scored = rows.Where(r => r.Sample.CompositeScore.HasValue).ToList();
        var scoreCorrelation = Spearman(scored.Select(r => r.Sample.CompositeScore!.Value).ToList(), scored.Select(r => r.Excess).ToList());

        var sentiment = new List<SentimentModelStats>();
        foreach (var (model, pick) in new (string, Func<OutcomeSample, double?>)[]
                 {
                     ("vader", s => s.SentimentVader),
                     ("finbert", s => s.SentimentFinbert),
                 })
        {
            var withScore = rows.Where(r => pick(r.Sample).HasValue).ToList();
            sentiment.Add(new SentimentModelStats(
                model,
                withScore.Count,
                Spearman(withScore.Select(r => pick(r.Sample)!.Value).ToList(), withScore.Select(r => r.Excess).ToList())));
        }

        return new HorizonPerformance(
            h,
            rows.Count,
            rows.Count >= MinimumSamples,
            rows.Count == 0 ? null : rows.Average(r => r.Excess),
            directionalHitRate,
            scoreCorrelation,
            buy,
            sell,
            hold,
            sentiment);
    }

    private static double? Excess(OutcomeSample s, int h) =>
        s.Horizons.TryGetValue(h, out var v) && v.Return is { } r && v.BenchmarkReturn is { } b ? r - b : null;

    private static string Normalize(string action) => action.Trim().ToLowerInvariant();

    /// <summary>Spearman rank correlation (average ranks for ties). Null below 3 points or with no variance.</summary>
    public static double? Spearman(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        if (x.Count != y.Count || x.Count < 3) return null;
        return Pearson(Ranks(x), Ranks(y));
    }

    private static double[] Ranks(IReadOnlyList<double> values)
    {
        var order = values.Select((v, i) => (v, i)).OrderBy(p => p.v).ToArray();
        var ranks = new double[values.Count];
        for (var i = 0; i < order.Length;)
        {
            var j = i;
            while (j + 1 < order.Length && order[j + 1].v.Equals(order[i].v)) j++;
            var avg = (i + j) / 2.0 + 1;
            for (var k = i; k <= j; k++) ranks[order[k].i] = avg;
            i = j + 1;
        }
        return ranks;
    }

    private static double? Pearson(double[] x, double[] y)
    {
        var mx = x.Average();
        var my = y.Average();
        double sxy = 0, sxx = 0, syy = 0;
        for (var i = 0; i < x.Length; i++)
        {
            var dx = x[i] - mx;
            var dy = y[i] - my;
            sxy += dx * dy;
            sxx += dx * dx;
            syy += dy * dy;
        }
        if (sxx == 0 || syy == 0) return null;
        return sxy / Math.Sqrt(sxx * syy);
    }
}
