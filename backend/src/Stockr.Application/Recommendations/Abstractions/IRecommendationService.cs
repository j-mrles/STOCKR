using Stockr.Application.Recommendations.Dtos;
using Stockr.Domain.Trading;

namespace Stockr.Application.Recommendations.Abstractions;

public interface IRecommendationService
{
    Task<IReadOnlyList<TradeRecommendation>> AnalyzeAsync(int userId, CancellationToken ct = default);
    Task<IReadOnlyList<RecommendationResponse>> GetActiveRecommendationsAsync(int userId, CancellationToken ct = default);
    Task<bool> SetStatusAsync(int id, int userId, string status, CancellationToken ct);
    Task<ApproveResult> ApproveAndExecuteAsync(int id, int userId, CancellationToken ct);
    Task<MarketSummaryDto> GetMarketSummaryAsync(int userId, CancellationToken ct = default);
}
