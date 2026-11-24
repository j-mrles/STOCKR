using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Infrastructure.Data;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SignalsController : ControllerBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SignalsController> _logger;

    public SignalsController(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<SignalsController> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("run")]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Run()
    {
        var expectedSecret = _configuration["CronSecret"] ?? Environment.GetEnvironmentVariable("CRON_SECRET");

        if (string.IsNullOrWhiteSpace(expectedSecret))
        {
            _logger.LogWarning("CRON_SECRET is not configured — rejecting pipeline run request");
            return Unauthorized();
        }

        var providedSecret = Request.Headers["X-Cron-Secret"].FirstOrDefault();

        var providedBytes = Encoding.UTF8.GetBytes(providedSecret ?? "");
        var expectedBytes = Encoding.UTF8.GetBytes(expectedSecret);

        if (!CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
        {
            return Unauthorized();
        }

        var runId = Guid.NewGuid();
        _logger.LogInformation("Pipeline run {RunId} started", runId);

        _ = Task.Run(async () =>
        {
            try
            {
                await RunPipelineAsync(runId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception in pipeline run {RunId}", runId);
            }
        });

        return Accepted(new { runId });
    }

    private async Task RunPipelineAsync(Guid runId)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();
        var svc = scope.ServiceProvider.GetRequiredService<IRecommendationService>();

        var userIds = await db.WatchlistItems.Select(w => w.UserId).Distinct().ToListAsync();

        _logger.LogInformation("Pipeline run {RunId} — processing {UserCount} users", runId, userIds.Count);

        var successCount = 0;

        foreach (var userId in userIds)
        {
            try
            {
                await svc.AnalyzeAsync(userId, CancellationToken.None);
                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Pipeline run {RunId} — error for user {UserId}", runId, userId);
            }
        }

        _logger.LogInformation(
            "Pipeline run {RunId} complete — {SuccessCount}/{TotalCount} users succeeded",
            runId, successCount, userIds.Count);
    }
}
