using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.News.Abstractions;
using Stockr.Application.Orders.Abstractions;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Stocks.Abstractions;
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Infrastructure.Agent;
using Stockr.Infrastructure.Auth;
using Stockr.Infrastructure.Authentication;
using Stockr.Infrastructure.Caching;
using Stockr.Infrastructure.News;
using Stockr.Infrastructure.Orders;
using Stockr.Infrastructure.Persistence;
using Stockr.Infrastructure.Recommendations;
using Stockr.Infrastructure.Robinhood;
using Stockr.Infrastructure.Signals;
using Stockr.Application.Recommendations.Outcomes;
using Stockr.Infrastructure.Recommendations.Outcomes;
using Stockr.Application.Signals;
using Stockr.Infrastructure.Stocks;

namespace Stockr.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IUserCredentialValidator, DatabaseCredentialValidator>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IUserRepository, UserRepository>();

        // Add HttpClient for stock price service and general HTTP calls
        services.AddHttpClient<IStockPriceService, FinnhubStockPriceService>();
        services.AddHttpClient();

        services.AddHttpClient<IRobinhoodService, RobinhoodMcpClient>();
        services.AddHttpClient<IRobinhoodOAuthService, RobinhoodOAuthService>();
        services.AddHttpClient<RobinhoodDirectApiClient>();

        services.AddScoped<ITradingGuardrails, TradingGuardrails>();
        services.AddScoped<ITradingAgentService, TradingAgentService>();
        services.AddScoped<IWatchlistRepository, WatchlistRepository>();

        // Price history
        services.AddHttpClient<IPriceHistoryClient, PriceHistoryClient>();

        // Phase 3: Recommendation & Reasoning
        services.AddHttpClient<ISignalServiceClient, SignalServiceClient>();
        services.AddScoped<IRecommendationRepository, RecommendationRepository>();
        services.AddScoped<IRecommendationService, RecommendationService>();

        // Phase 5: Order Execution
        services.AddHttpClient<IPythonOrderService, PythonOrderService>();
        services.AddScoped<IOrderAttemptRepository, OrderAttemptRepository>();

        // Signals pipeline: persisted runs executed by a hosted worker (survives restarts)
        services.AddOptions<SignalPipelineOptions>().BindConfiguration(SignalPipelineOptions.SectionName);
        services.AddSingleton<SignalPipelineRunService>();
        services.AddSingleton<ISignalPipelineRunService>(sp => sp.GetRequiredService<SignalPipelineRunService>());
        services.AddSingleton<SignalPipelineProcessor>();
        services.AddHostedService<SignalPipelineWorker>();

        // Recommendation track record: realized returns vs SPY at 1/5/20 trading days
        services.AddOptions<OutcomeTrackingOptions>().BindConfiguration(OutcomeTrackingOptions.SectionName);
        services.AddHttpClient<IDailyCloseClient, DailyCloseClient>();
        services.AddScoped<IRecommendationOutcomeTracker, RecommendationOutcomeTracker>();
        services.AddScoped<IRecommendationPerformanceService, RecommendationPerformanceService>();
        services.AddHostedService<RecommendationOutcomeWorker>();

        // News + AI ranking. HybridCache: Redis-backed when REDIS_URL / ConnectionStrings:Redis
        // is set, otherwise in-memory (identical to the previous single-instance behavior).
        services.AddStockrCaching(configuration);
        services.AddScoped<INewsService, NewsService>();

        return services;
    }
}

