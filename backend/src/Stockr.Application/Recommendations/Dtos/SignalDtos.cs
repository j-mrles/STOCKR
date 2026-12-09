using System.Text.Json.Serialization;

namespace Stockr.Application.Recommendations.Dtos;

public record IndicatorDataDto(
    [property: JsonPropertyName("rsi")] double? Rsi,
    [property: JsonPropertyName("macd")] double? Macd,
    [property: JsonPropertyName("macd_histogram")] double? MacdHistogram,
    [property: JsonPropertyName("macd_signal")] double? MacdSignal,
    [property: JsonPropertyName("bb_upper")] double? BbUpper,
    [property: JsonPropertyName("bb_middle")] double? BbMiddle,
    [property: JsonPropertyName("bb_lower")] double? BbLower,
    [property: JsonPropertyName("ema_20")] double? Ema20,
    [property: JsonPropertyName("ema_50")] double? Ema50,
    [property: JsonPropertyName("sma_50")] double? Sma50,
    [property: JsonPropertyName("sma_200")] double? Sma200,
    [property: JsonPropertyName("volume_zscore")] double? VolumeZscore,
    [property: JsonPropertyName("momentum_5d")] double? Momentum5d,
    [property: JsonPropertyName("momentum_20d")] double? Momentum20d,
    [property: JsonPropertyName("sentiment_score")] double? SentimentScore,
    // Shadow-mode sentiment comparison (both models scored; SentimentModel fed the composite).
    [property: JsonPropertyName("sentiment_vader")] double? SentimentVader = null,
    [property: JsonPropertyName("sentiment_finbert")] double? SentimentFinbert = null,
    [property: JsonPropertyName("sentiment_model")] string? SentimentModel = null
);

public record SymbolSignalDto(
    [property: JsonPropertyName("symbol")] string Symbol,
    [property: JsonPropertyName("signal")] string Signal,
    [property: JsonPropertyName("composite_score")] double? CompositeScore,
    [property: JsonPropertyName("indicators")] IndicatorDataDto? Indicators,
    [property: JsonPropertyName("reason")] string? Reason
);

public record SignalResponse(
    [property: JsonPropertyName("symbols")] List<SymbolSignalDto> Symbols
);
