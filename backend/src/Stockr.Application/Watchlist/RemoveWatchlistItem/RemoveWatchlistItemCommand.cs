using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Watchlist.RemoveWatchlistItem;

public sealed record RemoveWatchlistItemCommand(int UserId, string Symbol) : ICommand<bool>;
