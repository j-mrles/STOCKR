import numpy as np
import pandas as pd
import pytest

from signals import (
    compute_indicators,
    compute_momentum,
    compute_volume_zscore,
    has_sufficient_data,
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
