using Microsoft.Extensions.DependencyInjection;
using Stockr.Application.Auth.Login;
using Stockr.Application.Auth.Register;
using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.GetWatchlist;
using Stockr.Application.Watchlist.AddWatchlistItem;
using Stockr.Application.Watchlist.RemoveWatchlistItem;

namespace Stockr.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICommandDispatcher, CommandDispatcher>();
        services.AddScoped<ICommandHandler<LoginCommand, LoginResult>, LoginCommandHandler>();
        services.AddScoped<ICommandHandler<RegisterCommand, RegisterResult>, RegisterCommandHandler>();
        services.AddScoped<ICommandHandler<GetWatchlistQuery, IReadOnlyList<string>>, GetWatchlistQueryHandler>();
        services.AddScoped<ICommandHandler<AddWatchlistItemCommand, bool>, AddWatchlistItemCommandHandler>();
        services.AddScoped<ICommandHandler<RemoveWatchlistItemCommand, bool>, RemoveWatchlistItemCommandHandler>();

        return services;
    }
}

