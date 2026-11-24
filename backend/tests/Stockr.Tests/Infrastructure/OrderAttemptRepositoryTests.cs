using Microsoft.EntityFrameworkCore;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;
using Stockr.Infrastructure.Persistence;

namespace Stockr.Tests.Infrastructure;

[Trait("Category", "Phase5")]
public class OrderAttemptRepositoryTests
{
    private static StockrDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new StockrDbContext(options);
    }

    [Fact]
    public async Task AddAsync_PersistsOrderAttemptWithPlacedOutcome()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new OrderAttemptRepository(context);

        var attempt = new OrderAttempt
        {
            RecommendationId = 1,
            UserId = 1,
            Symbol = "AAPL",
            Outcome = OrderAttempt.Outcomes.Placed,
            OrderId = "ord-abc123",
            RejectionReason = null,
            AttemptedAt = DateTime.UtcNow
        };

        // Act
        await repository.AddAsync(attempt, CancellationToken.None);
        await repository.SaveChangesAsync(CancellationToken.None);

        // Assert
        var saved = await context.OrderAttempts.FirstOrDefaultAsync();
        Assert.NotNull(saved);
        Assert.Equal(OrderAttempt.Outcomes.Placed, saved!.Outcome);
        Assert.Equal("AAPL", saved.Symbol);
        Assert.Equal("ord-abc123", saved.OrderId);
        Assert.True(saved.AttemptedAt > DateTime.MinValue);
    }

    [Fact]
    public async Task AddAsync_PersistsOrderAttemptWithPreflightFailedOutcome()
    {
        // Arrange
        await using var context = CreateInMemoryContext();
        var repository = new OrderAttemptRepository(context);

        var attempt = new OrderAttempt
        {
            RecommendationId = 2,
            UserId = 1,
            Symbol = "TSLA",
            Outcome = OrderAttempt.Outcomes.PreflightFailed,
            OrderId = null,
            RejectionReason = "TSLA is not currently tradable: position_closing_only",
            AttemptedAt = DateTime.UtcNow
        };

        // Act
        await repository.AddAsync(attempt, CancellationToken.None);
        await repository.SaveChangesAsync(CancellationToken.None);

        // Assert
        var saved = await context.OrderAttempts.FirstOrDefaultAsync();
        Assert.NotNull(saved);
        Assert.Equal(OrderAttempt.Outcomes.PreflightFailed, saved!.Outcome);
        Assert.Equal("TSLA is not currently tradable: position_closing_only", saved.RejectionReason);
        Assert.True(saved.AttemptedAt > DateTime.MinValue);
    }
}
