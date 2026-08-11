using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RobinhoodController : ControllerBase
{
    private readonly IRobinhoodService _robinhoodService;
    private readonly IWebHostEnvironment _env;

    public RobinhoodController(IRobinhoodService robinhoodService, IWebHostEnvironment env)
    {
        _robinhoodService = robinhoodService ?? throw new ArgumentNullException(nameof(robinhoodService));
        _env = env;
    }

    [HttpGet("portfolio")]
    [ProducesResponseType(typeof(RobinhoodPortfolioDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RobinhoodPortfolioDto>> GetPortfolio(CancellationToken cancellationToken)
    {
        // In dev mode, try dev sync data first
        if (_env.IsDevelopment())
        {
            var devData = DevSyncController.GetSyncedPortfolio();
            if (devData is not null) return Ok(devData);
        }

        var portfolio = await _robinhoodService.GetPortfolioAsync(cancellationToken);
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

        var positions = await _robinhoodService.GetPositionsAsync(cancellationToken);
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

        var orders = await _robinhoodService.GetOrdersAsync(cancellationToken);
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

        var history = await _robinhoodService.GetTradeHistoryAsync(cancellationToken);
        return Ok(history);
    }
}
