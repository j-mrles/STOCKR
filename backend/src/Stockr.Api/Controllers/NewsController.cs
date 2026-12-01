using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.News.Abstractions;
using Stockr.Application.News.Dtos;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NewsController : ControllerBase
{
    private readonly INewsService _newsService;

    public NewsController(INewsService newsService)
    {
        _newsService = newsService ?? throw new ArgumentNullException(nameof(newsService));
    }

    /// <summary>
    /// Returns AI-ranked general market news. Public — no auth required.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(NewsResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<NewsResult>> GetLatestNews(
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _newsService.GetGeneralNewsAsync(limit, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Returns news relevant to the given stock symbols, tagged per symbol.
    /// Public — pass ?symbols=AAPL,NVDA,TSLA. Users with identical watchlists share cached results.
    /// </summary>
    [HttpGet("portfolio")]
    [ProducesResponseType(typeof(NewsResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<NewsResult>> GetPortfolioNews(
        [FromQuery] string? symbols,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(symbols))
            return BadRequest(new { error = "symbols query parameter is required." });

        var symbolList = symbols
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToUpperInvariant())
            .Distinct()
            .Take(50)
            .ToList();

        if (symbolList.Count == 0)
            return BadRequest(new { error = "At least one valid symbol is required." });

        var result = await _newsService.GetPortfolioNewsAsync(symbolList, limit, cancellationToken);
        return Ok(result);
    }
}
