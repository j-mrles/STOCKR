using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Stockr.Domain.Agent;
using Stockr.Infrastructure.Agent;
using Stockr.Infrastructure.Data;

namespace Stockr.Tests.Infrastructure;

public class TradingGuardrailsTests : IDisposable
{
    private readonly StockrDbContext _dbContext;
    private readonly TradingGuardrails _guardrails;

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

        _guardrails = new TradingGuardrails(_dbContext, config);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task ValidateTradeAsync_ValidTrade_ReturnsValid()
    {
        var watchlist = new List<string> { "AAPL", "NVDA", "TSLA" };

        var result = await _guardrails.ValidateTradeAsync("user1", "AAPL", 200, watchlist);

        Assert.True(result.IsValid);
        Assert.Null(result.Reason);
    }

    [Fact]
    public async Task ValidateTradeAsync_NegativeAmount_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL" };

        var result = await _guardrails.ValidateTradeAsync("user1", "AAPL", -50, watchlist);

        Assert.False(result.IsValid);
        Assert.Contains("positive", result.Reason!);
    }

    [Fact]
    public async Task ValidateTradeAsync_ZeroAmount_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL" };

        var result = await _guardrails.ValidateTradeAsync("user1", "AAPL", 0, watchlist);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ValidateTradeAsync_ExceedsMaxTradeAmount_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL" };

        var result = await _guardrails.ValidateTradeAsync("user1", "AAPL", 600, watchlist);

        Assert.False(result.IsValid);
        Assert.Contains("per-trade limit", result.Reason!);
    }

    [Fact]
    public async Task ValidateTradeAsync_NotOnWatchlist_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL", "NVDA" };

        var result = await _guardrails.ValidateTradeAsync("user1", "MSFT", 100, watchlist);

        Assert.False(result.IsValid);
        Assert.Contains("not on your watchlist", result.Reason!);
    }

    [Fact]
    public async Task ValidateTradeAsync_WatchlistCheckIsCaseInsensitive()
    {
        var watchlist = new List<string> { "aapl" };

        var result = await _guardrails.ValidateTradeAsync("user1", "AAPL", 100, watchlist);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task ValidateTradeAsync_ExceedsDailyLimit_ReturnsInvalid()
    {
        var watchlist = new List<string> { "AAPL" };

        // Pre-seed a daily log near the limit
        _dbContext.TradingDailyLogs.Add(new TradingDailyLog
        {
            UserId = "user1",
            Date = DateTime.UtcNow.Date,
            TotalAmount = 1800,
            TradeCount = 5
        });
        await _dbContext.SaveChangesAsync();

        var result = await _guardrails.ValidateTradeAsync("user1", "AAPL", 300, watchlist);

        Assert.False(result.IsValid);
        Assert.Contains("daily limit", result.Reason!);
    }

    [Fact]
    public async Task ValidateTradeAsync_WithinDailyLimit_ReturnsValid()
    {
        var watchlist = new List<string> { "AAPL" };

        _dbContext.TradingDailyLogs.Add(new TradingDailyLog
        {
            UserId = "user1",
            Date = DateTime.UtcNow.Date,
            TotalAmount = 1500,
            TradeCount = 3
        });
        await _dbContext.SaveChangesAsync();

        var result = await _guardrails.ValidateTradeAsync("user1", "AAPL", 400, watchlist);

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
        var guardrails = new TradingGuardrails(db, emptyConfig);

        var watchlist = new List<string> { "AAPL" };

        // Default max trade is 500, so 501 should fail
        var result = await guardrails.ValidateTradeAsync("user1", "AAPL", 501, watchlist);
        Assert.False(result.IsValid);

        // 499 should pass
        var result2 = await guardrails.ValidateTradeAsync("user1", "AAPL", 499, watchlist);
        Assert.True(result2.IsValid);
    }

    // --- Daily cap is tracked per real user id ---------------------------------------------

    private static IConfiguration DailyCapConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            // Per-trade cap raised so a $1500 trade is allowed on its own; daily cap stays $2000.
            ["TradingGuardrails:MaxTradeAmount"] = "1500",
            ["TradingGuardrails:MaxDailyAmount"] = "2000"
        })
        .Build();

    [Fact]
    public async Task DailyCap_AccumulatesPerUser_SecondTradeRejected_OtherUserUnaffected()
    {
        var guardrails = new TradingGuardrails(_dbContext, DailyCapConfig());
        var watchlist = new List<string> { "AAPL" };

        var first = await guardrails.ValidateTradeAsync("1", "AAPL", 1500, watchlist);
        Assert.True(first.IsValid);
        Assert.True(await guardrails.RecordTradeAsync("1", 1500));

        var second = await guardrails.ValidateTradeAsync("1", "AAPL", 1500, watchlist);
        Assert.False(second.IsValid);
        Assert.Contains("daily limit", second.Reason!);
        Assert.False(await guardrails.RecordTradeAsync("1", 1500));

        var otherUser = await guardrails.ValidateTradeAsync("2", "AAPL", 1500, watchlist);
        Assert.True(otherUser.IsValid);
        Assert.True(await guardrails.RecordTradeAsync("2", 1500));

        var user1Log = await _dbContext.TradingDailyLogs.SingleAsync(l => l.UserId == "1");
        Assert.Equal(1500, user1Log.TotalAmount);
        Assert.Equal(1, user1Log.TradeCount);
        Assert.False(await _dbContext.TradingDailyLogs.AnyAsync(l => l.UserId == "default"));
    }

    [Fact]
    public async Task DailyCap_Relational_InterleavedTradesCannotBothPassCap()
    {
        // Sqlite exercises the relational (ExecuteUpdate) path used in production on Postgres.
        // Two separate DbContexts simulate two concurrent requests for the same user that
        // both pass validation before either records.
        var dbPath = Path.Combine(Path.GetTempPath(), $"stockr-guardrails-{Guid.NewGuid():N}.db");
        var connectionString = new SqliteConnectionStringBuilder { DataSource = dbPath, Pooling = false }.ToString();
        var options = new DbContextOptionsBuilder<StockrDbContext>().UseSqlite(connectionString).Options;

        try
        {
            using (var setup = new StockrDbContext(options))
                await setup.Database.EnsureCreatedAsync();

            using var ctxA = new StockrDbContext(options);
            using var ctxB = new StockrDbContext(options);
            var requestA = new TradingGuardrails(ctxA, DailyCapConfig());
            var requestB = new TradingGuardrails(ctxB, DailyCapConfig());
            var watchlist = new List<string> { "AAPL" };

            Assert.True((await requestA.ValidateTradeAsync("1", "AAPL", 1500, watchlist)).IsValid);
            Assert.True((await requestB.ValidateTradeAsync("1", "AAPL", 1500, watchlist)).IsValid);

            var recordedA = await requestA.RecordTradeAsync("1", 1500);
            var recordedB = await requestB.RecordTradeAsync("1", 1500);

            Assert.True(recordedA);
            Assert.False(recordedB);

            // A different user still has their full allowance.
            Assert.True(await requestB.RecordTradeAsync("2", 1500));

            using var verify = new StockrDbContext(options);
            var user1Log = await verify.TradingDailyLogs.SingleAsync(l => l.UserId == "1");
            Assert.Equal(1500, user1Log.TotalAmount);
            Assert.Equal(1, user1Log.TradeCount);
        }
        finally
        {
            File.Delete(dbPath);
        }
    }
}
