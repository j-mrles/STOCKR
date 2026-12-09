using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Stockr.Application.Signals;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SignalsController : ControllerBase
{
    private readonly ISignalPipelineRunService _runs;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SignalsController> _logger;

    public SignalsController(
        ISignalPipelineRunService runs,
        IConfiguration configuration,
        ILogger<SignalsController> logger)
    {
        _runs = runs;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Queues a pipeline run (persisted; executed by a background worker that resumes after restarts).
    /// If a run is already queued or running, no new run is created and its id is returned instead.
    /// </summary>
    [HttpPost("run")]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Run(CancellationToken ct = default)
    {
        if (!IsCronAuthorized())
            return Unauthorized();

        var result = await _runs.EnqueueAsync(ct);

        if (!result.Created)
            _logger.LogInformation("Pipeline run {RunId} already {Status}; not starting another", result.RunId, result.Status);

        return Accepted(
            $"/api/signals/runs/{result.RunId}",
            new { runId = result.RunId, status = result.Status, alreadyActive = !result.Created });
    }

    /// <summary>Returns the status and progress of a pipeline run.</summary>
    [HttpGet("runs/{id:guid}")]
    [DisableRateLimiting]
    [ProducesResponseType(typeof(PipelineRunStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRun(Guid id, CancellationToken ct = default)
    {
        if (!IsCronAuthorized())
            return Unauthorized();

        var status = await _runs.GetAsync(id, ct);
        return status is null ? NotFound() : Ok(status);
    }

    private bool IsCronAuthorized()
    {
        var expectedSecret = _configuration["CronSecret"] ?? Environment.GetEnvironmentVariable("CRON_SECRET");

        if (string.IsNullOrWhiteSpace(expectedSecret))
        {
            _logger.LogWarning("CRON_SECRET is not configured — rejecting pipeline request");
            return false;
        }

        var providedSecret = Request.Headers["X-Cron-Secret"].FirstOrDefault();

        var providedBytes = Encoding.UTF8.GetBytes(providedSecret ?? "");
        var expectedBytes = Encoding.UTF8.GetBytes(expectedSecret);

        return CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}
