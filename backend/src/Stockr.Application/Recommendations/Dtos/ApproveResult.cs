namespace Stockr.Application.Recommendations.Dtos;

/// <summary>
/// Result of an ApproveAndExecuteAsync call.
/// </summary>
public record ApproveResult(
    bool Success,
    bool NotFound,
    bool AlreadyExecuted,
    string? OrderId,
    string? ErrorMessage);
