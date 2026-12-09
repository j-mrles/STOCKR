using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Agent.Abstractions;
using Stockr.Domain.Agent;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Agent;

public class TradingGuardrails : ITradingGuardrails
{
    private readonly StockrDbContext _dbContext;
    private readonly double _maxTradeAmount;
    private readonly double _maxDailyAmount;

    public TradingGuardrails(StockrDbContext dbContext, IConfiguration configuration)
    {
        _dbContext = dbContext;
        _maxTradeAmount = double.TryParse(configuration["TradingGuardrails:MaxTradeAmount"], out var mta) ? mta : 500;
        _maxDailyAmount = double.TryParse(configuration["TradingGuardrails:MaxDailyAmount"], out var mda) ? mda : 2000;
    }

    public async Task<GuardrailResult> ValidateTradeAsync(string userId, string symbol, double amount, List<string> watchlistSymbols, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return new GuardrailResult(false, "A signed-in user is required to trade.");

        if (amount <= 0)
            return new GuardrailResult(false, "Trade amount must be positive.");

        if (amount > _maxTradeAmount)
            return new GuardrailResult(false, $"Trade amount ${amount:F2} exceeds the ${_maxTradeAmount:F0} per-trade limit.");

        if (!watchlistSymbols.Contains(symbol, StringComparer.OrdinalIgnoreCase))
            return new GuardrailResult(false, $"{symbol} is not on your watchlist. Add it to your watchlist before trading.");

        var today = DateTime.UtcNow.Date;
        var spentToday = await _dbContext.TradingDailyLogs
            .AsNoTracking()
            .Where(l => l.UserId == userId && l.Date == today)
            .Select(l => (double?)l.TotalAmount)
            .FirstOrDefaultAsync(cancellationToken) ?? 0;

        var dailyTotal = spentToday + amount;
        if (dailyTotal > _maxDailyAmount)
            return DailyLimitExceeded(dailyTotal);

        return new GuardrailResult(true, null);
    }

    public async Task<bool> RecordTradeAsync(string userId, double amount, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("userId is required.", nameof(userId));

        var today = DateTime.UtcNow.Date;

        if (_dbContext.Database.IsRelational())
            return await RecordAtomicAsync(userId, today, amount, cancellationToken);

        // Non-relational providers (EF InMemory in unit tests) can't run ExecuteUpdate;
        // fall back to read-modify-write with the same cap check.
        var dailyLog = await _dbContext.TradingDailyLogs
            .FirstOrDefaultAsync(l => l.UserId == userId && l.Date == today, cancellationToken);

        if ((dailyLog?.TotalAmount ?? 0) + amount > _maxDailyAmount)
            return false;

        if (dailyLog is not null)
        {
            dailyLog.TotalAmount += amount;
            dailyLog.TradeCount += 1;
        }
        else
        {
            _dbContext.TradingDailyLogs.Add(new TradingDailyLog
            {
                UserId = userId,
                Date = today,
                TotalAmount = amount,
                TradeCount = 1
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Ensures today's row exists (the unique (UserId, Date) index arbitrates concurrent inserts),
    /// then increments it with a single conditional UPDATE. The database re-checks the WHERE clause
    /// under the row lock, so concurrent trades serialize and the cap cannot be overshot.
    /// </summary>
    private async Task<bool> RecordAtomicAsync(string userId, DateTime today, double amount, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.TradingDailyLogs
            .AnyAsync(l => l.UserId == userId && l.Date == today, cancellationToken);

        if (!exists)
        {
            var seed = new TradingDailyLog { UserId = userId, Date = today, TotalAmount = 0, TradeCount = 0 };
            _dbContext.TradingDailyLogs.Add(seed);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another request inserted today's row first (unique index); use theirs.
            }
            finally
            {
                _dbContext.Entry(seed).State = EntityState.Detached;
            }
        }

        var max = _maxDailyAmount;
        var updated = await _dbContext.TradingDailyLogs
            .Where(l => l.UserId == userId && l.Date == today && l.TotalAmount + amount <= max)
            .ExecuteUpdateAsync(s => s
                .SetProperty(l => l.TotalAmount, l => l.TotalAmount + amount)
                .SetProperty(l => l.TradeCount, l => l.TradeCount + 1),
                cancellationToken);

        return updated == 1;
    }

    private GuardrailResult DailyLimitExceeded(double dailyTotal) =>
        new(false, $"This trade would bring your daily total to ${dailyTotal:F2}, exceeding the ${_maxDailyAmount:F0} daily limit.");
}
