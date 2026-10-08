using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Watchlist.GetWatchlist;

public sealed record GetWatchlistQuery(int UserId) : ICommand<IReadOnlyList<string>>;
