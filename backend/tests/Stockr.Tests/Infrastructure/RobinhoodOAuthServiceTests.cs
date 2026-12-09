using Microsoft.EntityFrameworkCore;
using Moq;
using Stockr.Application.Auth.Abstractions;
using Stockr.Domain.Robinhood;
using Stockr.Infrastructure.Data;
using Stockr.Infrastructure.Robinhood;

namespace Stockr.Tests.Infrastructure;

public class RobinhoodOAuthServiceTests
{
    private static StockrDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase($"rh-oauth-{Guid.NewGuid()}")
            .Options;
        var db = new StockrDbContext(options);
        var now = DateTime.UtcNow;
        db.RobinhoodTokens.AddRange(
            new RobinhoodToken { UserId = "1", AccessToken = "token-user-1", RefreshToken = "", ExpiresAt = now.AddHours(1), CreatedAt = now, UpdatedAt = now },
            new RobinhoodToken { UserId = "2", AccessToken = "token-user-2", RefreshToken = "", ExpiresAt = now.AddHours(1), CreatedAt = now, UpdatedAt = now },
            new RobinhoodToken { UserId = "default", AccessToken = "legacy-shared", RefreshToken = "", ExpiresAt = now.AddHours(1), CreatedAt = now, UpdatedAt = now });
        db.SaveChanges();
        return db;
    }

    private static RobinhoodOAuthService ServiceFor(StockrDbContext db, string userId)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(c => c.GetUserId()).Returns(userId);
        return new RobinhoodOAuthService(new HttpClient(), db, currentUser.Object);
    }

    [Theory]
    [InlineData("1", "token-user-1")]
    [InlineData("2", "token-user-2")]
    public async Task GetValidToken_ReturnsOnlyTheSignedInUsersToken(string userId, string expected)
    {
        using var db = NewDb();
        Assert.Equal(expected, await ServiceFor(db, userId).GetValidTokenAsync());
    }

    [Fact]
    public async Task AnonymousCaller_GetsNoToken_AndIsNotConnected()
    {
        using var db = NewDb();
        var svc = ServiceFor(db, "0");

        Assert.Null(await svc.GetValidTokenAsync());
        Assert.False(await svc.IsConnectedAsync());
    }

    [Fact]
    public async Task UserWithoutToken_DoesNotFallBackToLegacyDefaultRow()
    {
        using var db = NewDb();
        Assert.Null(await ServiceFor(db, "3").GetValidTokenAsync());
    }

    [Fact]
    public async Task Disconnect_RemovesOnlyTheSignedInUsersToken()
    {
        using var db = NewDb();

        await ServiceFor(db, "1").DisconnectAsync();

        var remaining = await db.RobinhoodTokens.Select(t => t.UserId).OrderBy(x => x).ToListAsync();
        Assert.Equal(new[] { "2", "default" }, remaining);
    }
}
