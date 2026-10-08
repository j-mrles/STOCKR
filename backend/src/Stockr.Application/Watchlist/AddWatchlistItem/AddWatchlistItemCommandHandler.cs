using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.Abstractions;

namespace Stockr.Application.Watchlist.AddWatchlistItem;

public sealed class AddWatchlistItemCommandHandler : ICommandHandler<AddWatchlistItemCommand, bool>
{
    private readonly IWatchlistRepository _repo;

    public AddWatchlistItemCommandHandler(IWatchlistRepository repo)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
    }

    public async Task<bool> HandleAsync(
        AddWatchlistItemCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await _repo.AddAsync(command.UserId, command.Symbol, cancellationToken);
        return true;
    }
}
