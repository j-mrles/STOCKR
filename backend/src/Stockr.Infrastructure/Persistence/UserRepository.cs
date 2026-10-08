using Microsoft.EntityFrameworkCore;
using Stockr.Application.Auth.Abstractions;
using Stockr.Domain.Users;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Persistence;

public sealed class UserRepository : IUserRepository
{
    private readonly StockrDbContext _dbContext;

    public UserRepository(StockrDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default) =>
        _dbContext.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct);

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
        _dbContext.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower(), ct);

    public async Task<User> CreateAsync(
        string username, string email, string password, CancellationToken ct = default)
    {
        var user = new User
        {
            Username = username,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(ct);
        return user;
    }
}
