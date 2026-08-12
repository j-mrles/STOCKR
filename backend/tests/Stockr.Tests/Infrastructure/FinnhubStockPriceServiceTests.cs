using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Moq;
using Moq.Protected;
using Stockr.Infrastructure.Stocks;

namespace Stockr.Tests.Infrastructure;

public class FinnhubStockPriceServiceTests
{
    private static readonly IConfiguration TestConfig = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ApiKeys:MarketStack"] = "test-key"
        })
        .Build();

    private static HttpClient CreateMockHttpClient(HttpStatusCode statusCode, string responseBody)
    {
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = statusCode,
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            });

        return new HttpClient(handlerMock.Object);
    }

    [Fact]
    public async Task GetQuoteAsync_ValidResponse_ReturnsPriceDto()
    {
        var apiResponse = new
        {
            data = new[]
            {
                new { open = 180.0, high = 185.0, low = 178.0, close = 182.5, volume = 1000000.0, symbol = "AAPL", date = "2024-01-01" }
            }
        };

        var client = CreateMockHttpClient(HttpStatusCode.OK, JsonSerializer.Serialize(apiResponse));
        var service = new FinnhubStockPriceService(client, TestConfig);

        var result = await service.GetQuoteAsync("AAPL");

        Assert.NotNull(result);
        Assert.Equal("AAPL", result.Symbol);
        Assert.Equal(182.5, result.CurrentPrice);
        Assert.Equal(180.0, result.OpenPrice);
        Assert.Equal(185.0, result.HighPrice);
        Assert.Equal(178.0, result.LowPrice);
        Assert.Equal(1000000, result.Volume);
    }

    [Fact]
    public async Task GetQuoteAsync_EmptySymbol_ReturnsNull()
    {
        var client = CreateMockHttpClient(HttpStatusCode.OK, "{}");
        var service = new FinnhubStockPriceService(client, TestConfig);

        var result = await service.GetQuoteAsync("");
        Assert.Null(result);
    }

    [Fact]
    public async Task GetQuoteAsync_NullSymbol_ReturnsNull()
    {
        var client = CreateMockHttpClient(HttpStatusCode.OK, "{}");
        var service = new FinnhubStockPriceService(client, TestConfig);

        var result = await service.GetQuoteAsync(null!);
        Assert.Null(result);
    }

    [Fact]
    public async Task GetQuoteAsync_ApiError_ReturnsNull()
    {
        var client = CreateMockHttpClient(HttpStatusCode.InternalServerError, "error");
        var service = new FinnhubStockPriceService(client, TestConfig);

        var result = await service.GetQuoteAsync("AAPL");
        Assert.Null(result);
    }

    [Fact]
    public async Task GetQuoteAsync_EmptyData_ReturnsNull()
    {
        var apiResponse = new { data = Array.Empty<object>() };
        var client = CreateMockHttpClient(HttpStatusCode.OK, JsonSerializer.Serialize(apiResponse));
        var service = new FinnhubStockPriceService(client, TestConfig);

        var result = await service.GetQuoteAsync("INVALID");
        Assert.Null(result);
    }

    [Fact]
    public async Task GetMultipleQuotesAsync_ValidSymbols_ReturnsResults()
    {
        var apiResponse = new
        {
            data = new[]
            {
                new { open = 180.0, high = 185.0, low = 178.0, close = 182.5, volume = 1000000.0, symbol = "AAPL", date = "2024-01-01" }
            }
        };

        var client = CreateMockHttpClient(HttpStatusCode.OK, JsonSerializer.Serialize(apiResponse));
        var service = new FinnhubStockPriceService(client, TestConfig);

        var results = await service.GetMultipleQuotesAsync(new[] { "AAPL", "NVDA" });

        Assert.NotEmpty(results);
    }

    [Fact]
    public async Task GetMultipleQuotesAsync_EmptySymbols_ReturnsEmpty()
    {
        var client = CreateMockHttpClient(HttpStatusCode.OK, "{}");
        var service = new FinnhubStockPriceService(client, TestConfig);

        var results = await service.GetMultipleQuotesAsync(Array.Empty<string>());

        Assert.Empty(results);
    }

    [Fact]
    public async Task GetMultipleQuotesAsync_NullSymbols_ReturnsEmpty()
    {
        var client = CreateMockHttpClient(HttpStatusCode.OK, "{}");
        var service = new FinnhubStockPriceService(client, TestConfig);

        var results = await service.GetMultipleQuotesAsync(null!);

        Assert.Empty(results);
    }

    [Fact]
    public void Constructor_NullHttpClient_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new FinnhubStockPriceService(null!, TestConfig));
    }

    [Fact]
    public void Constructor_MissingApiKey_ThrowsInvalidOperationException()
    {
        var emptyConfig = new ConfigurationBuilder().Build();
        var client = CreateMockHttpClient(HttpStatusCode.OK, "{}");

        Assert.Throws<InvalidOperationException>(() => new FinnhubStockPriceService(client, emptyConfig));
    }
}
