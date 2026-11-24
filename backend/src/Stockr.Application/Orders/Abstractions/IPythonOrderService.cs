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
/// Typed client interface for the Python auth_service POST /orders/execute endpoint.
/// </summary>
public interface IPythonOrderService
{
    Task<OrderExecutionResult> ExecuteOrderAsync(
        string symbol,
        decimal quantity,
        int userId,
        CancellationToken ct);
}
