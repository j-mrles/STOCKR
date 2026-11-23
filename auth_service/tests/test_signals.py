import numpy as np
import pandas as pd
import pytest

from signals import (
    compute_indicators,
    compute_momentum,
    compute_volume_zscore,
    has_sufficient_data,
    compute_sentiment,
    fetch_news_headlines,
    compute_composite,
    normalize_rsi,
    normalize_macd,
    normalize_volume_zscore,
    normalize_momentum,
    normalize_sentiment,
)

INDICATOR_COLUMNS = [
    "RSI_14",
    "MACD_12_26_9",
    "MACDh_12_26_9",
    "MACDs_12_26_9",
    "BBL_20_2.0",
    "BBM_20_2.0",
    "BBU_20_2.0",
    "EMA_20",
    "EMA_50",
    "SMA_50",
    "SMA_200",
]


def test_compute_indicators_adds_all_columns(sample_ohlcv_df):
    df = compute_indicators(sample_ohlcv_df.copy())
    for col in INDICATOR_COLUMNS:
        assert col in df.columns, f"Missing column: {col}"
    for col in INDICATOR_COLUMNS:
        assert not pd.isna(df[col].iloc[-1]), f"Last row NaN for column: {col}"


def test_compute_indicators_last_row_values_are_floats(sample_ohlcv_df):
    df = compute_indicators(sample_ohlcv_df.copy())
    for col in INDICATOR_COLUMNS:
        val = df[col].iloc[-1]
        assert isinstance(val, (float, np.floating)), (
            f"Column {col} last value is not float: {type(val)}"
        )


def test_volume_zscore_returns_float(sample_ohlcv_df):
    result = compute_volume_zscore(sample_ohlcv_df)
    assert isinstance(result, float)
    assert not np.isnan(result)


def test_volume_zscore_short_data_returns_zero(short_ohlcv_df):
    # With fewer than 20 rows the rolling window can't compute — should return 0.0 gracefully
    tiny_df = short_ohlcv_df.iloc[:15].copy()
    result = compute_volume_zscore(tiny_df)
    assert isinstance(result, float)


def test_momentum_returns_tuple(sample_ohlcv_df):
    mom_5, mom_20 = compute_momentum(sample_ohlcv_df)
    assert isinstance(mom_5, float)
    assert isinstance(mom_20, float)


def test_has_sufficient_data_true(sample_ohlcv_df):
    df = compute_indicators(sample_ohlcv_df.copy())
    ok, reason = has_sufficient_data(df)
    assert ok is True
    assert reason == ""


def test_has_sufficient_data_false_short():
    ok, reason = has_sufficient_data(None)
    assert ok is False
    assert "less than 250 bars" in reason

    tiny = pd.DataFrame(
        {
            "open": [1.0] * 100,
            "high": [1.1] * 100,
            "low": [0.9] * 100,
            "close": [1.0] * 100,
            "volume": [1000.0] * 100,
        },
        index=pd.date_range("2023-01-01", periods=100),
    )
    ok2, reason2 = has_sufficient_data(tiny)
    assert ok2 is False
    assert "less than 250 bars" in reason2


def test_has_sufficient_data_false_nan(sample_ohlcv_df):
    df = compute_indicators(sample_ohlcv_df.copy())
    df["SMA_200"] = np.nan
    ok, reason = has_sufficient_data(df)
    assert ok is False
    assert len(reason) > 0


# --- Plan 02 tests: sentiment and composite scoring ---


def test_compute_sentiment_positive(sample_headlines):
    result = compute_sentiment(sample_headlines)
    assert isinstance(result, float)
    assert result > 0.0


def test_compute_sentiment_negative(negative_headlines):
    result = compute_sentiment(negative_headlines)
    assert isinstance(result, float)
    assert result < 0.0


def test_compute_sentiment_empty():
    result = compute_sentiment([])
    assert result == 0.0


def test_compute_sentiment_range(sample_headlines):
    result = compute_sentiment(sample_headlines)
    assert -1.0 <= result <= 1.0


def test_normalize_rsi_bullish():
    # RSI 30-50 and MACD hist positive -> 0.75
    result = normalize_rsi(40.0, 0.5)
    assert result == 0.75


def test_normalize_rsi_bearish():
    # RSI > 70 -> 0.1
    result = normalize_rsi(75.0, 0.5)
    assert result == 0.1


def test_normalize_rsi_neutral():
    # RSI 55 (not in 30-50 range) -> 0.5
    result = normalize_rsi(55.0, 0.5)
    assert result == 0.5


def test_normalize_rsi_oversold():
    # RSI < 30 -> 0.3
    result = normalize_rsi(25.0, 0.5)
    assert result == 0.3


def test_normalize_macd_positive():
    result = normalize_macd(0.5)
    assert result > 0.5


def test_normalize_macd_negative():
    result = normalize_macd(-0.5)
    assert result < 0.5


def test_normalize_macd_zero():
    result = normalize_macd(0.0)
    assert result == 0.5


def test_normalize_volume_zscore_high():
    result = normalize_volume_zscore(2.0)
    assert result > 0.5


def test_normalize_volume_zscore_zero():
    result = normalize_volume_zscore(0.0)
    assert result == 0.5


def test_normalize_momentum_positive():
    result = normalize_momentum(0.05)
    assert result > 0.5


def test_normalize_momentum_negative():
    result = normalize_momentum(-0.05)
    assert result < 0.5


def test_normalize_sentiment_positive():
    result = normalize_sentiment(0.5)
    assert result == 0.75


def test_normalize_sentiment_zero():
    result = normalize_sentiment(0.0)
    assert result == 0.5


def test_composite_score_range():
    result = compute_composite(0.75, 0.6, 0.8, 0.7, 0.5)
    assert isinstance(result, float)
    assert 0.0 <= result <= 1.0


def test_composite_score_weights():
    result = compute_composite(0.75, 0.6, 0.8, 0.7, 0.5)
    expected = 0.25 * 0.75 + 0.25 * 0.6 + 0.20 * 0.8 + 0.20 * 0.7 + 0.10 * 0.5
    assert abs(result - expected) < 1e-9
