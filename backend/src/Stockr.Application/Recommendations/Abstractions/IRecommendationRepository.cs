using Stockr.Domain.Trading;

namespace Stockr.Application.Recommendations.Abstractions;

public interface IRecommendationRepository
{
    Task<IReadOnlyList<TradeRecommendation>> GetActiveAsync(int userId, CancellationToken ct = default);
    Task AddAsync(TradeRecommendation recommendation, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
    Task<TradeRecommendation?> GetByIdAndUserAsync(int id, int userId, CancellationToken ct);
}
