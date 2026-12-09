using Microsoft.AspNetCore.Mvc;
using Moq;
using Stockr.Api.Controllers;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;
using Stockr.Application.Stocks.Abstractions;
using Stockr.Application.Watchlist.Abstractions;

namespace Stockr.Tests.Api;

public class AgentControllerTests
{
    private readonly Mock<ITradingAgentService> _agentMock;
    private readonly Mock<ITradingGuardrails> _guardrailsMock;
    private readonly Mock<IRobinhoodService> _robinhoodMock;
    private readonly Mock<ICurrentUserService> _currentUserMock;
    private readonly Mock<IStockPriceService> _priceMock;
    private readonly Mock<IWatchlistRepository> _watchlistMock;
    private readonly AgentController _controller;

    public AgentControllerTests()
    {
        _agentMock = new Mock<ITradingAgentService>();
        _guardrailsMock = new Mock<ITradingGuardrails>();
        _robinhoodMock = new Mock<IRobinhoodService>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _currentUserMock.Setup(c => c.GetUserId()).Returns("42");
        _priceMock = new Mock<IStockPriceService>();
        _watchlistMock = new Mock<IWatchlistRepository>();
        _watchlistMock
            .Setup(w => w.GetSymbolsAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "AAPL" });
        _controller = new AgentController(_agentMock.Object, _guardrailsMock.Object, _robinhoodMock.Object,
            _currentUserMock.Object, _priceMock.Object, _watchlistMock.Object);
    }

    [Fact]
    public async Task Chat_ValidMessage_ReturnsOk()
    {
        var response = new AgentResponse("AAPL looks bullish", null);
        _agentMock
            .Setup(a => a.ChatAsync("analyze AAPL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        var result = await _controller.Chat(new ChatRequest("analyze AAPL"), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var agentResponse = Assert.IsType<AgentResponse>(okResult.Value);
        Assert.Equal("AAPL looks bullish", agentResponse.Message);
    }

    [Fact]
    public async Task Chat_EmptyMessage_ReturnsBadRequest()
    {
        var result = await _controller.Chat(new ChatRequest(""), CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Chat_WhitespaceMessage_ReturnsBadRequest()
    {
        var result = await _controller.Chat(new ChatRequest("   "), CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Chat_ServiceThrows_ReturnsOkWithErrorMessage()
    {
        _agentMock
            .Setup(a => a.ChatAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("AI down"));

        var result = await _controller.Chat(new ChatRequest("hello"), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<AgentResponse>(okResult.Value);
        Assert.Contains("error", response.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetSuggestions_ReturnsList()
    {
        var suggestions = new List<TradeSuggestion>
        {
            new("AAPL", "buy", "Strong momentum", 250)
        };
        _agentMock
            .Setup(a => a.GetSuggestionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(suggestions);

        var result = await _controller.GetSuggestions(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var data = Assert.IsType<List<TradeSuggestion>>(okResult.Value);
        Assert.Single(data);
    }

    [Fact]
    public async Task GetSuggestions_ServiceThrows_ReturnsEmptyList()
    {
        _agentMock
            .Setup(a => a.GetSuggestionsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("fail"));

        var result = await _controller.GetSuggestions(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var data = Assert.IsType<List<TradeSuggestion>>(okResult.Value);
        Assert.Empty(data);
    }

    [Fact]
    public async Task ExecuteTrade_InvalidSymbol_ReturnsBadRequest()
    {
        var request = new TradeExecutionRequest("", "buy", 10, "market", null);

        var result = await _controller.ExecuteTrade(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ExecuteTrade_ZeroQuantity_ReturnsBadRequest()
    {
        var request = new TradeExecutionRequest("AAPL", "buy", 0, "market", null);

        var result = await _controller.ExecuteTrade(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ExecuteTrade_GuardrailRejects_ReturnsBadRequest()
    {
        _robinhoodMock
            .Setup(r => r.GetPositionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Empty<RobinhoodPositionDto>());

        _guardrailsMock
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(),
                It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuardrailResult(false, "Exceeds daily limit"));

        var request = new TradeExecutionRequest("AAPL", "buy", 10, "market", 150.0);

        var result = await _controller.ExecuteTrade(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ExecuteTrade_ValidTrade_ReturnsOk()
    {
        _robinhoodMock
            .Setup(r => r.GetPositionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Empty<RobinhoodPositionDto>());

        _guardrailsMock
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(),
                It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuardrailResult(true, null));

        _guardrailsMock
            .Setup(g => g.RecordTradeAsync(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var request = new TradeExecutionRequest("AAPL", "buy", 5, "market", 50.0);

        var result = await _controller.ExecuteTrade(request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task ExecuteTrade_UsesCurrentUserIdForValidationAndRecording()
    {
        _robinhoodMock
            .Setup(r => r.GetPositionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Empty<RobinhoodPositionDto>());
        _guardrailsMock
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(),
                It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuardrailResult(true, null));
        _guardrailsMock
            .Setup(g => g.RecordTradeAsync(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _controller.ExecuteTrade(new TradeExecutionRequest("AAPL", "buy", 5, "limit", 50.0), CancellationToken.None);

        _guardrailsMock.Verify(g => g.ValidateTradeAsync("42", "AAPL", 250.0, It.IsAny<List<string>>(), It.IsAny<CancellationToken>()), Times.Once);
        _guardrailsMock.Verify(g => g.RecordTradeAsync("42", 250.0, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteTrade_AnonymousUser_ReturnsUnauthorized()
    {
        _currentUserMock.Setup(c => c.GetUserId()).Returns("0");

        var result = await _controller.ExecuteTrade(new TradeExecutionRequest("AAPL", "buy", 5, "limit", 50.0), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
        _guardrailsMock.Verify(g => g.RecordTradeAsync(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteTrade_RecordRejectedByDailyCap_ReturnsBadRequest()
    {
        _robinhoodMock
            .Setup(r => r.GetPositionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Empty<RobinhoodPositionDto>());
        _guardrailsMock
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(),
                It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuardrailResult(true, null));
        _guardrailsMock
            .Setup(g => g.RecordTradeAsync(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _controller.ExecuteTrade(new TradeExecutionRequest("AAPL", "buy", 5, "limit", 50.0), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    private void AllowAllGuardrails()
    {
        _guardrailsMock
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(),
                It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuardrailResult(true, null));
        _guardrailsMock
            .Setup(g => g.RecordTradeAsync(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    [Fact]
    public async Task ExecuteTrade_MarketOrder_UsesLiveQuoteForAmount()
    {
        AllowAllGuardrails();
        _priceMock
            .Setup(p => p.GetQuoteAsync("AAPL", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StockPriceDto("AAPL", 200.0, 0, 0, 0, 0, 0, 0));

        var result = await _controller.ExecuteTrade(new TradeExecutionRequest("aapl", "buy", 2, "market", null), CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        _guardrailsMock.Verify(g => g.ValidateTradeAsync("42", "AAPL", 400.0, It.IsAny<List<string>>(), It.IsAny<CancellationToken>()), Times.Once);
        _guardrailsMock.Verify(g => g.RecordTradeAsync("42", 400.0, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteTrade_MarketOrder_NoQuote_ReturnsBadRequestWithoutRecording()
    {
        AllowAllGuardrails();
        _priceMock
            .Setup(p => p.GetQuoteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StockPriceDto?)null);

        var result = await _controller.ExecuteTrade(new TradeExecutionRequest("AAPL", "buy", 2, "market", null), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        _guardrailsMock.Verify(g => g.RecordTradeAsync(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteTrade_Buy_ChecksAgainstUsersOwnWatchlistOnly()
    {
        AllowAllGuardrails();

        await _controller.ExecuteTrade(new TradeExecutionRequest("AAPL", "buy", 1, "limit", 10.0), CancellationToken.None);

        _guardrailsMock.Verify(g => g.ValidateTradeAsync("42", "AAPL", 10.0,
            It.Is<List<string>>(l => l.Count == 1 && l[0] == "AAPL"), It.IsAny<CancellationToken>()), Times.Once);
        _robinhoodMock.Verify(r => r.GetPositionsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteTrade_Sell_AlsoAllowsHeldPositions()
    {
        AllowAllGuardrails();
        _robinhoodMock
            .Setup(r => r.GetPositionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new RobinhoodPositionDto("TSLA", 3, 100, 120, 360, 60, 20, 0, 0) });

        await _controller.ExecuteTrade(new TradeExecutionRequest("TSLA", "sell", 1, "limit", 120.0), CancellationToken.None);

        _guardrailsMock.Verify(g => g.ValidateTradeAsync("42", "TSLA", 120.0,
            It.Is<List<string>>(l => l.Contains("TSLA") && l.Contains("AAPL")), It.IsAny<CancellationToken>()), Times.Once);
    }
}
