namespace Stockr.Application.Agent.Abstractions;

public record GuardrailResult(bool IsValid, string? Reason);

public interface ITradingGuardrails
{
    Task<GuardrailResult> ValidateTradeAsync(string symbol, double amount, List<string> watchlistSymbols, CancellationToken cancellationToken = default);
    Task RecordTradeAsync(string userId, double amount, CancellationToken cancellationToken = default);
}
