namespace Stockr.Application.Watchlist.Abstractions;

public interface IWatchlistRepository
{
    Task<IReadOnlyList<string>> GetSymbolsAsync(int userId, CancellationToken ct = default);
    Task AddAsync(int userId, string symbol, CancellationToken ct = default);
    Task RemoveAsync(int userId, string symbol, CancellationToken ct = default);
}
