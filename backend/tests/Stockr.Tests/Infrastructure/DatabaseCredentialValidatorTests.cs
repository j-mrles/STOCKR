using Microsoft.EntityFrameworkCore;
using Stockr.Domain.Users;
using Stockr.Infrastructure.Authentication;
using Stockr.Infrastructure.Data;

namespace Stockr.Tests.Infrastructure;

public class DatabaseCredentialValidatorTests
{
    private static StockrDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new StockrDbContext(options);
    }

    [Fact]
    public async Task ValidateAsync_CorrectCredentials_ReturnsUserResult()
    {
        using var context = CreateContext();
        context.Users.Add(new User
        {
            Username = "testuser",
            Email = "test@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correctpassword"),
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();

        var validator = new DatabaseCredentialValidator(context);
        var result = await validator.ValidateAsync("testuser", "correctpassword");

        Assert.NotNull(result);
        Assert.Equal("testuser", result.Username);
        Assert.True(result.UserId > 0);
    }

    [Fact]
    public async Task ValidateAsync_WrongPassword_ReturnsNull()
    {
        using var context = CreateContext();
        context.Users.Add(new User
        {
            Username = "testuser",
            Email = "test@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correctpassword"),
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();

        var validator = new DatabaseCredentialValidator(context);
        var result = await validator.ValidateAsync("testuser", "wrongpassword");

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateAsync_UnknownUser_ReturnsNull()
    {
        using var context = CreateContext();
        var validator = new DatabaseCredentialValidator(context);

        var result = await validator.ValidateAsync("nobody", "pass");

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateAsync_EmptyUsername_ReturnsNull()
    {
        using var context = CreateContext();
        var validator = new DatabaseCredentialValidator(context);

        var result = await validator.ValidateAsync("", "pass");

        Assert.Null(result);
    }

    [Fact]
    public void Constructor_NullContext_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new DatabaseCredentialValidator(null!));
    }
}
