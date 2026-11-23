"""
Signal computation module for STOCKR.

Provides pure functions for OHLCV fetching, technical indicator computation,
volume z-score, price momentum, and data sufficiency guards.
"""
import os
import re
import time
import logging
from datetime import datetime, timedelta

import pandas as pd
import numpy as np
import pandas_ta as ta  # pandas-ta-classic installs as pandas_ta via symlink
import requests

logger = logging.getLogger(__name__)

MARKETSTACK_BASE = os.environ.get("MARKETSTACK_BASE", "https://api.marketstack.com/v1")

# T-02-02: Validate symbol matches ^[A-Z]{1,10}$ before passing to external APIs
_SYMBOL_RE = re.compile(r"^[A-Z]{1,10}$")


def fetch_ohlcv(symbol: str, api_key: str, bars: int = 250) -> pd.DataFrame | None:
    """
    Fetch OHLCV daily bars from MarketStack.

    Returns a DataFrame with DatetimeIndex and columns
    (open, high, low, close, volume), or None if insufficient data or error.
    """
    # T-02-02: Validate symbol before use
    if not _SYMBOL_RE.match(symbol):
        raise ValueError(f"Invalid symbol format: {symbol!r}. Must match [A-Z]{{1,10}}.")

    date_from = (datetime.now() - timedelta(days=365)).strftime("%Y-%m-%d")
    params = {
        "access_key": api_key,
        "symbols": symbol,
        "limit": bars,
        "date_from": date_from,
        "sort": "ASC",
    }
    try:
        resp = requests.get(f"{MARKETSTACK_BASE}/eod", params=params, timeout=15)
        resp.raise_for_status()
        data = resp.json()
        records = data.get("data", [])
        if len(records) < bars:
            # T-02-01: Log symbol only, never the access_key param
            logger.info("MarketStack returned %d bars for %s (need %d)", len(records), symbol, bars)
            return None
        df = pd.DataFrame(records)
        # Use adj_close if available for split/dividend accuracy
        if "adj_close" in df.columns:
            df["close"] = df["adj_close"]
        df = df[["date", "open", "high", "low", "close", "volume"]].copy()
        df["date"] = pd.to_datetime(df["date"])
        df = df.set_index("date").sort_index()
        time.sleep(0.5)
        return df
    except Exception:
        # T-02-01: Never log params (would expose access_key)
        logger.error("MarketStack request failed for %s", symbol)
        return None


def compute_indicators(df: pd.DataFrame) -> pd.DataFrame:
    """
    Append 11 technical indicator columns to df using pandas-ta.

    Columns added: RSI_14, MACD_12_26_9, MACDh_12_26_9, MACDs_12_26_9,
    BBL_20_2.0, BBM_20_2.0, BBU_20_2.0, EMA_20, EMA_50, SMA_50, SMA_200.
    """
    df.ta.rsi(length=14, append=True)
    df.ta.macd(fast=12, slow=26, signal=9, append=True)
    df.ta.bbands(length=20, std=2, append=True)
    df.ta.ema(length=20, append=True)
    df.ta.ema(length=50, append=True)
    df.ta.sma(length=50, append=True)
    df.ta.sma(length=200, append=True)
    return df


def compute_volume_zscore(df: pd.DataFrame, window: int = 20) -> float:
    """
    Return the z-score of the latest bar's volume relative to a rolling window.
    Returns 0.0 if computation is not possible (insufficient data or zero std).
    """
    vol_mean = df["volume"].rolling(window).mean()
    vol_std = df["volume"].rolling(window).std()
    z_scores = (df["volume"] - vol_mean) / vol_std.replace(0, float("nan"))
    latest = z_scores.iloc[-1]
    return float(latest) if not pd.isna(latest) else 0.0


def compute_momentum(df: pd.DataFrame) -> tuple[float, float]:
    """
    Return (5-day rate of change, 20-day rate of change) for the latest bar.
    Returns 0.0 for a period when insufficient history exists.
    """
    roc_5 = df["close"].pct_change(5).iloc[-1]
    roc_20 = df["close"].pct_change(20).iloc[-1]
    mom_5 = float(roc_5) if not pd.isna(roc_5) else 0.0
    mom_20 = float(roc_20) if not pd.isna(roc_20) else 0.0
    return mom_5, mom_20


def has_sufficient_data(df: pd.DataFrame | None, min_bars: int = 250) -> tuple[bool, str]:
    """
    Guard: check df has at least min_bars rows and key indicators are computable.

    Returns (True, "") if data is sufficient, or (False, reason) otherwise.
    """
    if df is None or len(df) < min_bars:
        got = len(df) if df is not None else 0
        return False, f"less than {min_bars} bars available (got {got})"

    # Ensure indicators are computed before checking them
    if "SMA_200" not in df.columns:
        compute_indicators(df)

    if "SMA_200" in df.columns and pd.isna(df["SMA_200"].iloc[-1]):
        return False, "SMA_200 could not be computed (insufficient history)"

    for col in ("RSI_14", "MACD_12_26_9"):
        if col in df.columns and pd.isna(df[col].iloc[-1]):
            return False, "required indicators contain NaN in latest bar"

    return True, ""
