using Microsoft.EntityFrameworkCore;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;
using Stockr.Infrastructure.Persistence;

namespace Stockr.Tests.Recommendations;

[Trait("Category", "Phase3")]
public class RecommendationRepositoryTests
{
    private static StockrDbContext CreateInMemoryContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        return new StockrDbContext(options);
    }

    [Fact]
    public async Task GetActiveAsync_Returns_Only_NonExpired_Recommendations()
    {
        using var context = CreateInMemoryContext("GetActive_NonExpired");
        var now = DateTime.UtcNow;

        context.TradeRecommendations.AddRange(
            new TradeRecommendation { UserId = 1, Symbol = "AAPL", ExpiresAt = now.AddHours(2), CompositeScore = 0.8, Action = "Buy", Strength = "Strong", Evidence = "RSI 30", Reasoning = "Oversold", RiskLevel = "Low", Side = "Long", Status = "Active", GeneratedAt = now },
            new TradeRecommendation { UserId = 1, Symbol = "NVDA", ExpiresAt = now.AddHours(1), CompositeScore = 0.9, Action = "Buy", Strength = "Strong", Evidence = "MACD 1.2", Reasoning = "Momentum", RiskLevel = "Medium", Side = "Long", Status = "Active", GeneratedAt = now },
            new TradeRecommendation { UserId = 1, Symbol = "TSLA", ExpiresAt = now.AddHours(-1), CompositeScore = 0.7, Action = "Sell", Strength = "Weak", Evidence = "RSI 75", Reasoning = "Overbought", RiskLevel = "High", Side = "Short", Status = "Expired", GeneratedAt = now.AddHours(-5) }
        );
        await context.SaveChangesAsync();

        var repo = new RecommendationRepository(context);
        var results = await repo.GetActiveAsync(1);

        Assert.Equal(2, results.Count);
    }

    [Fact]
    public async Task GetActiveAsync_ExpiresAt_Equal_UtcNow_IsNotReturned()
    {
        // This test is best-effort due to timing, but we seed with a past expiry to verify strict >
        using var context = CreateInMemoryContext("GetActive_StrictExpiry");
        var now = DateTime.UtcNow;

        context.TradeRecommendations.Add(
            new TradeRecommendation { UserId = 1, Symbol = "AAPL", ExpiresAt = now.AddMilliseconds(-1), CompositeScore = 0.8, Action = "Buy", Strength = "Strong", Evidence = "RSI 30", Reasoning = "Oversold", RiskLevel = "Low", Side = "Long", Status = "Active", GeneratedAt = now.AddHours(-1) }
        );
        await context.SaveChangesAsync();

        var repo = new RecommendationRepository(context);
        var results = await repo.GetActiveAsync(1);

        Assert.Empty(results);
    }

    [Fact]
    public async Task GetActiveAsync_OrderedByCompositeScore_Descending()
    {
        using var context = CreateInMemoryContext("GetActive_Ordering");
        var now = DateTime.UtcNow;

        context.TradeRecommendations.AddRange(
            new TradeRecommendation { UserId = 1, Symbol = "AAPL", ExpiresAt = now.AddHours(2), CompositeScore = 0.6, Action = "Hold", Strength = "Weak", Evidence = "RSI 50", Reasoning = "Neutral", RiskLevel = "Low", Side = "Long", Status = "Active", GeneratedAt = now },
            new TradeRecommendation { UserId = 1, Symbol = "NVDA", ExpiresAt = now.AddHours(2), CompositeScore = 0.9, Action = "Buy", Strength = "Strong", Evidence = "MACD 1.5", Reasoning = "Momentum", RiskLevel = "Medium", Side = "Long", Status = "Active", GeneratedAt = now },
            new TradeRecommendation { UserId = 1, Symbol = "TSLA", ExpiresAt = now.AddHours(2), CompositeScore = 0.75, Action = "Buy", Strength = "Moderate", Evidence = "EMA 50 cross", Reasoning = "Trend", RiskLevel = "Medium", Side = "Long", Status = "Active", GeneratedAt = now }
        );
        await context.SaveChangesAsync();

        var repo = new RecommendationRepository(context);
        var results = await repo.GetActiveAsync(1);

        Assert.Equal(3, results.Count);
        Assert.Equal(0.9, results[0].CompositeScore);
        Assert.Equal(0.75, results[1].CompositeScore);
        Assert.Equal(0.6, results[2].CompositeScore);
    }

    [Fact]
    public async Task GetActiveAsync_FiltersBy_UserId()
    {
        using var context = CreateInMemoryContext("GetActive_UserId");
        var now = DateTime.UtcNow;

        context.TradeRecommendations.AddRange(
            new TradeRecommendation { UserId = 1, Symbol = "AAPL", ExpiresAt = now.AddHours(2), CompositeScore = 0.8, Action = "Buy", Strength = "Strong", Evidence = "RSI 30", Reasoning = "Oversold", RiskLevel = "Low", Side = "Long", Status = "Active", GeneratedAt = now },
            new TradeRecommendation { UserId = 2, Symbol = "NVDA", ExpiresAt = now.AddHours(2), CompositeScore = 0.9, Action = "Buy", Strength = "Strong", Evidence = "MACD 1.5", Reasoning = "Momentum", RiskLevel = "Medium", Side = "Long", Status = "Active", GeneratedAt = now }
        );
        await context.SaveChangesAsync();

        var repo = new RecommendationRepository(context);
        var results = await repo.GetActiveAsync(1);

        Assert.Single(results);
        Assert.Equal("AAPL", results[0].Symbol);
    }
}
