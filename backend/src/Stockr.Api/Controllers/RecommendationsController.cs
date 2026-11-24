using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Recommendations.Dtos;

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
    /// Approves a recommendation for the authenticated user.
    /// Returns 404 if not found or not owned by the user (prevents IDOR enumeration).
    /// </summary>
    [HttpPost("{id}/approve")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        var userId = GetUserId();
        if (userId == 0) return Unauthorized();
        var found = await _recommendationService.SetStatusAsync(id, userId, "Approved", ct);
        return found ? Accepted() : NotFound();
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
        var found = await _recommendationService.SetStatusAsync(id, userId, "Rejected", ct);
        return found ? Accepted() : NotFound();
    }
}
