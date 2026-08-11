using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Robinhood.Dtos;

namespace Stockr.Api.Controllers;

/// <summary>
/// Dev-only endpoint for syncing Robinhood data via Claude Code MCP.
/// Only available when ASPNETCORE_ENVIRONMENT=Development.
/// </summary>
[ApiController]
[Route("api/dev")]
public class DevSyncController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    private static RobinhoodPortfolioDto? _syncedPortfolio;
    private static List<RobinhoodPositionDto> _syncedPositions = new();
    private static List<RobinhoodOrderDto> _syncedOrders = new();
    private static List<RobinhoodTradeDto> _syncedTrades = new();
    private static DateTime? _lastSyncedAt;

    public DevSyncController(IWebHostEnvironment env)
    {
        _env = env;
    }

    [HttpPost("sync")]
    public ActionResult Sync([FromBody] DevSyncPayload payload)
    {
        if (!_env.IsDevelopment())
            return NotFound();

        if (payload.Portfolio is not null)
            _syncedPortfolio = payload.Portfolio;
        if (payload.Positions is not null)
            _syncedPositions = payload.Positions;
        if (payload.Orders is not null)
            _syncedOrders = payload.Orders;
        if (payload.Trades is not null)
            _syncedTrades = payload.Trades;

        _lastSyncedAt = DateTime.UtcNow;

        return Ok(new
        {
            status = "synced",
            syncedAt = _lastSyncedAt,
            portfolio = _syncedPortfolio is not null,
            positions = _syncedPositions.Count,
            orders = _syncedOrders.Count,
            trades = _syncedTrades.Count
        });
    }

    [HttpGet("sync/status")]
    public ActionResult SyncStatus()
    {
        if (!_env.IsDevelopment())
            return NotFound();

        return Ok(new
        {
            synced = _lastSyncedAt is not null,
            syncedAt = _lastSyncedAt,
            positions = _syncedPositions.Count
        });
    }

    [HttpGet("sync/portfolio")]
    public ActionResult GetPortfolio()
    {
        if (!_env.IsDevelopment())
            return NotFound();
        return Ok(_syncedPortfolio ?? new RobinhoodPortfolioDto(0, 0, 0, 0));
    }

    [HttpGet("sync/positions")]
    public ActionResult GetPositions()
    {
        if (!_env.IsDevelopment())
            return NotFound();
        return Ok(_syncedPositions);
    }

    [HttpGet("sync/orders")]
    public ActionResult GetOrders()
    {
        if (!_env.IsDevelopment())
            return NotFound();
        return Ok(_syncedOrders);
    }

    [HttpGet("sync/trades")]
    public ActionResult GetTrades()
    {
        if (!_env.IsDevelopment())
            return NotFound();
        return Ok(_syncedTrades);
    }

    [HttpPost("request-sync")]
    public ActionResult RequestSync()
    {
        if (!_env.IsDevelopment())
            return NotFound();

        _syncRequested = true;
        _syncRequestedAt = DateTime.UtcNow;
        return Ok(new { requested = true, message = "Sync requested. Claude Code will pick this up." });
    }

    [HttpGet("request-sync/pending")]
    public ActionResult IsSyncPending()
    {
        if (!_env.IsDevelopment())
            return NotFound();

        return Ok(new { pending = _syncRequested, requestedAt = _syncRequestedAt });
    }

    [HttpPost("request-sync/clear")]
    public ActionResult ClearSyncRequest()
    {
        if (!_env.IsDevelopment())
            return NotFound();

        _syncRequested = false;
        return Ok(new { cleared = true });
    }

    private static bool _syncRequested;
    private static DateTime? _syncRequestedAt;

    // Static accessors for RobinhoodController to read dev sync data
    public static RobinhoodPortfolioDto? GetSyncedPortfolio() => _syncedPortfolio;
    public static List<RobinhoodPositionDto> GetSyncedPositions() => _syncedPositions;
    public static List<RobinhoodOrderDto> GetSyncedOrders() => _syncedOrders;
    public static List<RobinhoodTradeDto> GetSyncedTrades() => _syncedTrades;

    public record DevSyncPayload(
        RobinhoodPortfolioDto? Portfolio,
        List<RobinhoodPositionDto>? Positions,
        List<RobinhoodOrderDto>? Orders,
        List<RobinhoodTradeDto>? Trades
    );
}
