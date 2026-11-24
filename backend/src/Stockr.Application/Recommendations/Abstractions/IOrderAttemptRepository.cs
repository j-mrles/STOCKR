using Stockr.Domain.Trading;

namespace Stockr.Application.Recommendations.Abstractions;

/// <summary>
/// Repository for persisting OrderAttempt audit log entries.
/// </summary>
public interface IOrderAttemptRepository
{
    Task AddAsync(OrderAttempt attempt, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
