using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Recommendations.Dtos;
using Stockr.Application.Recommendations.Outcomes;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class RecommendationsController : ControllerBase
{
    private readonly IRecommendationService _recommendationService;
    private readonly ILogger<RecommendationsController> _logger;

    public RecommendationsController(
        IRecommendationService recommendationService,
        ILogger<RecommendationsController> logger)
    {
        _recommendationService = recommendationService ?? throw new ArgumentNullException(nameof(recommendationService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    private int GetUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    /// <summary>
    /// Triggers signal fetch, Gemini reasoning, and recommendation persistence
    /// for the authenticated user's watchlist.
    /// </summary>
    [HttpPost("analyze")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Analyze(CancellationToken ct)
    {
        var userId = GetUserId();
        if (userId == 0)
            return Unauthorized();

        try
        {
            var recommendations = await _recommendationService.AnalyzeAsync(userId, ct);
            _logger.LogInformation(
                "Generated {Count} recommendations for user {UserId}",
                recommendations.Count, userId);
            return Accepted(new { count = recommendations.Count });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing recommendations for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { error = "Analysis failed. Please try again." });
        }
    }

    /// <summary>
    /// Returns non-expired recommendations for the authenticated user,
    /// ordered by composite score descending.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<RecommendationResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RecommendationResponse>>> GetRecommendations(CancellationToken ct)
    {
        var userId = GetUserId();
        if (userId == 0)
            return Unauthorized();

        try
        {
            var recommendations = await _recommendationService.GetActiveRecommendationsAsync(userId, ct);
            return Ok(recommendations);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching recommendations for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { error = "Failed to load recommendations." });
        }
    }

    /// <summary>
    /// Approves a recommendation and executes a market order via the Python order service.
    /// Returns 202 Accepted with orderId on success, 200 OK with idempotent=true if already executed,
    /// 422 Unprocessable Entity on tradability failure, 404 if not found or not owned by user.
    /// </summary>
    [HttpPost("{id}/approve")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        var userId = GetUserId();
        if (userId == 0) return Unauthorized();

        try
        {
            var result = await _recommendationService.ApproveAndExecuteAsync(id, userId, ct);
            if (result.NotFound) return NotFound();
            if (result.AlreadyExecuted) return Ok(new { orderId = result.OrderId, idempotent = true });
            if (result.Success) return Accepted(new { orderId = result.OrderId });
            return UnprocessableEntity(new { error = result.ErrorMessage });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error approving recommendation {Id} for user {UserId}", id, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Order approval failed. Please try again." });
        }
    }

    /// <summary>
    /// Track record of all recommendations: how each pick's stock moved versus SPY after
    /// 1, 5 and 20 trading days, hit rates for Buy/Sell, and whether higher composite scores
    /// (and each sentiment model) were followed by better relative returns.
    /// Aggregated across users; contains no per-user or per-symbol data.
    /// </summary>
    [HttpGet("performance")]
    [ProducesResponseType(typeof(PerformanceReport), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPerformance(
        [FromServices] IRecommendationPerformanceService performance, CancellationToken ct)
    {
        if (GetUserId() == 0) return Unauthorized();
        return Ok(await performance.GetReportAsync(ct));
    }

    /// <summary>
    /// Returns an AI-generated market summary based on the user's active recommendations.
    /// </summary>
    [HttpGet("market-summary")]
    public async Task<IActionResult> GetMarketSummary(CancellationToken ct)
    {
        var userId = GetUserId();
        if (userId == 0) return Unauthorized();

        try
        {
            var summary = await _recommendationService.GetMarketSummaryAsync(userId, ct);
            return Ok(summary);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating market summary for user {UserId}", userId);
            return StatusCode(500, new { error = "Summary unavailable." });
        }
    }

    /// <summary>
    /// Rejects a recommendation for the authenticated user.
    /// Returns 404 if not found or not owned by the user (prevents IDOR enumeration).
    /// </summary>
    [HttpPost("{id}/reject")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reject(int id, CancellationToken ct)
    {
        var userId = GetUserId();
        if (userId == 0) return Unauthorized();

        try
        {
            var found = await _recommendationService.SetStatusAsync(id, userId, "Rejected", ct);
            return found ? Accepted() : NotFound();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error rejecting recommendation {Id} for user {UserId}", id, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Rejection failed. Please try again." });
        }
    }
}
