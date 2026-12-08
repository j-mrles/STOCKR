using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Infrastructure.Stocks;

public class FinnhubStockPriceService : IStockPriceService
{
    private readonly HttpClient _httpClient;
    private readonly string _marketStackApiKey;
    private const string MarketStackBaseUrl = "http://api.marketstack.com/v1";

    public FinnhubStockPriceService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _marketStackApiKey = configuration.GetNonEmpty("ApiKeys:MarketStack")
            ?? Environment.GetEnvironmentVariable("MARKETSTACK_KEY")
            ?? throw new InvalidOperationException("MarketStack API key is not configured.");
    }

    public async Task<StockPriceDto?> GetQuoteAsync(string symbol, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            return null;

        try
        {
            return await GetPriceFromMarketStack(symbol.ToUpper(), cancellationToken);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<StockPriceDto?> GetPriceFromMarketStack(string symbol, CancellationToken cancellationToken)
    {
        try
        {
            // Latest two sessions in one request: [0] = latest, [1] = previous close.
            var url = $"{MarketStackBaseUrl}/eod?access_key={_marketStackApiKey}&symbols={symbol}&limit=2";
            var response = await _httpClient.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var apiResponse = JsonSerializer.Deserialize<MarketStackApiResponse>(json);

            if (apiResponse?.Data is null || apiResponse.Data.Count == 0)
                return null;

            var stock = apiResponse.Data[0];
            var previousClose = apiResponse.Data.Count > 1 ? apiResponse.Data[1].Close : null;

            return new StockPriceDto(
                Symbol: symbol,
                CurrentPrice: stock.Close ?? 0,
                OpenPrice: stock.Open ?? stock.Close ?? 0,
                HighPrice: stock.High ?? stock.Close ?? 0,
                LowPrice: stock.Low ?? stock.Close ?? 0,
                PreviousClose: previousClose ?? stock.Close ?? 0,
                Volume: stock.Volume.HasValue ? (long)stock.Volume.Value : 0,
                Timestamp: DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            );
        }
        catch
        {
            return null;
        }
    }

    public async Task<IEnumerable<StockPriceDto>> GetMultipleQuotesAsync(
        IEnumerable<string> symbols,
        CancellationToken cancellationToken = default)
    {
        if (symbols is null || !symbols.Any())
            return Enumerable.Empty<StockPriceDto>();

        var tasks = symbols.Select(symbol => GetQuoteAsync(symbol, cancellationToken));
        var results = await Task.WhenAll(tasks);

        return results.Where(dto => dto is not null)!;
    }

    private record MarketStackApiResponse(
        [property: JsonPropertyName("data")] List<MarketStackEodData>? Data
    );

    private record MarketStackEodData(
        [property: JsonPropertyName("open")] double? Open,
        [property: JsonPropertyName("high")] double? High,
        [property: JsonPropertyName("low")] double? Low,
        [property: JsonPropertyName("close")] double? Close,
        [property: JsonPropertyName("volume")] double? Volume,
        [property: JsonPropertyName("symbol")] string? Symbol,
        [property: JsonPropertyName("date")] string? Date
    );
}
