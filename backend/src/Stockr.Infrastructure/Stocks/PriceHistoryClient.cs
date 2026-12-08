using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Infrastructure.Stocks;

public sealed class PriceHistoryClient : IPriceHistoryClient
{
    private readonly HttpClient _httpClient;

    public PriceHistoryClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        var baseUrl = configuration.GetNonEmpty("SignalService:BaseUrl")
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000";
        _httpClient.BaseAddress = new Uri(baseUrl);
    }

    public async Task<PriceHistoryResult> GetHistoryAsync(string symbol, string period, double? compositeScore = null, CancellationToken ct = default)
    {
        var url = $"/prices/history?symbol={Uri.EscapeDataString(symbol)}&period={Uri.EscapeDataString(period)}";
        if (compositeScore.HasValue)
            url += $"&composite_score={compositeScore.Value:F4}";

        var response = await _httpClient.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();

        var dto = await response.Content.ReadFromJsonAsync<PriceHistoryDto>(cancellationToken: ct)
            ?? throw new InvalidOperationException("Price history returned null.");

        return new PriceHistoryResult(
            dto.Symbol,
            dto.Period,
            dto.Prices.Select(p => new PricePoint(p.Time, p.Open, p.High, p.Low, p.Close, p.Volume)).ToList(),
            dto.Prediction.Select(p => new PredictionPoint(p.Time, p.Close)).ToList()
        );
    }

    public async Task<IReadOnlyDictionary<string, PriceHistoryResult>> GetBatchHistoryAsync(
        IReadOnlyList<string> symbols,
        string period,
        IReadOnlyDictionary<string, double>? compositeScores = null,
        CancellationToken ct = default)
    {
        var symbolsParam = string.Join(",", symbols.Select(Uri.EscapeDataString));
        var url = $"/prices/batch?symbols={symbolsParam}&period={Uri.EscapeDataString(period)}";

        if (compositeScores is { Count: > 0 })
        {
            var scores = string.Join(",", symbols.Select(s =>
                compositeScores.TryGetValue(s, out var v) ? v.ToString("F4") : ""));
            url += $"&composite_scores={Uri.EscapeDataString(scores)}";
        }

        var response = await _httpClient.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();

        var batch = await response.Content.ReadFromJsonAsync<BatchPriceHistoryDto>(cancellationToken: ct)
            ?? throw new InvalidOperationException("Batch price history returned null.");

        return batch.Results.ToDictionary(
            kvp => kvp.Key,
            kvp => (PriceHistoryResult)new PriceHistoryResult(
                kvp.Value.Symbol,
                kvp.Value.Period,
                kvp.Value.Prices.Select(p => new PricePoint(p.Time, p.Open, p.High, p.Low, p.Close, p.Volume)).ToList(),
                kvp.Value.Prediction.Select(p => new PredictionPoint(p.Time, p.Close)).ToList()
            )
        );
    }

    private sealed record PriceHistoryDto(
        string Symbol,
        string Period,
        List<PricePointDto> Prices,
        List<PredictionPointDto> Prediction);

    private sealed record PricePointDto(
        long Time,
        double? Open,
        double? High,
        double? Low,
        double? Close,
        double? Volume);

    private sealed record PredictionPointDto(long Time, double Close);

    private sealed record BatchPriceHistoryDto(
        [property: System.Text.Json.Serialization.JsonPropertyName("results")]
        Dictionary<string, PriceHistoryDto> Results);
}
