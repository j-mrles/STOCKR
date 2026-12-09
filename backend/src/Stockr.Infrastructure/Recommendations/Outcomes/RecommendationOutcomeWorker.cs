using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stockr.Application.Recommendations.Outcomes;

namespace Stockr.Infrastructure.Recommendations.Outcomes;

/// <summary>
/// Refreshes recommendation outcomes shortly after startup and then on an interval.
/// Render's free tier sleeps when idle; the daily cron call that wakes the API for the
/// signal pipeline also triggers a refresh here through the startup run.
/// </summary>
public sealed class RecommendationOutcomeWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OutcomeTrackingOptions _options;
    private readonly ILogger<RecommendationOutcomeWorker> _logger;

    public RecommendationOutcomeWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<OutcomeTrackingOptions> options,
        ILogger<RecommendationOutcomeWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Recommendation outcome tracking is disabled");
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, _options.StartupDelaySeconds)), stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(Math.Max(0.1, _options.IntervalHours)));
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var tracker = scope.ServiceProvider.GetRequiredService<IRecommendationOutcomeTracker>();
            await tracker.RefreshAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Recommendation outcome refresh failed");
        }
    }
}
