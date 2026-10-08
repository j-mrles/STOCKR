using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.AddWatchlistItem;
using Stockr.Application.Watchlist.GetWatchlist;
using Stockr.Application.Watchlist.RemoveWatchlistItem;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WatchlistController : ControllerBase
{
    private readonly ICommandDispatcher _dispatcher;

    public WatchlistController(ICommandDispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    private int GetUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<string>>> GetWatchlist(CancellationToken ct)
    {
        var symbols = await _dispatcher
            .DispatchAsync<GetWatchlistQuery, IReadOnlyList<string>>(
                new GetWatchlistQuery(GetUserId()), ct);
        return Ok(symbols);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AddToWatchlist(
        [FromBody] AddWatchlistRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request?.Symbol))
            return BadRequest("Symbol is required.");

        if (!System.Text.RegularExpressions.Regex.IsMatch(request.Symbol, @"^[A-Za-z0-9.]{1,10}$"))
            return BadRequest("Invalid symbol format.");

        await _dispatcher.DispatchAsync<AddWatchlistItemCommand, bool>(
            new AddWatchlistItemCommand(GetUserId(), request.Symbol), ct);

        return StatusCode(StatusCodes.Status201Created);
    }

    [HttpDelete("{symbol}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RemoveFromWatchlist(string symbol, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(symbol) ||
            !System.Text.RegularExpressions.Regex.IsMatch(symbol, @"^[A-Za-z0-9.]{1,10}$"))
            return BadRequest("Invalid symbol format.");

        await _dispatcher.DispatchAsync<RemoveWatchlistItemCommand, bool>(
            new RemoveWatchlistItemCommand(GetUserId(), symbol), ct);

        return NoContent();
    }
}

public sealed class AddWatchlistRequest
{
    public string Symbol { get; init; } = string.Empty;
}
