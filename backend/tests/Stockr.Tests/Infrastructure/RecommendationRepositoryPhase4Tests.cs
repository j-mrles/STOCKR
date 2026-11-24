using System.Text.Json;
using Moq;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Recommendations.Dtos;
using Stockr.Domain.Trading;

namespace Stockr.Tests.Infrastructure;

[Trait("Category", "Phase4")]
public class RecommendationRepositoryPhase4Tests
{
    [Fact]
    public void IndicatorDataDto_RoundTrips_ThroughJson()
    {
        // Arrange
        var original = new IndicatorDataDto(
            Rsi: 34.5,
            Macd: -0.0123,
            MacdHistogram: 0.005,
            MacdSignal: -0.017,
            BbUpper: 155.0,
            BbMiddle: 150.0,
            BbLower: 145.0,
            Ema20: 149.5,
            Ema50: 148.0,
            Sma50: 147.5,
            Sma200: 140.0,
            VolumeZscore: 1.23,
            Momentum5d: 0.012,
            Momentum20d: 0.045,
            SentimentScore: 0.65
        );

        // Act
        var json = JsonSerializer.Serialize(original);
        var deserialized = JsonSerializer.Deserialize<IndicatorDataDto>(json);

        // Assert
        Assert.NotNull(deserialized);
        Assert.Equal(original.Rsi, deserialized.Rsi);
        Assert.Equal(original.Macd, deserialized.Macd);
        Assert.Equal(original.MacdHistogram, deserialized.MacdHistogram);
        Assert.Equal(original.MacdSignal, deserialized.MacdSignal);
        Assert.Equal(original.BbUpper, deserialized.BbUpper);
        Assert.Equal(original.BbMiddle, deserialized.BbMiddle);
        Assert.Equal(original.BbLower, deserialized.BbLower);
        Assert.Equal(original.Ema20, deserialized.Ema20);
        Assert.Equal(original.Ema50, deserialized.Ema50);
        Assert.Equal(original.Sma50, deserialized.Sma50);
        Assert.Equal(original.Sma200, deserialized.Sma200);
        Assert.Equal(original.VolumeZscore, deserialized.VolumeZscore);
        Assert.Equal(original.Momentum5d, deserialized.Momentum5d);
        Assert.Equal(original.Momentum20d, deserialized.Momentum20d);
        Assert.Equal(original.SentimentScore, deserialized.SentimentScore);
    }

    [Fact]
    public void RecommendationResponse_FromEntity_PopulatesIndicatorData_WhenIndicatorsJsonIsNotNull()
    {
        // Arrange
        var indicators = new IndicatorDataDto(
            Rsi: 42.1,
            Macd: 0.005,
            MacdHistogram: 0.001,
            MacdSignal: 0.004,
            BbUpper: 200.0,
            BbMiddle: 195.0,
            BbLower: 190.0,
            Ema20: 194.0,
            Ema50: 193.0,
            Sma50: 192.0,
            Sma200: 185.0,
            VolumeZscore: 0.5,
            Momentum5d: 0.02,
            Momentum20d: 0.08,
            SentimentScore: 0.3
        );
        var json = JsonSerializer.Serialize(indicators);

        var entity = new TradeRecommendation
        {
            Id = 1,
            UserId = 1,
            Symbol = "AAPL",
            Side = "buy",
            Quantity = 1,
            Status = "Active",
            Action = "Buy",
            Strength = "Moderate",
            Evidence = "RSI at 42.1",
            Reasoning = "Bullish momentum observed.",
            RiskLevel = "Medium",
            CompositeScore = 0.65,
            GeneratedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(4),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IndicatorsJson = json
        };

        // Act
        var response = RecommendationResponse.FromEntity(entity);

        // Assert
        Assert.NotNull(response.IndicatorData);
        Assert.Equal(42.1, response.IndicatorData.Rsi);
        Assert.Equal(0.005, response.IndicatorData.Macd);
    }

    [Fact]
    public void RecommendationResponse_FromEntity_ReturnsNullIndicatorData_WhenIndicatorsJsonIsNull()
    {
        // Arrange
        var entity = new TradeRecommendation
        {
            Id = 2,
            UserId = 1,
            Symbol = "TSLA",
            Side = "hold",
            Quantity = 0,
            Status = "Active",
            Action = "Hold",
            Strength = "Weak",
            Evidence = "Volume Z-Score at 0.1",
            Reasoning = "No clear signal.",
            RiskLevel = "Low",
            CompositeScore = 0.4,
            GeneratedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(4),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IndicatorsJson = null
        };

        // Act
        var response = RecommendationResponse.FromEntity(entity);

        // Assert
        Assert.Null(response.IndicatorData);
    }

    [Fact]
    public async Task MockInfrastructureSmoke_IndicatorsJson_IsSetOnEntityBeforeAddAsync()
    {
        // NOTE: This is a mock infrastructure smoke test only.
        // It does NOT instantiate or exercise RecommendationService.
        // It verifies the Moq capturing callback mechanism and that IndicatorsJson
        // round-trips through the mock repository. If RecommendationService.AnalyzeAsync
        // were changed to omit setting IndicatorsJson, this test would still pass.
        // A real service-layer integration test should be added separately.

        // Arrange
        TradeRecommendation? capturedRec = null;

        var mockRepository = new Mock<IRecommendationRepository>();
        mockRepository
            .Setup(r => r.AddAsync(It.IsAny<TradeRecommendation>(), It.IsAny<CancellationToken>()))
            .Callback<TradeRecommendation, CancellationToken>((rec, _) => capturedRec = rec)
            .Returns(Task.CompletedTask);

        var indicators = new IndicatorDataDto(
            Rsi: 55.0,
            Macd: 0.02,
            MacdHistogram: 0.005,
            MacdSignal: 0.015,
            BbUpper: 300.0,
            BbMiddle: 295.0,
            BbLower: 290.0,
            Ema20: 294.0,
            Ema50: 293.0,
            Sma50: 292.0,
            Sma200: 280.0,
            VolumeZscore: 1.5,
            Momentum5d: 0.03,
            Momentum20d: 0.1,
            SentimentScore: 0.7
        );

        var expectedJson = JsonSerializer.Serialize(indicators);

        // Simulate what RecommendationService.AnalyzeAsync does:
        // After creating the rec and before calling AddAsync, it sets rec.IndicatorsJson
        var rec = new TradeRecommendation
        {
            UserId = 1,
            Symbol = "NVDA",
            Side = "buy",
            Quantity = 0,
            Status = "Active",
            Action = "Buy",
            Strength = "Strong",
            Evidence = "RSI at 55.0",
            Reasoning = "Strong upward momentum.",
            RiskLevel = "Medium",
            CompositeScore = 0.8,
            GeneratedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(4),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        rec.IndicatorsJson = JsonSerializer.Serialize(indicators);

        await mockRepository.Object.AddAsync(rec, CancellationToken.None);

        // Assert
        Assert.NotNull(capturedRec);
        Assert.NotNull(capturedRec.IndicatorsJson);
        var deserialized = JsonSerializer.Deserialize<IndicatorDataDto>(capturedRec.IndicatorsJson!);
        Assert.NotNull(deserialized);
        Assert.Equal(55.0, deserialized.Rsi);
        Assert.Equal(0.7, deserialized.SentimentScore);
    }
}
