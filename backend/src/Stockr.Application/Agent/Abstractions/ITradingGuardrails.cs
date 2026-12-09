namespace Stockr.Application.Agent.Abstractions;

public record GuardrailResult(bool IsValid, string? Reason);

public interface ITradingGuardrails
{
    /// <summary>
    /// Read-only pre-check of a trade for <paramref name="userId"/> (the numeric id string from
    /// ICurrentUserService): amount, per-trade cap, watchlist, and the user's daily cap.
    /// </summary>
    Task<GuardrailResult> ValidateTradeAsync(string userId, string symbol, double amount, List<string> watchlistSymbols, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds <paramref name="amount"/> to the user's daily total, but only if the new total stays
    /// within the daily cap. On relational providers this is a single conditional UPDATE, so two
    /// concurrent trades cannot both slip under the cap after passing validation.
    /// Returns false (and records nothing) when the cap would be exceeded.
    /// </summary>
    Task<bool> RecordTradeAsync(string userId, double amount, CancellationToken cancellationToken = default);
}
