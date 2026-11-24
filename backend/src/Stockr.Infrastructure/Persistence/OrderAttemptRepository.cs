using Stockr.Application.Recommendations.Abstractions;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Persistence;

public sealed class OrderAttemptRepository : IOrderAttemptRepository
{
    private readonly StockrDbContext _context;

    public OrderAttemptRepository(StockrDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task AddAsync(OrderAttempt attempt, CancellationToken ct)
    {
        await _context.OrderAttempts.AddAsync(attempt, ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        await _context.SaveChangesAsync(ct);
    }
}
