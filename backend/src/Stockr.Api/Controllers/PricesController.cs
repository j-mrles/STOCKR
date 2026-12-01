using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PricesController : ControllerBase
{
    private readonly IPriceHistoryClient _priceHistoryClient;
    private readonly ILogger<PricesController> _logger;

    public PricesController(IPriceHistoryClient priceHistoryClient, ILogger<PricesController> logger)
    {
        _priceHistoryClient = priceHistoryClient;
        _logger = logger;
    }

    [HttpGet("{symbol}/history")]
    public async Task<IActionResult> GetHistory(
        string symbol,
        [FromQuery] string period = "1mo",
        [FromQuery] double? compositeScore = null,
        CancellationToken ct = default)
    {
        var allowed = new[] { "1d", "1w", "1mo", "1y", "max" };
        if (!allowed.Contains(period))
            return BadRequest(new { error = $"Invalid period '{period}'. Use: 1d, 1w, 1mo, 1y, max" });

        if (!System.Text.RegularExpressions.Regex.IsMatch(symbol, @"^[A-Z]{1,10}$"))
            return BadRequest(new { error = "Invalid symbol format." });

        try
        {
            var result = await _priceHistoryClient.GetHistoryAsync(symbol, period, compositeScore, ct);
            return Ok(result);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return NotFound(new { error = $"No price data for {symbol}" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch price history for {Symbol}", symbol);
            return StatusCode(502, new { error = "Price data unavailable" });
        }
    }

    [HttpGet("batch")]
    public async Task<IActionResult> GetBatchHistory(
        [FromQuery] string symbols,
        [FromQuery] string period = "1mo",
        [FromQuery] string? compositeScores = null,
        CancellationToken ct = default)
    {
        var allowed = new[] { "1d", "1w", "1mo", "1y", "max" };
        if (!allowed.Contains(period))
            return BadRequest(new { error = $"Invalid period '{period}'." });

        var symbolList = symbols
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToUpperInvariant())
            .ToList();

        if (symbolList.Count == 0 || symbolList.Count > 20)
            return BadRequest(new { error = "Provide 1–20 symbols." });

        if (symbolList.Any(s => !System.Text.RegularExpressions.Regex.IsMatch(s, @"^[A-Z]{1,10}$")))
            return BadRequest(new { error = "Invalid symbol format." });

        Dictionary<string, double>? scoreMap = null;
        if (!string.IsNullOrWhiteSpace(compositeScores))
        {
            var parts = compositeScores.Split(',');
            scoreMap = new Dictionary<string, double>();
            for (var i = 0; i < symbolList.Count && i < parts.Length; i++)
            {
                if (double.TryParse(parts[i], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var v))
                    scoreMap[symbolList[i]] = v;
            }
        }

        try
        {
            var results = await _priceHistoryClient.GetBatchHistoryAsync(symbolList, period, scoreMap, ct);
            return Ok(new { results });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch batch price history");
            return StatusCode(502, new { error = "Price data unavailable" });
        }
    }
}
