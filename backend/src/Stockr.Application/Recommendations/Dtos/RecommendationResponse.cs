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
    public static RecommendationResponse FromEntity(TradeRecommendation rec)
    {
        IndicatorDataDto? indicatorData = null;
        if (rec.IndicatorsJson != null)
        {
            try
            {
                indicatorData = JsonSerializer.Deserialize<IndicatorDataDto>(rec.IndicatorsJson);
            }
            catch (JsonException)
            {
                // Malformed JSON: degrade gracefully, return null indicators
                indicatorData = null;
            }
        }
        return new(
            rec.Id, rec.Symbol, rec.Action, rec.Strength, rec.Evidence,
            rec.Reasoning, rec.RiskLevel, rec.CompositeScore,
            rec.GeneratedAt, rec.ExpiresAt, indicatorData);
    }
}
