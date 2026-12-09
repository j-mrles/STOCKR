using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Stockr.Application.Orders.Abstractions;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;
using Stockr.Infrastructure.Recommendations;

namespace Stockr.Tests.Recommendations;

/// <summary>
/// Regression tests: approving a recommendation must place an order on the
/// recommendation's side (a Sell must never become a Buy) and Hold must not be executable.
/// </summary>
public class ApproveOrderSideTests
{
    private readonly Mock<IRecommendationRepository> _repository = new();
    private readonly Mock<IPythonOrderService> _orderService = new();
    private readonly Mock<IOrderAttemptRepository> _attempts = new();

    private RecommendationService CreateService()
    {
        var db = new StockrDbContext(new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GoogleAI:ApiKey"] = "test-key" })
            .Build();
        return new RecommendationService(
            Mock.Of<ISignalServiceClient>(),
            _repository.Object,
            Mock.Of<IWatchlistRepository>(),
            config,
            Mock.Of<ILogger<RecommendationService>>(),
            _orderService.Object,
            _attempts.Object,
            db);
    }

    private void GivenRecommendation(string side, string action, decimal qty = 3m) =>
        _repository
            .Setup(r => r.GetByIdAndUserAsync(7, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TradeRecommendation
            {
                Id = 7, UserId = 1, Symbol = "AAPL", Side = side, Action = action,
                Quantity = qty, Status = "Active"
            });

    private void GivenOrderSucceeds() =>
        _orderService
            .Setup(o => o.ExecuteOrderAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OrderExecutionResult(true, "order-1", null, false));

    [Theory]
    [InlineData("sell", "Sell", "sell")]
    [InlineData("buy", "Buy", "buy")]
    [InlineData("SELL", "Sell", "sell")]
    [InlineData("", "Sell", "sell")] // legacy row without Side falls back to Action
    public async Task Approve_PassesRecommendationSideToOrderService(string side, string action, string expected)
    {
        GivenRecommendation(side, action);
        GivenOrderSucceeds();

        var result = await CreateService().ApproveAndExecuteAsync(7, 1, CancellationToken.None);

        Assert.True(result.Success);
        _orderService.Verify(o => o.ExecuteOrderAsync("AAPL", expected, 3m, 1, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Approve_Sell_NeverPlacesBuy()
    {
        GivenRecommendation("sell", "Sell");
        GivenOrderSucceeds();

        await CreateService().ApproveAndExecuteAsync(7, 1, CancellationToken.None);

        _orderService.Verify(o => o.ExecuteOrderAsync(It.IsAny<string>(), "buy", It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("hold", "Hold")]
    [InlineData("", "Hold")]
    [InlineData("short", "Sell")] // unknown explicit side is not silently coerced
    public async Task Approve_NonExecutableSide_FailsWithoutCallingSidecar(string side, string action)
    {
        GivenRecommendation(side, action);

        var result = await CreateService().ApproveAndExecuteAsync(7, 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.False(result.NotFound);
        Assert.False(result.AlreadyExecuted);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage)); // controller maps this to 422
        _orderService.Verify(o => o.ExecuteOrderAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Approve_SellWithInsufficientShares_RecordedAsPreflightFailure()
    {
        GivenRecommendation("sell", "Sell");
        _orderService
            .Setup(o => o.ExecuteOrderAsync("AAPL", "sell", 3m, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OrderExecutionResult(false, null, "insufficient shares of AAPL to sell: holding 1, requested 3", IsTradabilityFailure: true));
        OrderAttempt? recorded = null;
        _attempts
            .Setup(a => a.AddAsync(It.IsAny<OrderAttempt>(), It.IsAny<CancellationToken>()))
            .Callback<OrderAttempt, CancellationToken>((a, _) => recorded = a)
            .Returns(Task.CompletedTask);

        var result = await CreateService().ApproveAndExecuteAsync(7, 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("insufficient shares", result.ErrorMessage);
        Assert.Equal(OrderAttempt.Outcomes.PreflightFailed, recorded?.Outcome);
    }
}
