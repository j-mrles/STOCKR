using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;
using Stockr.Infrastructure.Robinhood;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RobinhoodController : ControllerBase
{
    private readonly IRobinhoodService _mcpService;
    private readonly RobinhoodDirectApiClient _directClient;
    private readonly IWebHostEnvironment _env;

    public RobinhoodController(IRobinhoodService mcpService, RobinhoodDirectApiClient directClient, IWebHostEnvironment env)
    {
        _mcpService = mcpService ?? throw new ArgumentNullException(nameof(mcpService));
        _directClient = directClient ?? throw new ArgumentNullException(nameof(directClient));
        _env = env;
    }

    [HttpGet("portfolio")]
    [ProducesResponseType(typeof(RobinhoodPortfolioDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RobinhoodPortfolioDto>> GetPortfolio(CancellationToken cancellationToken)
    {
        // Dev mode: try dev sync data first
        if (_env.IsDevelopment())
        {
            var devData = DevSyncController.GetSyncedPortfolio();
            if (devData is not null) return Ok(devData);
        }

        // Try direct API (user logged in with credentials)
        var directPortfolio = await _directClient.GetPortfolioAsync(cancellationToken);
        if (directPortfolio is not null) return Ok(directPortfolio);

        // Fallback to MCP client
        var portfolio = await _mcpService.GetPortfolioAsync(cancellationToken);
        if (portfolio is null)
            return Ok(new RobinhoodPortfolioDto(0, 0, 0, 0));
        return Ok(portfolio);
    }

    [HttpGet("positions")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodPositionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodPositionDto>>> GetPositions(CancellationToken cancellationToken)
    {
        if (_env.IsDevelopment())
        {
            var devData = DevSyncController.GetSyncedPositions();
            if (devData.Count > 0) return Ok(devData);
        }

        var directPositions = (await _directClient.GetPositionsAsync(cancellationToken)).ToList();
        if (directPositions.Count > 0) return Ok(directPositions);

        var positions = await _mcpService.GetPositionsAsync(cancellationToken);
        return Ok(positions);
    }

    [HttpGet("orders")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodOrderDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodOrderDto>>> GetOrders(CancellationToken cancellationToken)
    {
        if (_env.IsDevelopment())
        {
            var devData = DevSyncController.GetSyncedOrders();
            if (devData.Count > 0) return Ok(devData);
        }

        var orders = await _mcpService.GetOrdersAsync(cancellationToken);
        return Ok(orders);
    }

    [HttpGet("history")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodTradeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodTradeDto>>> GetTradeHistory(CancellationToken cancellationToken)
    {
        if (_env.IsDevelopment())
        {
            var devData = DevSyncController.GetSyncedTrades();
            if (devData.Count > 0) return Ok(devData);
        }

        var history = await _mcpService.GetTradeHistoryAsync(cancellationToken);
        return Ok(history);
    }
}
