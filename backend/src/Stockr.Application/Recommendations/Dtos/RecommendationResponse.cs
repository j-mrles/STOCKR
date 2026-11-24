using System.Text.Json;
using Stockr.Domain.Trading;

namespace Stockr.Application.Recommendations.Dtos;

public record RecommendationResponse(
    int Id,
    string Symbol,
    string Action,
    string Strength,
    string Evidence,
    string Reasoning,
    string RiskLevel,
    double? CompositeScore,
    DateTime GeneratedAt,
    DateTime ExpiresAt,
    IndicatorDataDto? IndicatorData
)
{
    public static RecommendationResponse FromEntity(TradeRecommendation rec) =>
        new(
            rec.Id,
            rec.Symbol,
            rec.Action,
            rec.Strength,
            rec.Evidence,
            rec.Reasoning,
            rec.RiskLevel,
            rec.CompositeScore,
            rec.GeneratedAt,
            rec.ExpiresAt,
            rec.IndicatorsJson != null
                ? JsonSerializer.Deserialize<IndicatorDataDto>(rec.IndicatorsJson)
                : null
        );
}
