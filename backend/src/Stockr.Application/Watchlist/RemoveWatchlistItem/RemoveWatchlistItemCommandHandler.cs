using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.Abstractions;

namespace Stockr.Application.Watchlist.RemoveWatchlistItem;

public sealed class RemoveWatchlistItemCommandHandler : ICommandHandler<RemoveWatchlistItemCommand, bool>
{
    private readonly IWatchlistRepository _repo;

    public RemoveWatchlistItemCommandHandler(IWatchlistRepository repo)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
    }

    public async Task<bool> HandleAsync(
        RemoveWatchlistItemCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await _repo.RemoveAsync(command.UserId, command.Symbol, cancellationToken);
        return true;
    }
}
