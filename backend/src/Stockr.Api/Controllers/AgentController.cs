using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AgentController : ControllerBase
{
    private readonly ITradingAgentService _agentService;
    private readonly ITradingGuardrails _guardrails;
    private readonly IRobinhoodService _robinhoodService;
    private readonly StockrDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<AgentController> _logger;

    public AgentController(
        ITradingAgentService agentService,
        ITradingGuardrails guardrails,
        IRobinhoodService robinhoodService,
        StockrDbContext dbContext,
        ICurrentUserService currentUser,
        ILogger<AgentController> logger)
    {
        _agentService = agentService ?? throw new ArgumentNullException(nameof(agentService));
        _guardrails = guardrails ?? throw new ArgumentNullException(nameof(guardrails));
        _robinhoodService = robinhoodService ?? throw new ArgumentNullException(nameof(robinhoodService));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpPost("chat")]
    [ProducesResponseType(typeof(AgentResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AgentResponse>> Chat(
        [FromBody] ChatRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { error = "Message is required." });

        try
        {
            var response = await _agentService.ChatAsync(request.Message, cancellationToken);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Agent chat error for message: {MessagePrefix}", request.Message[..Math.Min(request.Message.Length, 50)]);
            return Ok(new AgentResponse("Sorry, I encountered an error processing your request. Please try again.", null));
        }
    }

    [HttpPost("execute-trade")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ExecuteTrade(
        [FromBody] TradeExecutionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Symbol) || request.Quantity <= 0)
            return BadRequest(new { error = "Invalid trade request." });

        if (request.LimitPrice is null or <= 0)
            return BadRequest(new { error = "A limit price (or estimated price) is required for guardrail evaluation." });

        var estimatedAmount = request.Quantity * request.LimitPrice.Value;

        // Get watchlist symbols (from current positions + hardcoded watchlist)
        var positions = await _robinhoodService.GetPositionsAsync(cancellationToken);
        var watchlistSymbols = positions.Select(p => p.Symbol).ToList();
        // Also allow symbols from the home watchlist
        watchlistSymbols.AddRange(new[] { "NVDA", "TSLA", "AAPL", "MSFT", "GOOGL", "AMZN", "META", "NFLX" });
        watchlistSymbols = watchlistSymbols.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // Validate guardrails
        var guardrailResult = await _guardrails.ValidateTradeAsync(
            request.Symbol, estimatedAmount, watchlistSymbols, cancellationToken);

        if (!guardrailResult.IsValid)
            return BadRequest(new { error = guardrailResult.Reason });

        try
        {
            var userId = _currentUser.GetUserId();
            var recommendation = new TradeRecommendation
            {
                UserId = userId,
                Symbol = request.Symbol.ToUpperInvariant(),
                Side = request.Side,
                Quantity = request.Quantity,
                Status = "Pending",
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.TradeRecommendations.Add(recommendation);
            await _dbContext.SaveChangesAsync(cancellationToken);

            // Record the trade amount in daily guardrails log
            await _guardrails.RecordTradeAsync(userId, estimatedAmount, cancellationToken);

            return Ok(new
            {
                status = "pending",
                recommendationId = recommendation.Id,
                symbol = recommendation.Symbol,
                side = recommendation.Side,
                quantity = recommendation.Quantity,
                message = "Trade recommendation created. Awaiting approval before execution."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Trade recommendation creation failed for {Symbol}", request.Symbol);
            return BadRequest(new { error = "Failed to create trade recommendation. Please try again." });
        }
    }

    [HttpGet("suggestions")]
    [ProducesResponseType(typeof(List<TradeSuggestion>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TradeSuggestion>>> GetSuggestions(CancellationToken cancellationToken)
    {
        try
        {
            var suggestions = await _agentService.GetSuggestionsAsync(cancellationToken);
            return Ok(suggestions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve trade suggestions");
            return Ok(new List<TradeSuggestion>());
        }
    }
}
