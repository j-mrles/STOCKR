using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Stockr.Application.Orders.Abstractions;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Orders;

public sealed class PythonOrderService : IPythonOrderService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<PythonOrderService> _logger;
    private readonly StockrDbContext _dbContext;

    public const string NotConnectedMessage =
        "Robinhood account is not connected or the session has expired. Reconnect Robinhood in Settings.";

    public PythonOrderService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<PythonOrderService> logger,
        StockrDbContext dbContext)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));

        var baseUrl = configuration.GetNonEmpty("SignalService:BaseUrl")
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000";

        _httpClient.BaseAddress = new Uri(baseUrl);
    }

    public async Task<OrderExecutionResult> ExecuteOrderAsync(
        string symbol,
        string side,
        decimal quantity,
        int userId,
        CancellationToken ct)
    {
        if (!OrderSides.IsExecutable(side))
        {
            return new OrderExecutionResult(
                Success: false,
                OrderId: null,
                ErrorMessage: $"Unsupported order side '{side}'. Only buy or sell can be executed.",
                IsTradabilityFailure: true);
        }

        try
        {
            // The sidecar is stateless: every order runs under the requesting user's own
            // Robinhood token, looked up from robinhood_tokens (UserId is the numeric id as a string).
            var userKey = userId.ToString();
            var accessToken = await _dbContext.RobinhoodTokens
                .AsNoTracking()
                .Where(t => t.UserId == userKey && t.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(t => t.UpdatedAt)
                .Select(t => t.AccessToken)
                .FirstOrDefaultAsync(ct);

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                _logger.LogWarning("No valid Robinhood token for user {UserId}; refusing to place order", userId);
                return new OrderExecutionResult(
                    Success: false,
                    OrderId: null,
                    ErrorMessage: NotConnectedMessage,
                    IsTradabilityFailure: false);
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, "/orders/execute")
            {
                Content = JsonContent.Create(new { symbol, side, quantity, user_id = userId })
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            var response = await _httpClient.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await TryReadErrorBodyAsync(response, ct);
                var statusCode = (int)response.StatusCode;

                // HTTP 400 from Python covers preflight failures: unknown instrument, non-tradable
                // instrument, and (for sells) not holding enough shares. Distinguish them by message
                // content for accurate audit logs.
                var isTradabilityFailure = statusCode == 400
                    && errorBody != null
                    && (errorBody.Contains("not currently tradable", StringComparison.OrdinalIgnoreCase)
                        || errorBody.Contains("instrument not found", StringComparison.OrdinalIgnoreCase)
                        || errorBody.Contains("insufficient shares", StringComparison.OrdinalIgnoreCase));

                // HTTP 502 from Python means Robinhood explicitly rejected or failed to process the order.
                var isBrokerageRejection = statusCode == 502;

                _logger.LogWarning(
                    "Order execution failed for {Symbol}: HTTP {StatusCode} — {Error}",
                    symbol, statusCode, errorBody);

                return new OrderExecutionResult(
                    Success: false,
                    OrderId: null,
                    ErrorMessage: errorBody ?? "Unknown error",
                    IsTradabilityFailure: isTradabilityFailure,
                    IsBrokerageRejection: isBrokerageRejection);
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
