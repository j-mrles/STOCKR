using Stockr.Application.Recommendations.Dtos;
using Stockr.Domain.Trading;

namespace Stockr.Application.Recommendations.Abstractions;

public interface IRecommendationService
{
    Task<IReadOnlyList<TradeRecommendation>> AnalyzeAsync(int userId, CancellationToken ct = default);
    Task<IReadOnlyList<RecommendationResponse>> GetActiveRecommendationsAsync(int userId, CancellationToken ct = default);
}
