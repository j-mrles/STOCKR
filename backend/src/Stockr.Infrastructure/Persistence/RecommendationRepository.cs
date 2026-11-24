using Microsoft.EntityFrameworkCore;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Persistence;

public sealed class RecommendationRepository : IRecommendationRepository
{
    private readonly StockrDbContext _dbContext;

    public RecommendationRepository(StockrDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<TradeRecommendation>> GetActiveAsync(int userId, CancellationToken ct = default)
    {
        return await _dbContext.TradeRecommendations
            .Where(r => r.UserId == userId
                     && r.ExpiresAt > DateTime.UtcNow
                     && r.Status == "Active")
            .OrderByDescending(r => r.CompositeScore)
            .ToListAsync(ct);
    }

    public async Task AddAsync(TradeRecommendation recommendation, CancellationToken ct = default)
    {
        _dbContext.TradeRecommendations.Add(recommendation);
        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task<TradeRecommendation?> GetByIdAndUserAsync(int id, int userId, CancellationToken ct)
        => await _dbContext.TradeRecommendations
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, ct);
}
