using Microsoft.EntityFrameworkCore;
using Stockr.Domain.Users;

namespace Stockr.Infrastructure.Data;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(StockrDbContext context)
    {
        // Apply migrations to ensure database schema is up to date
        await context.Database.MigrateAsync();

        // Check if users already exist
        if (await context.Users.AnyAsync())
        {
            return; // Database already seeded
        }

        // Create initial user (jmrles / 123)
        var defaultUser = new User
        {
            Username = "jmrles",
            Email = "jmrles@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("123"),
            CreatedAt = DateTime.UtcNow
        };

        context.Users.Add(defaultUser);
        await context.SaveChangesAsync();
    }
}

