using Stockr.Application.Robinhood.Dtos;

namespace Stockr.Application.Robinhood.Abstractions;

public interface IRobinhoodService
{
    Task<RobinhoodPortfolioDto?> GetPortfolioAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<RobinhoodPositionDto>> GetPositionsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<RobinhoodOrderDto>> GetOrdersAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<RobinhoodTradeDto>> GetTradeHistoryAsync(CancellationToken cancellationToken = default);
}
