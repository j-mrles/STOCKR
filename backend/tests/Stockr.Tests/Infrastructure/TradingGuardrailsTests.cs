using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using Stockr.Application.Auth.Abstractions;
using Stockr.Domain.Agent;
using Stockr.Infrastructure.Agent;
using Stockr.Infrastructure.Data;

namespace Stockr.Tests.Infrastructure;

public class TradingGuardrailsTests : IDisposable
{
    private readonly StockrDbContext _dbContext;
    private readonly TradingGuardrails _guardrails;
    private readonly Mock<ICurrentUserService> _mockCurrentUser;

    public TradingGuardrailsTests()
    {
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new StockrDbContext(options);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TradingGuardrails:MaxTradeAmount"] = "500",
                ["TradingGuardrails:MaxDailyAmount"] = "2000"
            })
            .Build();

        _mockCurrentUser = new Mock<ICurrentUserService>();
        _mockCurrentUser.Setup(x => x.GetUserId()).Returns("testuser1");

        _guardrails = new TradingGuardrails(_dbContext, config, _mockCurrentUser.Object);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task ValidateTradeAsync_ValidTrade_ReturnsValid()
    {
        var watchlist = new List<string> { "AAPL", "NVDA", "TSLA" };

        var result = await _guardrails.ValidateTradeAsync("AAPL", 200, watchlist);

        Assert.True(result.IsValid);
        Assert.Null(result.Reason);
    }

    [Fact]
    public async Task ValidateTradeAsync_NegativeAmount_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL" };

        var result = await _guardrails.ValidateTradeAsync("AAPL", -50, watchlist);

        Assert.False(result.IsValid);
        Assert.Contains("positive", result.Reason!);
    }

    [Fact]
    public async Task ValidateTradeAsync_ZeroAmount_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL" };

        var result = await _guardrails.ValidateTradeAsync("AAPL", 0, watchlist);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ValidateTradeAsync_ExceedsMaxTradeAmount_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL" };

        var result = await _guardrails.ValidateTradeAsync("AAPL", 600, watchlist);

        Assert.False(result.IsValid);
        Assert.Contains("per-trade limit", result.Reason!);
    }

    [Fact]
    public async Task ValidateTradeAsync_NotOnWatchlist_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL", "NVDA" };

        var result = await _guardrails.ValidateTradeAsync("MSFT", 100, watchlist);

        Assert.False(result.IsValid);
        Assert.Contains("not on your watchlist", result.Reason!);
    }

    [Fact]
    public async Task ValidateTradeAsync_WatchlistCheckIsCaseInsensitive()
    {
        var watchlist = new List<string> { "aapl" };

        var result = await _guardrails.ValidateTradeAsync("AAPL", 100, watchlist);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task ValidateTradeAsync_ExceedsDailyLimit_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL" };

        // Pre-seed a daily log near the limit for the authenticated user
        _dbContext.TradingDailyLogs.Add(new TradingDailyLog
        {
            UserId = "testuser1",
            Date = DateTime.UtcNow.Date,
            TotalAmount = 1800,
            TradeCount = 5
        });
        await _dbContext.SaveChangesAsync();

        var result = await _guardrails.ValidateTradeAsync("AAPL", 300, watchlist);

        Assert.False(result.IsValid);
        Assert.Contains("daily limit", result.Reason!);
    }

    [Fact]
    public async Task ValidateTradeAsync_WithinDailyLimit_ReturnsValid()
    {
        var watchlist = new List<string> { "AAPL" };

        _dbContext.TradingDailyLogs.Add(new TradingDailyLog
        {
            UserId = "testuser1",
            Date = DateTime.UtcNow.Date,
            TotalAmount = 1500,
            TradeCount = 3
        });
        await _dbContext.SaveChangesAsync();

        var result = await _guardrails.ValidateTradeAsync("AAPL", 400, watchlist);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task RecordTradeAsync_NewDay_CreatesNewLog()
    {
        await _guardrails.RecordTradeAsync("user1", 250);

        var log = await _dbContext.TradingDailyLogs
            .FirstOrDefaultAsync(l => l.UserId == "user1");

        Assert.NotNull(log);
        Assert.Equal(250, log.TotalAmount);
        Assert.Equal(1, log.TradeCount);
    }

    [Fact]
    public async Task RecordTradeAsync_ExistingDay_UpdatesLog()
    {
        _dbContext.TradingDailyLogs.Add(new TradingDailyLog
        {
            UserId = "user1",
            Date = DateTime.UtcNow.Date,
            TotalAmount = 300,
            TradeCount = 2
        });
        await _dbContext.SaveChangesAsync();

        await _guardrails.RecordTradeAsync("user1", 150);

        var log = await _dbContext.TradingDailyLogs
            .FirstOrDefaultAsync(l => l.UserId == "user1");

        Assert.NotNull(log);
        Assert.Equal(450, log.TotalAmount);
        Assert.Equal(3, log.TradeCount);
    }

    [Fact]
    public async Task ValidateTradeAsync_DefaultLimitsUsedWhenConfigMissing()
    {
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new StockrDbContext(options);

        var emptyConfig = new ConfigurationBuilder().Build();
        var mockUser = new Mock<ICurrentUserService>();
        mockUser.Setup(x => x.GetUserId()).Returns("testuser1");
        var guardrails = new TradingGuardrails(db, emptyConfig, mockUser.Object);

        var watchlist = new List<string> { "AAPL" };

        // Default max trade is 500, so 501 should fail
        var result = await guardrails.ValidateTradeAsync("AAPL", 501, watchlist);
        Assert.False(result.IsValid);

        // 499 should pass
        var result2 = await guardrails.ValidateTradeAsync("AAPL", 499, watchlist);
        Assert.True(result2.IsValid);
    }
}
