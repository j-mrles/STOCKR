using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;

namespace Stockr.Infrastructure.Robinhood;

public class RobinhoodMcpClient : IRobinhoodService
{
    private readonly HttpClient _httpClient;
    private readonly string _mcpUrl;
    private readonly IRobinhoodOAuthService _oauthService;
    private readonly string? _fallbackToken;
    private string? _sessionId;
    private int _requestId;

    public RobinhoodMcpClient(HttpClient httpClient, IRobinhoodOAuthService oauthService, IConfiguration configuration)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _oauthService = oauthService ?? throw new ArgumentNullException(nameof(oauthService));
        _mcpUrl = "https://agent.robinhood.com/mcp/trading";
        // A single env-configured token would let any user without their own Robinhood
        // connection act on that one account, so the fallback is limited to Development.
        var environment = configuration["ASPNETCORE_ENVIRONMENT"]
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        _fallbackToken = string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase)
            ? configuration.GetNonEmpty("Robinhood:Token") ?? Environment.GetEnvironmentVariable("ROBINHOOD_TOKEN")
            : null;
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        var dbToken = await _oauthService.GetValidTokenAsync(cancellationToken);
        if (dbToken is not null) return dbToken;
        if (_fallbackToken is not null) return _fallbackToken;
        throw new InvalidOperationException("Robinhood account is not connected. Connect Robinhood in Settings.");
    }

    private async Task EnsureSessionAsync(CancellationToken cancellationToken)
    {
        if (_sessionId is not null) return;

        var token = await GetTokenAsync(cancellationToken);
        var initRequest = new
        {
            jsonrpc = "2.0",
            id = Interlocked.Increment(ref _requestId),
            method = "initialize",
            @params = new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { },
                clientInfo = new { name = "STOCKR", version = "1.0.0" }
            }
        };

        var response = await SendRawAsync(initRequest, sessionId: null, token, cancellationToken);
        _sessionId = response.Headers.TryGetValues("Mcp-Session-Id", out var values)
            ? values.FirstOrDefault()
            : null;
    }

    private async Task<JsonElement?> CallToolAsync(string toolName, object? arguments, CancellationToken cancellationToken)
    {
        await EnsureSessionAsync(cancellationToken);

        var request = new
        {
            jsonrpc = "2.0",
            id = Interlocked.Increment(ref _requestId),
            method = "tools/call",
            @params = new
            {
                name = toolName,
                arguments = arguments ?? new { }
            }
        };

        var token = await GetTokenAsync(cancellationToken);
        var response = await SendRawAsync(request, _sessionId, token, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        // Handle SSE responses
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
        {
            var lines = body.Split('\n');
            foreach (var line in lines)
            {
                if (line.StartsWith("data: "))
                {
                    body = line[6..];
                    break;
                }
            }
        }

        var json = JsonSerializer.Deserialize<JsonElement>(body);

        // Check for session expiry (HTTP 404 means re-init needed)
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _sessionId = null;
            return await CallToolAsync(toolName, arguments, cancellationToken);
        }

        // Navigate: result.content[0].text → parse as JSON
        if (json.TryGetProperty("result", out var result) &&
            result.TryGetProperty("content", out var content) &&
            content.GetArrayLength() > 0)
        {
            var text = content[0].GetProperty("text").GetString();
            if (text is not null)
                return JsonSerializer.Deserialize<JsonElement>(text);
        }

        return null;
    }

    private async Task<HttpResponseMessage> SendRawAsync(object payload, string? sessionId, string token, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(payload);
        var request = new HttpRequestMessage(HttpMethod.Post, _mcpUrl)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (sessionId is not null)
            request.Headers.Add("Mcp-Session-Id", sessionId);

        var response = await _httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
            response.EnsureSuccessStatusCode();

        return response;
    }

    public async Task<RobinhoodPortfolioDto?> GetPortfolioAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await CallToolAsync("get_portfolio", null, cancellationToken);
            if (data is null) return null;

            var json = data.Value;
            return new RobinhoodPortfolioDto(
                TotalValue: GetDouble(json, "equity") ?? GetDouble(json, "total_equity") ?? 0,
                BuyingPower: GetDouble(json, "buying_power") ?? 0,
                DayChange: GetDouble(json, "equity_change") ?? 0,
                DayChangePercent: GetDouble(json, "equity_change_pct") ?? 0
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching portfolio: {ex.Message}");
            return null;
        }
    }

    public async Task<IEnumerable<RobinhoodPositionDto>> GetPositionsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await CallToolAsync("get_equity_positions", null, cancellationToken);
            if (data is null) return Enumerable.Empty<RobinhoodPositionDto>();

            var positions = new List<RobinhoodPositionDto>();
            var json = data.Value;

            // The response may be an array or an object with a results array
            var items = json.ValueKind == JsonValueKind.Array
                ? json.EnumerateArray()
                : json.TryGetProperty("results", out var results)
                    ? results.EnumerateArray()
                    : Enumerable.Empty<JsonElement>();

            foreach (var item in items)
            {
                var quantity = GetDouble(item, "quantity") ?? 0;
                if (quantity <= 0) continue;

                var avgCost = GetDouble(item, "average_buy_price") ?? GetDouble(item, "average_cost") ?? 0;
                var currentPrice = GetDouble(item, "current_price") ?? GetDouble(item, "last_trade_price") ?? 0;
                var totalValue = quantity * currentPrice;
                var totalCost = quantity * avgCost;
                var pnl = totalValue - totalCost;
                var pnlPercent = totalCost > 0 ? (pnl / totalCost) * 100 : 0;

                positions.Add(new RobinhoodPositionDto(
                    Symbol: item.TryGetProperty("symbol", out var sym) ? sym.GetString() ?? "" : "",
                    Quantity: quantity,
                    AverageCost: avgCost,
                    CurrentPrice: currentPrice,
                    TotalValue: totalValue,
                    PnL: pnl,
                    PnLPercent: pnlPercent,
                    DayChange: GetDouble(item, "intraday_pl") ?? 0,
                    DayChangePercent: GetDouble(item, "intraday_plpct") ?? 0
                ));
            }

            return positions;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching positions: {ex.Message}");
            return Enumerable.Empty<RobinhoodPositionDto>();
        }
    }

    public async Task<IEnumerable<RobinhoodOrderDto>> GetOrdersAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await CallToolAsync("get_equity_orders", null, cancellationToken);
            if (data is null) return Enumerable.Empty<RobinhoodOrderDto>();

            var orders = new List<RobinhoodOrderDto>();
            var json = data.Value;

            var items = json.ValueKind == JsonValueKind.Array
                ? json.EnumerateArray()
                : json.TryGetProperty("results", out var results)
                    ? results.EnumerateArray()
                    : Enumerable.Empty<JsonElement>();

            foreach (var item in items)
            {
                orders.Add(new RobinhoodOrderDto(
                    Id: item.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                    Symbol: item.TryGetProperty("symbol", out var sym) ? sym.GetString() ?? "" : "",
                    Side: item.TryGetProperty("side", out var side) ? side.GetString() ?? "" : "",
                    Quantity: GetDouble(item, "quantity") ?? 0,
                    Type: item.TryGetProperty("type", out var type) ? type.GetString() ?? "" : "",
                    Price: GetDouble(item, "price") ?? GetDouble(item, "average_price"),
                    Status: item.TryGetProperty("state", out var state) ? state.GetString() ?? "" : "",
                    CreatedAt: item.TryGetProperty("created_at", out var created) ? created.GetString() ?? "" : ""
                ));
            }

            return orders;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching orders: {ex.Message}");
            return Enumerable.Empty<RobinhoodOrderDto>();
        }
    }

    public async Task<IEnumerable<RobinhoodTradeDto>> GetTradeHistoryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await CallToolAsync("get_pnl_trade_history", null, cancellationToken);
            if (data is null) return Enumerable.Empty<RobinhoodTradeDto>();

            var trades = new List<RobinhoodTradeDto>();
            var json = data.Value;

            var items = json.ValueKind == JsonValueKind.Array
                ? json.EnumerateArray()
                : json.TryGetProperty("results", out var results)
                    ? results.EnumerateArray()
                    : Enumerable.Empty<JsonElement>();

            foreach (var item in items)
            {
                var quantity = GetDouble(item, "quantity") ?? 0;
                var price = GetDouble(item, "price") ?? GetDouble(item, "average_price") ?? 0;

                trades.Add(new RobinhoodTradeDto(
                    Symbol: item.TryGetProperty("symbol", out var sym) ? sym.GetString() ?? "" : "",
                    Side: item.TryGetProperty("side", out var side) ? side.GetString() ?? "" : "",
                    Quantity: quantity,
                    Price: price,
                    Total: quantity * price,
                    Date: item.TryGetProperty("updated_at", out var date)
                        ? date.GetString() ?? ""
                        : item.TryGetProperty("created_at", out var created)
                            ? created.GetString() ?? ""
                            : ""
                ));
            }

            return trades;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching trade history: {ex.Message}");
            return Enumerable.Empty<RobinhoodTradeDto>();
        }
    }

    private static double? GetDouble(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number) return value.GetDouble();
        if (value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), out var parsed))
            return parsed;
        return null;
    }
}
