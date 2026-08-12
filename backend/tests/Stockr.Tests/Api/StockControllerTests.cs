using Microsoft.AspNetCore.Mvc;
using Moq;
using Stockr.Api.Controllers;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Tests.Api;

public class StockControllerTests
{
    private readonly Mock<IStockPriceService> _serviceMock;
    private readonly StockController _controller;

    public StockControllerTests()
    {
        _serviceMock = new Mock<IStockPriceService>();
        _controller = new StockController(_serviceMock.Object);
    }

    [Fact]
    public async Task GetQuote_ValidSymbol_ReturnsOk()
    {
        var dto = new StockPriceDto("AAPL", 182.5, 180, 185, 178, 181, 1000000, 1700000000);
        _serviceMock
            .Setup(s => s.GetQuoteAsync("AAPL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var result = await _controller.GetQuote("AAPL", CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var quote = Assert.IsType<StockPriceDto>(okResult.Value);
        Assert.Equal("AAPL", quote.Symbol);
        Assert.Equal(182.5, quote.CurrentPrice);
    }

    [Fact]
    public async Task GetQuote_UnknownSymbol_ReturnsNotFound()
    {
        _serviceMock
            .Setup(s => s.GetQuoteAsync("FAKE", It.IsAny<CancellationToken>()))
            .ReturnsAsync((StockPriceDto?)null);

        var result = await _controller.GetQuote("FAKE", CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetQuote_EmptySymbol_ReturnsBadRequest()
    {
        var result = await _controller.GetQuote("", CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetQuote_WhitespaceSymbol_ReturnsBadRequest()
    {
        var result = await _controller.GetQuote("   ", CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetMultipleQuotes_ValidSymbols_ReturnsOk()
    {
        var quotes = new List<StockPriceDto>
        {
            new("AAPL", 182.5, 180, 185, 178, 181, 1000000, 1700000000),
            new("NVDA", 478.9, 470, 480, 468, 475, 2000000, 1700000000)
        };
        _serviceMock
            .Setup(s => s.GetMultipleQuotesAsync(It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(quotes);

        var result = await _controller.GetMultipleQuotes("AAPL,NVDA", CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var data = Assert.IsAssignableFrom<IEnumerable<StockPriceDto>>(okResult.Value);
        Assert.Equal(2, data.Count());
    }

    [Fact]
    public async Task GetMultipleQuotes_EmptySymbols_ReturnsBadRequest()
    {
        var result = await _controller.GetMultipleQuotes("", CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetMultipleQuotes_NullSymbols_ReturnsBadRequest()
    {
        var result = await _controller.GetMultipleQuotes(null!, CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }
}
