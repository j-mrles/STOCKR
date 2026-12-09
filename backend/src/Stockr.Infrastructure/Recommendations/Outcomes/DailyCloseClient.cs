using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Recommendations.Outcomes;

namespace Stockr.Infrastructure.Recommendations.Outcomes;

/// <summary>Calls the sidecar's GET /prices/daily (max 50 symbols per request).</summary>
public sealed class DailyCloseClient : IDailyCloseClient
{
    private const int MaxSymbolsPerRequest = 50;
    private readonly HttpClient _httpClient;

    public DailyCloseClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        var baseUrl = configuration.GetNonEmpty("SignalService:BaseUrl")
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000";
        _httpClient.BaseAddress = new Uri(baseUrl);
        _httpClient.Timeout = TimeSpan.FromSeconds(60);
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<DailyClose>>> GetDailyClosesAsync(
        IReadOnlyCollection<string> symbols, DateOnly start, CancellationToken ct = default)
    {
        var result = new Dictionary<string, IReadOnlyList<DailyClose>>(StringComparer.OrdinalIgnoreCase);
        var distinct = symbols.Select(s => s.Trim().ToUpperInvariant()).Where(s => s.Length > 0).Distinct().ToList();

        foreach (var chunk in distinct.Chunk(MaxSymbolsPerRequest))
        {
            var url = $"/prices/daily?symbols={Uri.EscapeDataString(string.Join(",", chunk))}" +
                      $"&start={start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
            var response = await _httpClient.GetFromJsonAsync<DailyClosesResponse>(url, ct)
                ?? throw new InvalidOperationException("Sidecar returned an empty daily closes response.");

            foreach (var (symbol, rows) in response.Closes)
            {
                result[symbol] = rows
                    .Where(r => DateOnly.TryParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    .Select(r => new DailyClose(DateOnly.ParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture), r.Close))
                    .ToList();
            }
        }

        return result;
    }

    private sealed record DailyClosesResponse(
        [property: JsonPropertyName("start")] string Start,
        [property: JsonPropertyName("closes")] Dictionary<string, List<DailyCloseRow>> Closes);

    private sealed record DailyCloseRow(
        [property: JsonPropertyName("date")] string Date,
        [property: JsonPropertyName("close")] double Close);
}
