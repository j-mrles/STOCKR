using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Stockr.Api.Controllers;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;
using Stockr.Infrastructure.Data;

namespace Stockr.Tests.Api;

public class AgentControllerTests : IDisposable
{
    private readonly Mock<ITradingAgentService> _agentMock;
    private readonly Mock<ITradingGuardrails> _guardrailsMock;
    private readonly Mock<IRobinhoodService> _robinhoodMock;
    private readonly Mock<ICurrentUserService> _currentUserMock;
    private readonly StockrDbContext _dbContext;
    private readonly AgentController _controller;

    public AgentControllerTests()
    {
        _agentMock = new Mock<ITradingAgentService>();
        _guardrailsMock = new Mock<ITradingGuardrails>();
        _robinhoodMock = new Mock<IRobinhoodService>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _currentUserMock.Setup(u => u.GetUserId()).Returns("testuser1");

        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _dbContext = new StockrDbContext(options);

        _controller = new AgentController(
            _agentMock.Object,
            _guardrailsMock.Object,
            _robinhoodMock.Object,
            _dbContext,
            _currentUserMock.Object,
            NullLogger<AgentController>.Instance);
    }

    public void Dispose() => _dbContext.Dispose();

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
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<double>(),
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
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<double>(),
                It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuardrailResult(true, null));

        _guardrailsMock
            .Setup(g => g.RecordTradeAsync(It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var request = new TradeExecutionRequest("AAPL", "buy", 5, "market", 50.0);

        var result = await _controller.ExecuteTrade(request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task ExecuteTrade_ValidTrade_CreatesPendingRecommendationInDb()
    {
        _robinhoodMock
            .Setup(r => r.GetPositionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Empty<RobinhoodPositionDto>());

        _guardrailsMock
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<double>(),
                It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuardrailResult(true, null));

        _guardrailsMock
            .Setup(g => g.RecordTradeAsync(It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var request = new TradeExecutionRequest("AAPL", "buy", 5, "market", 50.0);

        var result = await _controller.ExecuteTrade(request, CancellationToken.None);

        // Verify OK response with pending status and recommendationId
        var okResult = Assert.IsType<OkObjectResult>(result);
        var json = System.Text.Json.JsonSerializer.Serialize(okResult.Value);
        var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal("pending", doc.RootElement.GetProperty("status").GetString());
        Assert.True(doc.RootElement.GetProperty("recommendationId").GetInt32() > 0);

        // Verify TradeRecommendation persisted in DB with correct values
        var recommendation = await _dbContext.TradeRecommendations
            .FirstOrDefaultAsync(r => r.UserId == "testuser1");
        Assert.NotNull(recommendation);
        Assert.Equal("AAPL", recommendation.Symbol);
        Assert.Equal("buy", recommendation.Side);
        Assert.Equal(5, recommendation.Quantity);
        Assert.Equal("Pending", recommendation.Status);
    }

    [Fact]
    public async Task ExecuteTrade_ValidTrade_UsesAuthenticatedUserIdForRecordTrade()
    {
        _robinhoodMock
            .Setup(r => r.GetPositionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Empty<RobinhoodPositionDto>());

        _guardrailsMock
            .Setup(g => g.ValidateTradeAsync(It.IsAny<string>(), It.IsAny<double>(),
                It.IsAny<List<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuardrailResult(true, null));

        _guardrailsMock
            .Setup(g => g.RecordTradeAsync(It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var request = new TradeExecutionRequest("AAPL", "buy", 5, "market", 50.0);

        await _controller.ExecuteTrade(request, CancellationToken.None);

        // Verify RecordTradeAsync was called with the correct amount (user ID is now resolved internally)
        _guardrailsMock.Verify(
            g => g.RecordTradeAsync(250.0, It.IsAny<CancellationToken>()),
            Times.Once);
        // Verify the current user service was consulted (user ID resolved inside guardrails)
        _currentUserMock.Verify(u => u.GetUserId(), Times.AtLeastOnce);
    }
}
