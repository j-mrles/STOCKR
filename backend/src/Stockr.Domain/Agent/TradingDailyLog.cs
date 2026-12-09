namespace Stockr.Domain.Agent;

public class TradingDailyLog
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public double TotalAmount { get; set; }
    public int TradeCount { get; set; }
}
