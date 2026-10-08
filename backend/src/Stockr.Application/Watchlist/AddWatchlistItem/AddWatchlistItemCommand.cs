using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Watchlist.AddWatchlistItem;

public sealed record AddWatchlistItemCommand(int UserId, string Symbol) : ICommand<bool>;
