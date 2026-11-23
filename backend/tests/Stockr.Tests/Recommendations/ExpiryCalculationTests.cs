using Stockr.Domain.Trading;

namespace Stockr.Tests.Recommendations;

[Trait("Category", "Phase3")]
public class ExpiryCalculationTests
{
    // Helper: convert an Eastern time to UTC for test inputs
    private static DateTime MakeEasternUtc(int year, int month, int day, int hour, int minute = 0)
    {
        var easternZone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var localDt = new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(localDt, easternZone);
    }

    [Fact]
    public void GeneratedAt_10AM_ET_Monday_ExpiresAt_2PM_ET()
    {
        // 10 AM ET Monday: +4h = 2 PM, market closes 4 PM -> min is 2 PM
        var generatedAtUtc = MakeEasternUtc(2026, 11, 23, 10, 0); // Monday Nov 23 2026
        var expiresAt = TradeRecommendation.GetExpiresAt(generatedAtUtc);
        var expectedUtc = MakeEasternUtc(2026, 11, 23, 14, 0); // 2 PM ET
        Assert.Equal(expectedUtc, expiresAt);
    }

    [Fact]
    public void GeneratedAt_1PM_ET_Monday_ExpiresAt_4PM_ET()
    {
        // 1 PM ET Monday: +4h = 5 PM, market closes 4 PM -> min is 4 PM
        var generatedAtUtc = MakeEasternUtc(2026, 11, 23, 13, 0); // Monday Nov 23 2026
        var expiresAt = TradeRecommendation.GetExpiresAt(generatedAtUtc);
        var expectedUtc = MakeEasternUtc(2026, 11, 23, 16, 0); // 4 PM ET market close
        Assert.Equal(expectedUtc, expiresAt);
    }

    [Fact]
    public void GeneratedAt_4_30PM_ET_Monday_ExpiresAt_8_30PM_ET()
    {
        // 4:30 PM ET Monday: after market close, +4h applies
        var generatedAtUtc = MakeEasternUtc(2026, 11, 23, 16, 30); // Monday Nov 23 2026
        var expiresAt = TradeRecommendation.GetExpiresAt(generatedAtUtc);
        var expectedUtc = MakeEasternUtc(2026, 11, 23, 20, 30); // 8:30 PM ET
        Assert.Equal(expectedUtc, expiresAt);
    }

    [Fact]
    public void GeneratedAt_Noon_Saturday_ExpiresAt_4PM_Saturday()
    {
        // Noon Saturday: no market close applies, +4h
        var generatedAtUtc = MakeEasternUtc(2026, 11, 21, 12, 0); // Saturday Nov 21 2026
        var expiresAt = TradeRecommendation.GetExpiresAt(generatedAtUtc);
        var expectedUtc = MakeEasternUtc(2026, 11, 21, 16, 0); // 4 PM ET Saturday
        Assert.Equal(expectedUtc, expiresAt);
    }
}
