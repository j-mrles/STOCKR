using Stockr.Domain.Trading;

namespace Stockr.Tests.Recommendations;

[Trait("Category", "Phase3")]
public class EvidenceQualityTests
{
    [Fact]
    public void HasNumericEvidence_WithNumber_ReturnsTrue()
        => Assert.True(TradeRecommendation.HasNumericEvidence("RSI at 34.2 suggests oversold"));

    [Fact]
    public void HasNumericEvidence_NoNumber_ReturnsFalse()
        => Assert.False(TradeRecommendation.HasNumericEvidence("The stock shows bearish signals"));

    [Fact]
    public void HasNumericEvidence_EmptyString_ReturnsFalse()
        => Assert.False(TradeRecommendation.HasNumericEvidence(string.Empty));

    [Fact]
    public void HasNumericEvidence_OnlyDigit_ReturnsTrue()
        => Assert.True(TradeRecommendation.HasNumericEvidence("5 signals detected"));

    [Fact]
    public void HasNumericEvidence_DecimalOnly_ReturnsTrue()
        => Assert.True(TradeRecommendation.HasNumericEvidence("MACD -0.5 crossover signal"));
}
