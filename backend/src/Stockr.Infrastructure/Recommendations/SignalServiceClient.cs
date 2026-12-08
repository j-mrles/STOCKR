using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Recommendations.Dtos;

namespace Stockr.Infrastructure.Recommendations;

public sealed class SignalServiceClient : ISignalServiceClient
{
    private readonly HttpClient _httpClient;

    public SignalServiceClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));

        var baseUrl = configuration.GetNonEmpty("SignalService:BaseUrl")
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000";

        _httpClient.BaseAddress = new Uri(baseUrl);
    }

    public async Task<SignalResponse> ComputeSignalsAsync(IReadOnlyList<string> symbols, CancellationToken ct = default)
    {
        var response = await _httpClient.PostAsJsonAsync("/signals/compute", new { symbols }, ct);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<SignalResponse>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
            ct);

        return result ?? throw new InvalidOperationException("Signal service returned null response.");
    }
}
