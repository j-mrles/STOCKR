using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.Abstractions;

namespace Stockr.Application.Watchlist.GetWatchlist;

public sealed class GetWatchlistQueryHandler
    : ICommandHandler<GetWatchlistQuery, IReadOnlyList<string>>
{
    private readonly IWatchlistRepository _repo;

    public GetWatchlistQueryHandler(IWatchlistRepository repo)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
    }

    public Task<IReadOnlyList<string>> HandleAsync(
        GetWatchlistQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _repo.GetSymbolsAsync(query.UserId, cancellationToken);
    }
}
