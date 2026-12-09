namespace Stockr.Application.Orders.Abstractions;

/// <summary>
/// Result of an order execution attempt via the Python order service.
/// </summary>
public record OrderExecutionResult(
    bool Success,
    string? OrderId,
    string? ErrorMessage,
    bool IsTradabilityFailure,
    bool IsBrokerageRejection = false);

/// <summary>
/// Order sides accepted by the Python order service. Anything else (e.g. "hold") is not executable.
/// </summary>
public static class OrderSides
{
    public const string Buy = "buy";
    public const string Sell = "sell";

    public static bool IsExecutable(string? side) => side is Buy or Sell;
}

/// <summary>
/// Typed client interface for the Python auth_service POST /orders/execute endpoint.
/// The implementation must send the user's own Robinhood access token with the request —
/// the sidecar holds no session of its own.
/// </summary>
public interface IPythonOrderService
{
    /// <param name="side">Exactly <see cref="OrderSides.Buy"/> or <see cref="OrderSides.Sell"/>.</param>
    Task<OrderExecutionResult> ExecuteOrderAsync(
        string symbol,
        string side,
        decimal quantity,
        int userId,
        CancellationToken ct);
}
