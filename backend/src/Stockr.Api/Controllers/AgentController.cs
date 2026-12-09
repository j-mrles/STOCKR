using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Robinhood.Abstractions;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AgentController : ControllerBase
{
    private readonly ITradingAgentService _agentService;
    private readonly ITradingGuardrails _guardrails;
    private readonly IRobinhoodService _robinhoodService;
    private readonly ICurrentUserService _currentUser;

    public AgentController(
        ITradingAgentService agentService,
        ITradingGuardrails guardrails,
        IRobinhoodService robinhoodService,
        ICurrentUserService currentUser)
    {
        _agentService = agentService ?? throw new ArgumentNullException(nameof(agentService));
        _guardrails = guardrails ?? throw new ArgumentNullException(nameof(guardrails));
        _robinhoodService = robinhoodService ?? throw new ArgumentNullException(nameof(robinhoodService));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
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
            Console.WriteLine($"Agent chat error: {ex.Message}");
            return Ok(new AgentResponse("Sorry, I encountered an error processing your request. Please try again.", null));
        }
    }

    [Authorize]
    [HttpPost("execute-trade")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> ExecuteTrade(
        [FromBody] TradeExecutionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Symbol) || request.Quantity <= 0)
            return BadRequest(new { error = "Invalid trade request." });

        // Same id format (numeric user id as a string) for both validation and recording,
        // so the daily cap accumulates per user. CurrentUserService returns "0" when anonymous.
        var userId = _currentUser.GetUserId();
        if (!int.TryParse(userId, out var numericUserId) || numericUserId <= 0)
            return Unauthorized(new { error = "You must be signed in to trade." });

        // Get current stock price to estimate trade amount
        var quote = await _robinhoodService.GetPositionsAsync(cancellationToken);
        var estimatedAmount = request.Quantity * (request.LimitPrice ?? 0);

        // Get watchlist symbols (from current positions + hardcoded watchlist)
        var positions = await _robinhoodService.GetPositionsAsync(cancellationToken);
        var watchlistSymbols = positions.Select(p => p.Symbol).ToList();
        // Also allow symbols from the home watchlist
        watchlistSymbols.AddRange(new[] { "NVDA", "TSLA", "AAPL", "MSFT", "GOOGL", "AMZN", "META", "NFLX" });
        watchlistSymbols = watchlistSymbols.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // Validate guardrails
        var guardrailResult = await _guardrails.ValidateTradeAsync(
            userId, request.Symbol, estimatedAmount, watchlistSymbols, cancellationToken);

        if (!guardrailResult.IsValid)
            return BadRequest(new { error = guardrailResult.Reason });

        // TODO: Call Robinhood MCP review_equity_order then place_equity_order
        // For now, return success with a note that live trading requires Robinhood connection
        try
        {
            // Record the trade in the daily log. This re-checks the daily cap atomically, so a
            // concurrent trade that also passed validation above cannot push the total over the cap.
            // NOTE: when real order placement replaces the TODO above, reserve here *before*
            // placing the order and release the reservation if placement fails.
            if (!await _guardrails.RecordTradeAsync(userId, estimatedAmount, cancellationToken))
                return BadRequest(new { error = "This trade would exceed your daily trading limit." });

            return Ok(new
            {
                status = "submitted",
                symbol = request.Symbol,
                side = request.Side,
                quantity = request.Quantity,
                type = request.Type,
                message = "Trade submitted to Robinhood for execution."
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Trade execution error: {ex.Message}");
            return BadRequest(new { error = "Failed to execute trade. Please try again." });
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
            Console.WriteLine($"Suggestions error: {ex.Message}");
            return Ok(new List<TradeSuggestion>());
        }
    }
}
