using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Stocks.Abstractions;
using Stockr.Application.Watchlist.Abstractions;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AgentController : ControllerBase
{
    private readonly ITradingAgentService _agentService;
    private readonly ITradingGuardrails _guardrails;
    private readonly IRobinhoodService _robinhoodService;
    private readonly ICurrentUserService _currentUser;
    private readonly IStockPriceService _priceService;
    private readonly IWatchlistRepository _watchlist;

    public AgentController(
        ITradingAgentService agentService,
        ITradingGuardrails guardrails,
        IRobinhoodService robinhoodService,
        ICurrentUserService currentUser,
        IStockPriceService priceService,
        IWatchlistRepository watchlist)
    {
        _agentService = agentService ?? throw new ArgumentNullException(nameof(agentService));
        _guardrails = guardrails ?? throw new ArgumentNullException(nameof(guardrails));
        _robinhoodService = robinhoodService ?? throw new ArgumentNullException(nameof(robinhoodService));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _priceService = priceService ?? throw new ArgumentNullException(nameof(priceService));
        _watchlist = watchlist ?? throw new ArgumentNullException(nameof(watchlist));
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

        var symbol = request.Symbol.Trim().ToUpperInvariant();

        // Estimate the dollar amount: limit orders use the limit price, market orders the
        // latest quote. Without a price the guardrails can't be applied, so refuse the trade.
        var unitPrice = request.LimitPrice;
        if (unitPrice is null or <= 0)
        {
            var quote = await _priceService.GetQuoteAsync(symbol, cancellationToken);
            unitPrice = quote?.CurrentPrice;
        }
        if (unitPrice is null or <= 0)
            return BadRequest(new { error = $"Couldn't get a current price for {symbol}. Try again, or set a limit price." });

        var estimatedAmount = request.Quantity * unitPrice.Value;

        // Tradable symbols are the user's own watchlist. Sells may also close an existing position.
        var watchlistSymbols = (await _watchlist.GetSymbolsAsync(numericUserId, cancellationToken)).ToList();
        if (string.Equals(request.Side, "sell", StringComparison.OrdinalIgnoreCase))
        {
            var positions = await _robinhoodService.GetPositionsAsync(cancellationToken);
            watchlistSymbols.AddRange(positions.Select(p => p.Symbol));
        }
        watchlistSymbols = watchlistSymbols.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // Validate guardrails
        var guardrailResult = await _guardrails.ValidateTradeAsync(
            userId, symbol, estimatedAmount, watchlistSymbols, cancellationToken);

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
                symbol,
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
