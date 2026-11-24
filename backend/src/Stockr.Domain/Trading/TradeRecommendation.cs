using System.Text.RegularExpressions;

namespace Stockr.Domain.Trading;

public class TradeRecommendation
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Strength { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string Reasoning { get; set; } = string.Empty;
    public string RiskLevel { get; set; } = string.Empty;
    public double? CompositeScore { get; set; }
    public string? IndicatorsJson { get; set; }
    public string? OrderId { get; set; }
    public DateTime GeneratedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Calculates expiry time for a recommendation generated at a given UTC time.
    /// On weekdays before 4 PM ET market close: returns min(generatedAt + 4h, market close).
    /// Otherwise: returns generatedAt + 4h.
    /// </summary>
    public static DateTime GetExpiresAt(DateTime generatedAtUtc)
    {
        var easternZone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var generatedAtEt = TimeZoneInfo.ConvertTimeFromUtc(generatedAtUtc, easternZone);

        var plusFourHours = generatedAtUtc.AddHours(4);

        // Check if it's a weekday
        if (generatedAtEt.DayOfWeek != DayOfWeek.Saturday && generatedAtEt.DayOfWeek != DayOfWeek.Sunday)
        {
            // Market closes at 4 PM ET
            var marketCloseEt = new DateTime(generatedAtEt.Year, generatedAtEt.Month, generatedAtEt.Day, 16, 0, 0);

            if (generatedAtEt < marketCloseEt)
            {
                // Before market close: return whichever is sooner
                var marketCloseUtc = TimeZoneInfo.ConvertTimeToUtc(marketCloseEt, easternZone);
                return plusFourHours < marketCloseUtc ? plusFourHours : marketCloseUtc;
            }
        }

        // After market close or weekend: +4h
        return plusFourHours;
    }

    public static bool IsValidAction(string action) =>
        new[] { "Buy", "Hold", "Sell" }.Contains(action);

    public static bool IsValidStrength(string strength) =>
        new[] { "Strong", "Moderate", "Weak" }.Contains(strength);

    public static bool IsValidRiskLevel(string riskLevel) =>
        new[] { "Low", "Medium", "High" }.Contains(riskLevel);

    public static bool IsValidReasoning(string reasoning) =>
        !string.IsNullOrEmpty(reasoning) && !reasoning.Contains('\n') && !reasoning.Contains('\r');

    public static bool HasNumericEvidence(string evidence) =>
        Regex.IsMatch(evidence, @"\d");
}
