using Microsoft.EntityFrameworkCore;
using Stockr.Application.Auth.Abstractions;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Authentication;

public sealed class DatabaseCredentialValidator : IUserCredentialValidator
{
    private readonly StockrDbContext _dbContext;

    public DatabaseCredentialValidator(StockrDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<UserValidationResult?> ValidateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return null;

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(
                u => u.Username.ToLower() == username.ToLower(),
                cancellationToken);

        if (user is null)
            return null;

        if (!BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return null;

        return new UserValidationResult(user.Id, user.Username);
    }
}
