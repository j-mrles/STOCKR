import pytest
import numpy as np
import pandas as pd
from datetime import datetime, timedelta


@pytest.fixture
def sample_ohlcv_df():
    """300 rows of synthetic OHLCV data with DatetimeIndex, trending upward ~100->120."""
    np.random.seed(42)
    n = 300
    dates = pd.date_range(start="2023-01-01", periods=n, freq="D")
    close = np.linspace(100, 120, n) + np.random.randn(n) * 0.5
    open_ = close + np.random.randn(n) * 0.3
    high = np.maximum(close, open_) + np.abs(np.random.randn(n)) * 0.5
    low = np.minimum(close, open_) - np.abs(np.random.randn(n)) * 0.5
    volume = np.abs(np.random.randn(n) * 1_000_000 + 5_000_000)
    df = pd.DataFrame(
        {"open": open_, "high": high, "low": low, "close": close, "volume": volume},
        index=dates,
    )
    df.index = pd.DatetimeIndex(df.index)
    return df


@pytest.fixture
def short_ohlcv_df():
    """100 rows — triggers insufficient_data path."""
    np.random.seed(42)
    n = 100
    dates = pd.date_range(start="2023-01-01", periods=n, freq="D")
    close = np.linspace(100, 110, n) + np.random.randn(n) * 0.5
    open_ = close + np.random.randn(n) * 0.3
    high = np.maximum(close, open_) + np.abs(np.random.randn(n)) * 0.5
    low = np.minimum(close, open_) - np.abs(np.random.randn(n)) * 0.5
    volume = np.abs(np.random.randn(n) * 1_000_000 + 5_000_000)
    df = pd.DataFrame(
        {"open": open_, "high": high, "low": low, "close": close, "volume": volume},
        index=dates,
    )
    df.index = pd.DatetimeIndex(df.index)
    return df


@pytest.fixture
def sample_headlines():
    """Positive headlines about Apple for sentiment testing."""
    return [
        "Apple beats Q4 earnings expectations with record iPhone sales",
        "AAPL stock surges on strong revenue guidance",
        "Market analysts upgrade Apple to buy rating",
    ]


@pytest.fixture
def negative_headlines():
    """Negative headlines for sentiment testing."""
    return [
        "Company faces massive lawsuit over data breach",
        "Stock plummets after earnings miss",
        "CEO resigns amid accounting scandal",
    ]


@pytest.fixture
def mock_marketstack_response():
    """Dict matching MarketStack API shape with 250+ records."""
    base_date = datetime(2023, 1, 1)
    records = []
    price = 100.0
    for i in range(260):
        date = base_date + timedelta(days=i)
        price += np.random.randn() * 0.5
        records.append(
            {
                "date": date.strftime("%Y-%m-%dT00:00:00+0000"),
                "open": round(price + 0.1, 2),
                "high": round(price + 0.5, 2),
                "low": round(price - 0.5, 2),
                "close": round(price, 2),
                "volume": 5_000_000.0,
            }
        )
    return {"data": records}
