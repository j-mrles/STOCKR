namespace Stockr.Application.Recommendations.Dtos;

public record MarketSummaryDto(
    string Summary,
    string GeneratedAt,
    int BullishCount,
    int BearishCount,
    int HoldCount
);
