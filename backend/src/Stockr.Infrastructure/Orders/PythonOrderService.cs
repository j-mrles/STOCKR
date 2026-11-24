using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Stockr.Application.Orders.Abstractions;

namespace Stockr.Infrastructure.Orders;

public sealed class PythonOrderService : IPythonOrderService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<PythonOrderService> _logger;

    public PythonOrderService(HttpClient httpClient, IConfiguration configuration, ILogger<PythonOrderService> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        var baseUrl = configuration["SignalService:BaseUrl"]
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000";

        _httpClient.BaseAddress = new Uri(baseUrl);
    }

    public async Task<OrderExecutionResult> ExecuteOrderAsync(
        string symbol,
        decimal quantity,
        int userId,
        CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "/orders/execute",
                new { symbol, quantity, user_id = userId },
                ct);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await TryReadErrorBodyAsync(response, ct);
                var isTradabilityFailure = (int)response.StatusCode == 400;

                _logger.LogWarning(
                    "Order execution failed for {Symbol}: HTTP {StatusCode} — {Error}",
                    symbol, (int)response.StatusCode, errorBody);

                return new OrderExecutionResult(
                    Success: false,
                    OrderId: null,
                    ErrorMessage: errorBody ?? "Unknown error",
                    IsTradabilityFailure: isTradabilityFailure);
            }

            var result = await response.Content.ReadFromJsonAsync<PythonOrderResponse>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                ct);

            if (result is null)
            {
                _logger.LogError("Order service returned null response for {Symbol}", symbol);
                return new OrderExecutionResult(
                    Success: false,
                    OrderId: null,
                    ErrorMessage: "Order service returned null response",
                    IsTradabilityFailure: false);
            }

            return new OrderExecutionResult(
                Success: true,
                OrderId: result.OrderId,
                ErrorMessage: null,
                IsTradabilityFailure: false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception calling order service for {Symbol}", symbol);
            return new OrderExecutionResult(
                Success: false,
                OrderId: null,
                ErrorMessage: ex.Message,
                IsTradabilityFailure: false);
        }
    }

    private static async Task<string?> TryReadErrorBodyAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var errorDto = await response.Content.ReadFromJsonAsync<PythonErrorBody>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                ct);
            return errorDto?.Detail;
        }
        catch
        {
            return null;
        }
    }

    private record PythonOrderResponse(
        [property: System.Text.Json.Serialization.JsonPropertyName("order_id")] string? OrderId,
        string? Status,
        string? Symbol,
        float? Quantity,
        [property: System.Text.Json.Serialization.JsonPropertyName("created_at")] string? CreatedAt);

    private record PythonErrorBody(string? Detail);
}
