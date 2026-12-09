using Microsoft.EntityFrameworkCore;
using Stockr.Application.Recommendations.Outcomes;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Recommendations.Outcomes;

public sealed class RecommendationPerformanceService : IRecommendationPerformanceService
{
    private readonly StockrDbContext _db;
    private readonly TimeProvider _time;

    public RecommendationPerformanceService(StockrDbContext db, TimeProvider? time = null)
    {
        _db = db;
        _time = time ?? TimeProvider.System;
    }

    public async Task<PerformanceReport> GetReportAsync(CancellationToken ct = default)
    {
        var rows = await _db.RecommendationOutcomes
            .AsNoTracking()
            .Where(o => o.EntryDate != null)
            .ToListAsync(ct);

        var samples = rows.Select(o => new OutcomeSample(
            o.Symbol,
            o.EntryDate!.Value,
            o.Action,
            o.CompositeScore,
            o.SentimentVader,
            o.SentimentFinbert,
            new Dictionary<int, (double?, double?)>
            {
                [1] = (o.Return1d, o.BenchmarkReturn1d),
                [5] = (o.Return5d, o.BenchmarkReturn5d),
                [20] = (o.Return20d, o.BenchmarkReturn20d),
            })).ToList();

        return PerformanceReportCalculator.Build(
            samples,
            RecommendationOutcome.HorizonsInTradingDays,
            RecommendationOutcome.Benchmark,
            _time.GetUtcNow().UtcDateTime);
    }
}
