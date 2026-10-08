using Microsoft.EntityFrameworkCore;
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Domain.Watchlist;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Persistence;

public sealed class WatchlistRepository : IWatchlistRepository
{
    private readonly StockrDbContext _dbContext;

    public WatchlistRepository(StockrDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<string>> GetSymbolsAsync(int userId, CancellationToken ct = default)
    {
        return await _dbContext.WatchlistItems
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.AddedAt)
            .Select(w => w.Symbol)
            .ToListAsync(ct);
    }

    public async Task AddAsync(int userId, string symbol, CancellationToken ct = default)
    {
        var exists = await _dbContext.WatchlistItems
            .AnyAsync(w => w.UserId == userId && w.Symbol == symbol.ToUpper(), ct);

        if (exists) return; // idempotent

        _dbContext.WatchlistItems.Add(new WatchlistItem
        {
            UserId = userId,
            Symbol = symbol.ToUpper(),
            AddedAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task RemoveAsync(int userId, string symbol, CancellationToken ct = default)
    {
        var item = await _dbContext.WatchlistItems
            .FirstOrDefaultAsync(w => w.UserId == userId && w.Symbol == symbol.ToUpper(), ct);

        if (item is not null)
        {
            _dbContext.WatchlistItems.Remove(item);
            await _dbContext.SaveChangesAsync(ct);
        }
    }
}
