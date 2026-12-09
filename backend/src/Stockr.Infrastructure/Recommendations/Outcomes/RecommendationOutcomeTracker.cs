using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stockr.Application.Recommendations.Dtos;
using Stockr.Application.Recommendations.Outcomes;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Recommendations.Outcomes;

public sealed class OutcomeTrackingOptions
{
    public const string SectionName = "OutcomeTracking";

    public bool Enabled { get; set; } = true;
    /// <summary>Recommendations older than this stop being tracked (20 trading days ≈ 28 calendar days).</summary>
    public int WindowDays { get; set; } = 45;
    public int StartupDelaySeconds { get; set; } = 120;
    public double IntervalHours { get; set; } = 6;
}

public sealed class RecommendationOutcomeTracker : IRecommendationOutcomeTracker
{
    private readonly StockrDbContext _db;
    private readonly IDailyCloseClient _closes;
    private readonly OutcomeTrackingOptions _options;
    private readonly ILogger<RecommendationOutcomeTracker> _logger;
    private readonly TimeProvider _time;

    public RecommendationOutcomeTracker(
        StockrDbContext db,
        IDailyCloseClient closes,
        IOptions<OutcomeTrackingOptions> options,
        ILogger<RecommendationOutcomeTracker> logger,
        TimeProvider? time = null)
    {
        _db = db;
        _closes = closes;
        _options = options.Value;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    public async Task<int> RefreshAsync(CancellationToken ct = default)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var windowStart = now.AddDays(-_options.WindowDays);

        // Outcomes that aged out of the window without every horizon filled (delisted symbol,
        // missing data) are closed so they stop being re-fetched.
        var stale = await _db.RecommendationOutcomes
            .Where(o => !o.IsComplete && o.GeneratedAt < windowStart)
            .ToListAsync(ct);
        foreach (var o in stale)
        {
            o.IsComplete = true;
            o.UpdatedAt = now;
        }

        var completedIds = _db.RecommendationOutcomes.Where(o => o.IsComplete).Select(o => o.RecommendationId);
        var recs = await _db.TradeRecommendations
            .AsNoTracking()
            .Where(r => r.GeneratedAt >= windowStart && r.GeneratedAt <= now && !completedIds.Contains(r.Id))
            .ToListAsync(ct);

        if (recs.Count == 0)
        {
            await _db.SaveChangesAsync(ct);
            return stale.Count;
        }

        var recIds = recs.Select(r => r.Id).ToList();
        var existing = await _db.RecommendationOutcomes
            .Where(o => recIds.Contains(o.RecommendationId))
            .ToDictionaryAsync(o => o.RecommendationId, ct);

        var start = recs.Min(r => OutcomeCalculator.EarliestEntryDate(r.GeneratedAt)).AddDays(-3);
        var symbols = recs.Select(r => r.Symbol.ToUpperInvariant()).Append(RecommendationOutcome.Benchmark).Distinct().ToList();

        IReadOnlyDictionary<string, IReadOnlyList<DailyClose>> closes;
        try
        {
            closes = await _closes.GetDailyClosesAsync(symbols, start, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Outcome tracking skipped: could not fetch daily closes for {Count} symbols", symbols.Count);
            await _db.SaveChangesAsync(ct);
            return stale.Count;
        }

        var benchmark = closes.TryGetValue(RecommendationOutcome.Benchmark, out var spy) ? spy : Array.Empty<DailyClose>();
        var updated = stale.Count;

        foreach (var rec in recs)
        {
            if (!closes.TryGetValue(rec.Symbol.ToUpperInvariant(), out var series) || series.Count == 0)
                continue;

            var result = OutcomeCalculator.Compute(
                series, benchmark, OutcomeCalculator.EarliestEntryDate(rec.GeneratedAt), RecommendationOutcome.HorizonsInTradingDays);
            if (result.EntryDate is null)
                continue; // entry close not available yet

            if (!existing.TryGetValue(rec.Id, out var outcome))
            {
                var sentiment = ReadSentiment(rec.IndicatorsJson);
                outcome = new RecommendationOutcome
                {
                    RecommendationId = rec.Id,
                    Symbol = rec.Symbol.ToUpperInvariant(),
                    Action = rec.Action,
                    CompositeScore = rec.CompositeScore,
                    GeneratedAt = rec.GeneratedAt,
                    SentimentModel = sentiment.Model,
                    SentimentVader = sentiment.Vader,
                    SentimentFinbert = sentiment.Finbert,
                };
                _db.RecommendationOutcomes.Add(outcome);
            }

            Apply(outcome, result);
            outcome.UpdatedAt = now;
            updated++;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Outcome tracking updated {Updated} rows from {Candidates} recommendations", updated, recs.Count);
        return updated;
    }

    private static void Apply(RecommendationOutcome o, OutcomeResult r)
    {
        o.EntryDate = r.EntryDate;
        o.EntryClose = r.EntryClose;
        o.BenchmarkEntryClose = r.BenchmarkEntryClose;
        foreach (var h in r.Horizons)
        {
            switch (h.TradingDays)
            {
                case 1: o.Return1d = h.Return; o.BenchmarkReturn1d = h.BenchmarkReturn; break;
                case 5: o.Return5d = h.Return; o.BenchmarkReturn5d = h.BenchmarkReturn; break;
                case 20: o.Return20d = h.Return; o.BenchmarkReturn20d = h.BenchmarkReturn; break;
            }
        }
        o.IsComplete = o.Return20d.HasValue && o.BenchmarkReturn20d.HasValue;
    }

    /// <summary>
    /// Reads sentiment from the stored indicators. Recommendations made before the FinBERT
    /// comparison only have sentiment_score, which was always VADER.
    /// </summary>
    public static (string? Model, double? Vader, double? Finbert) ReadSentiment(string? indicatorsJson)
    {
        if (string.IsNullOrWhiteSpace(indicatorsJson)) return (null, null, null);
        try
        {
            var dto = JsonSerializer.Deserialize<IndicatorDataDto>(indicatorsJson);
            if (dto is null) return (null, null, null);
            var model = dto.SentimentModel ?? (dto.SentimentScore.HasValue ? "vader" : null);
            var vader = dto.SentimentVader ?? (dto.SentimentModel is null ? dto.SentimentScore : null);
            return (model, vader, dto.SentimentFinbert);
        }
        catch (JsonException)
        {
            return (null, null, null);
        }
    }
}
