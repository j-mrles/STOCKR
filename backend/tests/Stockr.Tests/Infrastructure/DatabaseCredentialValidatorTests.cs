using Microsoft.EntityFrameworkCore;
using Stockr.Domain.Users;
using Stockr.Infrastructure.Authentication;
using Stockr.Infrastructure.Data;

namespace Stockr.Tests.Infrastructure;

public class DatabaseCredentialValidatorTests : IDisposable
{
    private readonly StockrDbContext _dbContext;
    private readonly DatabaseCredentialValidator _validator;

    public DatabaseCredentialValidatorTests()
    {
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _dbContext = new StockrDbContext(options);

        // Seed a user with BCrypt-hashed password
        _dbContext.Users.Add(new User
        {
            Username = "testuser",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correctpassword"),
            Email = "test@example.com"
        });
        _dbContext.SaveChanges();

        _validator = new DatabaseCredentialValidator(_dbContext);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task ValidateAsync_CorrectCredentials_ReturnsTrue()
    {
        var result = await _validator.ValidateAsync("testuser", "correctpassword");
        Assert.True(result);
    }

    [Fact]
    public async Task ValidateAsync_WrongPassword_ReturnsFalse()
    {
        var result = await _validator.ValidateAsync("testuser", "wrongpassword");
        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAsync_NonExistentUser_ReturnsFalse()
    {
        var result = await _validator.ValidateAsync("nonexistent", "password");
        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAsync_EmptyUsername_ReturnsFalse()
    {
        var result = await _validator.ValidateAsync("", "password");
        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAsync_EmptyPassword_ReturnsFalse()
    {
        var result = await _validator.ValidateAsync("testuser", "");
        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAsync_NullUsername_ReturnsFalse()
    {
        var result = await _validator.ValidateAsync(null!, "password");
        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAsync_NullPassword_ReturnsFalse()
    {
        var result = await _validator.ValidateAsync("testuser", null!);
        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAsync_CaseInsensitiveUsername_ReturnsTrue()
    {
        var result = await _validator.ValidateAsync("TESTUSER", "correctpassword");
        Assert.True(result);
    }

    [Fact]
    public void Constructor_NullDbContext_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new DatabaseCredentialValidator(null!));
    }
}
