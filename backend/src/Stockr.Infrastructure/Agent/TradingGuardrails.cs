using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Auth.Abstractions;
using Stockr.Domain.Agent;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Agent;

public class TradingGuardrails : ITradingGuardrails
{
    private readonly StockrDbContext _dbContext;
    private readonly double _maxTradeAmount;
    private readonly double _maxDailyAmount;
    private readonly ICurrentUserService _currentUser;

    public TradingGuardrails(StockrDbContext dbContext, IConfiguration configuration, ICurrentUserService currentUser)
    {
        _dbContext = dbContext;
        _maxTradeAmount = double.TryParse(configuration["TradingGuardrails:MaxTradeAmount"], out var mta) ? mta : 500;
        _maxDailyAmount = double.TryParse(configuration["TradingGuardrails:MaxDailyAmount"], out var mda) ? mda : 2000;
        _currentUser = currentUser;
    }

    public async Task<GuardrailResult> ValidateTradeAsync(string symbol, double amount, List<string> watchlistSymbols, CancellationToken cancellationToken = default)
    {
        if (amount <= 0)
            return new GuardrailResult(false, "Trade amount must be positive.");

        if (amount > _maxTradeAmount)
            return new GuardrailResult(false, $"Trade amount ${amount:F2} exceeds the ${_maxTradeAmount:F0} per-trade limit.");

        if (!watchlistSymbols.Contains(symbol, StringComparer.OrdinalIgnoreCase))
            return new GuardrailResult(false, $"{symbol} is not on your watchlist. Add it to your watchlist before trading.");

        var today = DateTime.UtcNow.Date;
        var dailyLog = await _dbContext.TradingDailyLogs
            .FirstOrDefaultAsync(l => l.UserId == _currentUser.GetUserId() && l.Date == today, cancellationToken);

        var dailyTotal = (dailyLog?.TotalAmount ?? 0) + amount;
        if (dailyTotal > _maxDailyAmount)
            return new GuardrailResult(false, $"This trade would bring your daily total to ${dailyTotal:F2}, exceeding the ${_maxDailyAmount:F0} daily limit.");

        return new GuardrailResult(true, null);
    }

    public async Task RecordTradeAsync(double amount, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetUserId();
        var today = DateTime.UtcNow.Date;
        var dailyLog = await _dbContext.TradingDailyLogs
            .FirstOrDefaultAsync(l => l.UserId == userId && l.Date == today, cancellationToken);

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
    }
}
