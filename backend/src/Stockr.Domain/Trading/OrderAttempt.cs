namespace Stockr.Domain.Trading;

public class OrderAttempt
{
    public int Id { get; set; }
    public int RecommendationId { get; set; }
    public int UserId { get; set; }
    public string Symbol { get; set; } = string.Empty;

    /// <summary>
    /// Outcome of this order attempt.
    /// Valid values: "Placed", "PreflightFailed", "RobinhoodRejected", "Error"
    /// </summary>
    public string Outcome { get; set; } = string.Empty;

    public string? OrderId { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime AttemptedAt { get; set; }

    public static class Outcomes
    {
        public const string Placed = "Placed";
        public const string PreflightFailed = "PreflightFailed";
        public const string RobinhoodRejected = "RobinhoodRejected";
        public const string Error = "Error";
    }
}
