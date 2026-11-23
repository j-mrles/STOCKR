using Stockr.Domain.Trading;

namespace Stockr.Tests.Recommendations;

[Trait("Category", "Phase3")]
public class RecommendationValidationTests
{
    // IsValidAction tests
    [Fact]
    public void IsValidAction_Buy_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidAction("Buy"));

    [Fact]
    public void IsValidAction_Hold_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidAction("Hold"));

    [Fact]
    public void IsValidAction_Sell_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidAction("Sell"));

    [Fact]
    public void IsValidAction_BUY_Uppercase_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidAction("BUY"));

    [Fact]
    public void IsValidAction_buy_Lowercase_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidAction("buy"));

    [Fact]
    public void IsValidAction_Empty_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidAction(string.Empty));

    // IsValidStrength tests
    [Fact]
    public void IsValidStrength_Strong_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidStrength("Strong"));

    [Fact]
    public void IsValidStrength_Moderate_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidStrength("Moderate"));

    [Fact]
    public void IsValidStrength_Weak_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidStrength("Weak"));

    [Fact]
    public void IsValidStrength_VeryStrong_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidStrength("Very Strong"));

    [Fact]
    public void IsValidStrength_STRONG_Uppercase_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidStrength("STRONG"));

    // IsValidRiskLevel tests
    [Fact]
    public void IsValidRiskLevel_Low_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidRiskLevel("Low"));

    [Fact]
    public void IsValidRiskLevel_Medium_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidRiskLevel("Medium"));

    [Fact]
    public void IsValidRiskLevel_High_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidRiskLevel("High"));

    [Fact]
    public void IsValidRiskLevel_Null_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidRiskLevel(null!));

    [Fact]
    public void IsValidRiskLevel_LOW_Uppercase_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidRiskLevel("LOW"));

    // IsValidReasoning tests
    [Fact]
    public void IsValidReasoning_ValidString_ReturnsTrue()
        => Assert.True(TradeRecommendation.IsValidReasoning("MACD crossover detected on AAPL"));

    [Fact]
    public void IsValidReasoning_WithNewline_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidReasoning("Buy AAPL\nbecause of signals"));

    [Fact]
    public void IsValidReasoning_WithCarriageReturn_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidReasoning("Buy AAPL\rbecause signals"));

    [Fact]
    public void IsValidReasoning_Empty_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidReasoning(string.Empty));

    [Fact]
    public void IsValidReasoning_Null_ReturnsFalse()
        => Assert.False(TradeRecommendation.IsValidReasoning(null!));
}
