namespace Stockr.Application.Robinhood.Dtos;

public record RobinhoodPortfolioDto(
    double TotalValue,
    double BuyingPower,
    double DayChange,
    double DayChangePercent
);

public record RobinhoodPositionDto(
    string Symbol,
    double Quantity,
    double AverageCost,
    double CurrentPrice,
    double TotalValue,
    double PnL,
    double PnLPercent,
    double DayChange,
    double DayChangePercent
);

public record RobinhoodOrderDto(
    string Id,
    string Symbol,
    string Side,
    double Quantity,
    string Type,
    double? Price,
    string Status,
    string CreatedAt
);

public record RobinhoodTradeDto(
    string Symbol,
    string Side,
    double Quantity,
    double Price,
    double Total,
    string Date
);
