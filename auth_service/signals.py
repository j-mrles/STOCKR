"""
Signal computation module for STOCKR.

Provides pure functions for OHLCV fetching, technical indicator computation,
volume z-score, price momentum, and data sufficiency guards.
"""
import math
import os
import re
import time
import logging
from datetime import datetime, timedelta, timezone

from vaderSentiment.vaderSentiment import SentimentIntensityAnalyzer

import pandas as pd
import numpy as np
import pandas_ta as ta  # pandas-ta-classic installs as pandas_ta via symlink
import requests

logger = logging.getLogger(__name__)

MARKETSTACK_BASE = os.environ.get("MARKETSTACK_BASE", "https://api.marketstack.com/v1")
THENEWSAPI_BASE = "https://api.thenewsapi.com/v1"
_analyzer = SentimentIntensityAnalyzer()  # Create once — lexicon loaded at construction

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
    except requests.exceptions.HTTPError as e:
        # T-02-01: Never log params (would expose access_key)
        logger.error(
            "MarketStack HTTP error for %s: status=%s",
            symbol, e.response.status_code if e.response else "unknown"
        )
        return None
    except Exception as e:
        # T-02-01: Never log params (would expose access_key)
        logger.error("MarketStack request failed for %s: %s", symbol, type(e).__name__)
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


def fetch_news_headlines(symbol: str, api_key: str) -> list[str]:
    """
    Fetch recent news headlines from TheNewsAPI for the given symbol.

    Returns a list of headline+description strings, or empty list on any error.
    T-02-04: Never log the api_token value; log only symbol name and article count.
    T-02-07: Return empty list if api_key is missing rather than sending unauthenticated request.
    """
    # T-02-07: Validate api_key is non-empty before making request
    if not api_key:
        logger.warning("THENEWSAPI_KEY missing; skipping news fetch for %s", symbol)
        return []

    since = (datetime.now(timezone.utc) - timedelta(hours=48)).strftime("%Y-%m-%dT%H:%M:%S")
    params = {
        "api_token": api_key,
        "search": symbol,
        "categories": "business",
        "language": "en",
        "published_after": since,
        "limit": 50,
    }
    try:
        resp = requests.get(f"{THENEWSAPI_BASE}/news/all", params=params, timeout=10)
        resp.raise_for_status()
        articles = resp.json().get("data", [])
        # T-02-04: Log only symbol name and article count — never the api_token
        logger.info("TheNewsAPI returned %d articles for %s", len(articles), symbol)
        return [
            f"{a.get('title', '')} {a.get('description', '')}".strip()
            for a in articles
        ]
    except Exception:
        # T-02-04: Never log params (would expose api_token)
        logger.warning("TheNewsAPI request failed for %s; using empty headlines", symbol)
        return []


def compute_sentiment(headlines: list[str]) -> float:
    """
    Return average VADER compound sentiment score for the given headlines.

    Returns 0.0 (neutral) for an empty list.
    Compound score range: -1.0 (most negative) to +1.0 (most positive).
    """
    if not headlines:
        return 0.0
    scores = [_analyzer.polarity_scores(h)["compound"] for h in headlines]
    return sum(scores) / len(scores)


def normalize_rsi(rsi: float, macd_hist: float) -> float:
    """
    Map RSI + MACD histogram to a [0, 1] opportunity score.

    Zone logic (locked decision):
      - RSI 30-50 AND MACD hist positive -> 0.75 (recovering with momentum = bullish)
      - RSI > 70                          -> 0.1  (overbought = bearish)
      - RSI < 30                          -> 0.3  (oversold, risky)
      - else                              -> 0.5  (neutral)
    """
    if pd.isna(rsi):
        return 0.5
    if 30 <= rsi <= 50 and macd_hist > 0:
        return 0.75
    if rsi > 70:
        return 0.1
    if rsi < 30:
        return 0.3
    return 0.5


def normalize_macd(macd_hist: float) -> float:
    """
    Map MACD histogram to [0, 1] using tanh scaling.

    0 = most bearish, 0.5 = neutral, 1 = most bullish.
    """
    if pd.isna(macd_hist):
        return 0.5
    return (math.tanh(macd_hist / 0.5) + 1) / 2


def normalize_volume_zscore(z: float) -> float:
    """
    Map volume z-score to [0, 1] by clamping to [-3, 3] and scaling.

    0 = very low volume, 0.5 = average, 1 = very high volume.
    """
    clamped = max(-3.0, min(3.0, z))
    return (clamped + 3.0) / 6.0


def normalize_momentum(mom_20: float) -> float:
    """
    Map 20-day momentum (rate of change) to [0, 1] by clamping to [-10%, +10%].

    0 = strong downtrend, 0.5 = flat, 1 = strong uptrend.
    """
    clamped = max(-0.10, min(0.10, mom_20))
    return (clamped + 0.10) / 0.20


def normalize_sentiment(compound: float) -> float:
    """
    Map VADER compound score [-1, 1] to [0, 1].

    0 = most negative, 0.5 = neutral, 1 = most positive.
    """
    return (compound + 1.0) / 2.0


def compute_composite(
    rsi_score: float,
    macd_score: float,
    vol_score: float,
    mom_score: float,
    sent_score: float,
) -> float:
    """
    Compute weighted composite opportunity score in [0.0, 1.0].

    Weights (locked decision):
      RSI(25%) + MACD(25%) + volume z-score(20%) + 20d momentum(20%) + sentiment(10%)
    """
    return (
        0.25 * rsi_score
        + 0.25 * macd_score
        + 0.20 * vol_score
        + 0.20 * mom_score
        + 0.10 * sent_score
    )
