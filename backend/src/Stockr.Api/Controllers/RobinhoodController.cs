using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RobinhoodController : ControllerBase
{
    private readonly IRobinhoodService _robinhoodService;

    public RobinhoodController(IRobinhoodService robinhoodService)
    {
        _robinhoodService = robinhoodService ?? throw new ArgumentNullException(nameof(robinhoodService));
    }

    [HttpGet("portfolio")]
    [ProducesResponseType(typeof(RobinhoodPortfolioDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RobinhoodPortfolioDto>> GetPortfolio(CancellationToken cancellationToken)
    {
        var portfolio = await _robinhoodService.GetPortfolioAsync(cancellationToken);
        if (portfolio is null)
            return Ok(new RobinhoodPortfolioDto(0, 0, 0, 0));
        return Ok(portfolio);
    }

    [HttpGet("positions")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodPositionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodPositionDto>>> GetPositions(CancellationToken cancellationToken)
    {
        var positions = await _robinhoodService.GetPositionsAsync(cancellationToken);
        return Ok(positions);
    }

    [HttpGet("orders")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodOrderDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodOrderDto>>> GetOrders(CancellationToken cancellationToken)
    {
        var orders = await _robinhoodService.GetOrdersAsync(cancellationToken);
        return Ok(orders);
    }

    [HttpGet("history")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodTradeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodTradeDto>>> GetTradeHistory(CancellationToken cancellationToken)
    {
        var history = await _robinhoodService.GetTradeHistoryAsync(cancellationToken);
        return Ok(history);
    }
}
