namespace Stockr.Application.Stocks.Abstractions;

public record PricePoint(long Time, double? Open, double? High, double? Low, double? Close, double? Volume);
public record PredictionPoint(long Time, double Close);
public record PriceHistoryResult(string Symbol, string Period, IReadOnlyList<PricePoint> Prices, IReadOnlyList<PredictionPoint> Prediction);

public interface IPriceHistoryClient
{
    Task<PriceHistoryResult> GetHistoryAsync(string symbol, string period, double? compositeScore = null, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, PriceHistoryResult>> GetBatchHistoryAsync(IReadOnlyList<string> symbols, string period, IReadOnlyDictionary<string, double>? compositeScores = null, CancellationToken ct = default);
}
