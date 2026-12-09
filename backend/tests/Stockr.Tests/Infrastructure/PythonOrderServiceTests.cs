using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Stockr.Domain.Robinhood;
using Stockr.Infrastructure.Data;
using Stockr.Infrastructure.Orders;

namespace Stockr.Tests.Infrastructure;

/// <summary>
/// PythonOrderService must forward the order side and the requesting user's own
/// Robinhood token to the stateless sidecar, and refuse to call it without a token.
/// </summary>
public class PythonOrderServiceTests
{
    private sealed class CapturingHandler : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = new();
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string ResponseBody { get; set; } =
            """{"order_id":"ord-1","status":"queued","symbol":"AAPL","quantity":1,"created_at":"2026-01-01T00:00:00Z"}""";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            Calls.Add((request, body));
            return new HttpResponseMessage(Status)
            {
                Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json")
            };
        }
    }

    private readonly CapturingHandler _handler = new();
    private readonly StockrDbContext _db = new(new DbContextOptionsBuilder<StockrDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private PythonOrderService CreateService()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SignalService:BaseUrl"] = "http://sidecar.test" })
            .Build();
        return new PythonOrderService(new HttpClient(_handler), config, Mock.Of<ILogger<PythonOrderService>>(), _db);
    }

    private async Task SeedTokenAsync(string userId, string token, DateTime? expiresAt = null)
    {
        _db.RobinhoodTokens.Add(new RobinhoodToken
        {
            UserId = userId,
            AccessToken = token,
            RefreshToken = "refresh",
            ExpiresAt = expiresAt ?? DateTime.UtcNow.AddHours(1)
        });
        await _db.SaveChangesAsync();
    }

    [Theory]
    [InlineData("sell")]
    [InlineData("buy")]
    public async Task Execute_SendsSideAndUsersBearerToken(string side)
    {
        await SeedTokenAsync("1", "token-user-1");
        await SeedTokenAsync("2", "token-user-2");

        var result = await CreateService().ExecuteOrderAsync("AAPL", side, 2m, 1, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("ord-1", result.OrderId);
        var (request, body) = Assert.Single(_handler.Calls);
        Assert.Equal("/orders/execute", request.RequestUri!.AbsolutePath);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal("token-user-1", request.Headers.Authorization?.Parameter);

        using var json = JsonDocument.Parse(body);
        Assert.Equal(side, json.RootElement.GetProperty("side").GetString());
        Assert.Equal("AAPL", json.RootElement.GetProperty("symbol").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("user_id").GetInt32());
    }

    [Fact]
    public async Task Execute_NoTokenForUser_FailsWithoutCallingSidecar()
    {
        await SeedTokenAsync("2", "someone-elses-token");

        var result = await CreateService().ExecuteOrderAsync("AAPL", "buy", 1m, 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(PythonOrderService.NotConnectedMessage, result.ErrorMessage);
        Assert.Empty(_handler.Calls);
    }

    [Fact]
    public async Task Execute_ExpiredToken_FailsWithoutCallingSidecar()
    {
        await SeedTokenAsync("1", "stale", DateTime.UtcNow.AddMinutes(-1));

        var result = await CreateService().ExecuteOrderAsync("AAPL", "sell", 1m, 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Empty(_handler.Calls);
    }

    [Theory]
    [InlineData("hold")]
    [InlineData("Buy")]
    [InlineData("")]
    public async Task Execute_NonExecutableSide_FailsWithoutCallingSidecar(string side)
    {
        await SeedTokenAsync("1", "token-user-1");

        var result = await CreateService().ExecuteOrderAsync("AAPL", side, 1m, 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Empty(_handler.Calls);
    }

    [Fact]
    public async Task Execute_InsufficientShares_IsTradabilityFailure()
    {
        await SeedTokenAsync("1", "token-user-1");
        _handler.Status = HttpStatusCode.BadRequest;
        _handler.ResponseBody = """{"detail":"insufficient shares of AAPL to sell: holding 1, requested 3"}""";

        var result = await CreateService().ExecuteOrderAsync("AAPL", "sell", 3m, 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.True(result.IsTradabilityFailure);
        Assert.Contains("insufficient shares", result.ErrorMessage);
    }
}
