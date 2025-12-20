using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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

    public async Task<bool> ValidateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            return false;
        }

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(
                u => u.Username.ToLower() == username.ToLower(),
                cancellationToken);

        if (user == null)
        {
            return false;
        }

        // Verify password using BCrypt
        return BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
    }
}

