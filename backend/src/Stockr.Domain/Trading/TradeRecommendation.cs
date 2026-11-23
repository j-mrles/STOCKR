namespace Stockr.Domain.Trading;

public class TradeRecommendation
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;      // "buy" or "sell"
    public double Quantity { get; set; }
    public string Status { get; set; } = "Pending";        // Pending, Approved, Rejected, Executed, Expired
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
