"""
Robinhood Auth Service — uses robin_stocks to handle the full login flow
including device approval and MFA. Returns bearer tokens to the C# backend.
"""
import datetime
import os
import re
import shutil
import tempfile
import logging
import threading
from contextlib import contextmanager
from concurrent.futures import ThreadPoolExecutor, as_completed
from typing import Iterator, Literal

import pandas as pd
import yfinance as yf
from fastapi import Depends, FastAPI, Header, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
import robin_stocks.robinhood as rh
from robin_stocks.robinhood import globals as rh_globals

from signals import (
    fetch_ohlcv,
    compute_indicators,
    compute_volume_zscore,
    compute_momentum,
    fetch_news_headlines,
    compute_sentiment,
    compute_sentiment_finbert,
    select_sentiment,
    normalize_rsi,
    normalize_macd,
    normalize_volume_zscore,
    normalize_momentum,
    normalize_sentiment,
    compute_composite,
    has_sufficient_data,
)

logger = logging.getLogger(__name__)

app = FastAPI(title="STOCKR Auth Service")

ALLOWED_ORIGINS = os.environ.get(
    "CORS_ORIGINS",
    "http://localhost:4200,http://localhost:5100"
).split(",")

app.add_middleware(
    CORSMiddleware,
    allow_origins=ALLOWED_ORIGINS,
    allow_methods=["POST", "GET"],
    allow_headers=["Content-Type", "Authorization", "X-Robinhood-Token"],
)


# --- Per-request Robinhood session isolation ---------------------------------
#
# robin_stocks keeps its auth state in module globals (a shared requests.Session
# and a LOGGED_IN flag). This service is therefore STATELESS: it never keeps a
# Robinhood session between requests. Every authenticated endpoint receives the
# calling user's Robinhood access token from the .NET API (looked up per-user in
# robinhood_tokens) and runs its Robinhood work inside `robinhood_session`, which
#   1. serialises all Robinhood work behind a process-wide lock, and
#   2. installs that user's token on the shared session for the duration of the
#      call, and always removes it again in a finally block,
# so one user's token can never be used for another user's request.

_RH_LOCK = threading.Lock()

# Robinhood OAuth access tokens are opaque/JWT-ish strings. Reject anything with
# whitespace or control characters to avoid header injection.
_TOKEN_PATTERN = re.compile(r"^[A-Za-z0-9\-._~+/=]{8,4096}$")


def _clear_robinhood_auth() -> None:
    """Remove any auth state from robin_stocks' global session."""
    rh.helper.set_login_state(False)
    rh_globals.SESSION.headers.pop("Authorization", None)


@contextmanager
def robinhood_session(access_token: str) -> Iterator[None]:
    """Run Robinhood calls as the owner of `access_token`, isolated from other users."""
    with _RH_LOCK:
        _clear_robinhood_auth()
        try:
            rh.helper.update_session("Authorization", f"Bearer {access_token}")
            rh.helper.set_login_state(True)
            yield
        finally:
            _clear_robinhood_auth()


def require_robinhood_token(
    authorization: str | None = Header(default=None),
    x_robinhood_token: str | None = Header(default=None),
) -> str:
    """
    FastAPI dependency: extract the caller's Robinhood access token from
    `X-Robinhood-Token: <token>` or `Authorization: Bearer <token>`.
    Responds 401 when no usable token was supplied.
    """
    token: str | None = None
    if x_robinhood_token:
        token = x_robinhood_token.strip()
    elif authorization:
        scheme, _, value = authorization.strip().partition(" ")
        if scheme.lower() == "bearer":
            token = value.strip()

    if not token or not _TOKEN_PATTERN.match(token):
        raise HTTPException(
            status_code=401,
            detail="Robinhood access token required (Authorization: Bearer <token>)",
        )
    return token


class LoginRequest(BaseModel):
    username: str
    password: str
    mfa_code: str | None = None


class LoginResponse(BaseModel):
    success: bool
    access_token: str | None = None
    refresh_token: str | None = None
    expires_in: int | None = None
    mfa_required: bool = False
    mfa_type: str | None = None
    message: str | None = None


# --- Signal endpoint models ---

class SignalRequest(BaseModel):
    symbols: list[str]


class IndicatorData(BaseModel):
    rsi: float | None
    macd: float | None
    macd_histogram: float | None
    macd_signal: float | None
    bb_upper: float | None
    bb_middle: float | None
    bb_lower: float | None
    ema_20: float | None
    ema_50: float | None
    sma_50: float | None
    sma_200: float | None
    volume_zscore: float | None
    momentum_5d: float | None
    momentum_20d: float | None
    sentiment_score: float | None
    # Shadow-mode comparison: both models are scored on every signal; sentiment_model
    # names the one that fed sentiment_score / composite_score.
    sentiment_vader: float | None = None
    sentiment_finbert: float | None = None
    sentiment_model: str | None = None


class SymbolSignal(BaseModel):
    symbol: str
    signal: str              # "ok" or "insufficient_data"
    composite_score: float | None
    indicators: IndicatorData | None
    reason: str | None


class SignalResponse(BaseModel):
    symbols: list[SymbolSignal]


# --- Order execution endpoint models ---

class ExecuteOrderRequest(BaseModel):
    symbol: str
    # Required and strictly "buy" | "sell" — anything else (e.g. "hold", "Buy")
    # is rejected with 422 before any Robinhood call.
    side: Literal["buy", "sell"]
    quantity: float = 1.0
    # user_id is informational (logging/audit). Identity for the Robinhood call
    # comes solely from the access token supplied in the request headers.
    user_id: int


class ExecuteOrderResponse(BaseModel):
    order_id: str
    status: str
    symbol: str
    quantity: float
    created_at: str


def _available_shares(inst: dict, positions: list | None) -> float:
    """Shares of `inst` held and not already committed to pending sells."""
    inst_url = inst.get("url")
    inst_id = inst.get("id")
    total = 0.0
    for pos in positions or []:
        if not pos:
            continue
        if (inst_url and pos.get("instrument") == inst_url) or (
            inst_id and pos.get("instrument_id") == inst_id
        ):
            qty = float(pos.get("quantity") or 0)
            held_for_sells = float(pos.get("shares_held_for_sells") or 0)
            total += max(qty - held_for_sells, 0.0)
    return total


@app.post("/orders/execute", response_model=ExecuteOrderResponse)
def execute_order(
    request: ExecuteOrderRequest,
    access_token: str = Depends(require_robinhood_token),
):
    """
    Place a market buy or sell order via Robinhood, as the user who owns
    the supplied access token.

    Performs a tradability preflight using rh.stocks.get_instruments_by_symbols,
    and for sells verifies the user holds at least `quantity` shares, before
    calling rh.orders.order_buy_market / order_sell_market. All Robinhood calls
    are wrapped in try/except to handle session expiry and None returns.

    Security mitigations:
      T-05-01: Symbol format validated with SYMBOL_PATTERN before any rh call.
      T-05-02: Explicit None check on order result raises 502 so .NET can record
               the failure in the OrderAttempt audit log.
    """
    # Step 1: Validate symbol format (T-05-01)
    # Validate the raw stripped input against SYMBOL_PATTERN so that lowercase
    # symbols ("aapl") are rejected before any Robinhood call, as required by the
    # threat model — callers must send canonical uppercase tickers.
    raw = request.symbol.strip()
    if not SYMBOL_PATTERN.match(raw):
        raise HTTPException(status_code=400, detail=f"invalid symbol format: {raw}")
    sym = raw  # already uppercase-validated by SYMBOL_PATTERN

    if request.quantity <= 0:
        raise HTTPException(status_code=400, detail="quantity must be positive")

    with robinhood_session(access_token):
        return _execute_order_locked(request, sym)


def _execute_order_locked(request: ExecuteOrderRequest, sym: str) -> ExecuteOrderResponse:
    """Body of execute_order; must run inside robinhood_session()."""
    # Step 2: Tradability preflight
    try:
        instruments = rh.stocks.get_instruments_by_symbols(sym)
    except Exception as e:
        logger.error("Preflight failed for %s: %s", sym, str(e))
        raise HTTPException(status_code=502, detail="preflight failed")

    if not instruments or instruments[0] is None:
        raise HTTPException(status_code=400, detail=f"instrument not found for {sym}")

    inst = instruments[0]
    if not (inst.get("tradability") == "tradable" and inst.get("tradeable") is True):
        reason = inst.get("rhs_tradability", "unknown")
        raise HTTPException(
            status_code=400,
            detail=f"{sym} is not currently tradable: {reason}",
        )

    # Step 3 (sells only): ownership preflight — never place a sell for shares
    # the user does not hold.
    if request.side == "sell":
        try:
            positions = rh.account.get_open_stock_positions()
        except Exception as e:
            logger.error("Position preflight failed for %s: %s", sym, str(e))
            raise HTTPException(status_code=502, detail="preflight failed")

        available = _available_shares(inst, positions)
        if available < request.quantity:
            raise HTTPException(
                status_code=400,
                detail=(
                    f"insufficient shares of {sym} to sell: "
                    f"holding {available:g}, requested {request.quantity:g}"
                ),
            )

    # Step 4: Place market order on the requested side (T-05-02)
    place = (
        rh.orders.order_sell_market if request.side == "sell"
        else rh.orders.order_buy_market
    )
    try:
        result = place(sym, request.quantity)
    except Exception as e:
        logger.error("Order placement (%s) failed for %s: %s", request.side, sym, str(e))
        raise HTTPException(status_code=502, detail="order placement failed")

    if result is None:
        raise HTTPException(
            status_code=502,
            detail=f"Robinhood returned no response for {sym}",
        )

    return ExecuteOrderResponse(
        order_id=result.get("id") or "",
        status=result.get("state") or "unknown",
        symbol=result.get("symbol") or sym,
        quantity=float(result.get("quantity") or request.quantity),
        created_at=result.get("created_at") or "",
    )


@app.get("/health")
def health():
    return {"status": "ok", "service": "stockr-auth"}


@app.post("/auth/login", response_model=LoginResponse)
def login(request: LoginRequest):
    """
    Login to Robinhood using robin_stocks.
    Handles device approval, SMS MFA, and all edge cases.

    Stateless: the tokens are returned to the caller (the .NET API stores them
    per user) and nothing is kept in this process. robin_stocks 3.x only returns
    the token dict when store_session=True, so the pickle is written to a
    throw-away per-call directory that is deleted afterwards, and the global
    session header it sets is cleared before the lock is released.
    """
    try:
        with _RH_LOCK:
            _clear_robinhood_auth()
            pickle_dir = tempfile.mkdtemp(prefix="rh-login-")
            try:
                # robin_stocks handles the full flow: device approval polling,
                # MFA challenges, etc.
                kwargs = {
                    "username": request.username,
                    "password": request.password,
                    "store_session": True,
                    "pickle_path": pickle_dir,
                }
                if request.mfa_code:
                    kwargs["mfa_code"] = request.mfa_code

                login_result = rh.login(**kwargs)
            finally:
                _clear_robinhood_auth()
                shutil.rmtree(pickle_dir, ignore_errors=True)

        if login_result is None:
            return LoginResponse(
                success=False,
                message="Login failed. Check your credentials."
            )

        # robin_stocks returns a dict with access_token on success
        if isinstance(login_result, dict) and "access_token" in login_result:
            return LoginResponse(
                success=True,
                access_token=login_result["access_token"],
                refresh_token=login_result.get("refresh_token"),
                expires_in=int(login_result.get("expires_in", 86400)),
                message="Logged in successfully."
            )

        # If it returned something else, it may need MFA
        return LoginResponse(
            success=False,
            mfa_required=True,
            mfa_type="sms",
            message="MFA code required. Check your phone."
        )

    except Exception as e:
        error_msg = str(e)

        # Check if it's an MFA prompt
        if "mfa" in error_msg.lower() or "code" in error_msg.lower():
            return LoginResponse(
                success=False,
                mfa_required=True,
                mfa_type="sms",
                message="MFA code required. Check your phone."
            )

        logger.error("Login failed for user %s: %s", request.username, error_msg)
        return LoginResponse(
            success=False,
            message="Login failed. Please check your credentials and try again."
        )


@app.post("/auth/logout")
def logout():
    """
    No-op kept for API compatibility. The service holds no Robinhood session,
    so there is nothing to tear down here — and it must never touch another
    user's session. Disconnecting a user is done by deleting their row in
    robinhood_tokens on the .NET side.
    """
    return {"success": True, "message": "Logged out."}


@app.get("/auth/portfolio")
def get_portfolio(access_token: str = Depends(require_robinhood_token)):
    """Get portfolio data for the user who owns the supplied access token."""
    with robinhood_session(access_token):
        return _get_portfolio_locked()


def _get_portfolio_locked():
    try:
        profile = rh.profiles.load_portfolio_profile()
        account = rh.profiles.load_account_profile()

        if profile is None:
            return {"error": "Not logged in"}

        equity = float(profile.get("equity", 0) or 0)
        prev_close = float(profile.get("adjusted_equity_previous_close", 0) or 0)
        buying_power = float(account.get("buying_power", 0) or 0) if account else 0

        return {
            "totalValue": equity,
            "buyingPower": buying_power,
            "dayChange": equity - prev_close,
            "dayChangePercent": ((equity - prev_close) / prev_close * 100) if prev_close > 0 else 0
        }
    except Exception as e:
        return {"error": str(e)}


@app.get("/auth/positions")
def get_positions(access_token: str = Depends(require_robinhood_token)):
    """Get equity positions for the user who owns the supplied access token."""
    with robinhood_session(access_token):
        return _get_positions_locked()


def _get_positions_locked():
    try:
        positions = rh.account.get_open_stock_positions()
        if not positions:
            return []

        result = []
        for pos in positions:
            quantity = float(pos.get("quantity", 0) or 0)
            if quantity <= 0:
                continue

            avg_cost = float(pos.get("average_buy_price", 0) or 0)

            # Get symbol from instrument
            instrument_url = pos.get("instrument", "")
            instrument = rh.stocks.get_instrument_by_url(instrument_url) if instrument_url else None
            symbol = instrument.get("symbol", "") if instrument else ""

            # Get current price
            current_price = 0.0
            if symbol:
                quote = rh.stocks.get_latest_price(symbol)
                if quote and quote[0]:
                    current_price = float(quote[0])

            total_value = quantity * current_price
            total_cost = quantity * avg_cost
            pnl = total_value - total_cost
            pnl_pct = (pnl / total_cost * 100) if total_cost > 0 else 0

            result.append({
                "symbol": symbol,
                "quantity": quantity,
                "averageCost": avg_cost,
                "currentPrice": current_price,
                "totalValue": total_value,
                "pnL": pnl,
                "pnLPercent": pnl_pct,
                "dayChange": 0,
                "dayChangePercent": 0
            })

        return result
    except Exception as e:
        return {"error": str(e)}


# --- Price history endpoint models ---

class PricePoint(BaseModel):
    time: int          # Unix timestamp seconds
    open: float | None
    high: float | None
    low: float | None
    close: float | None
    volume: float | None


class PredictionPoint(BaseModel):
    time: int
    close: float


class PriceHistoryResponse(BaseModel):
    symbol: str
    period: str
    prices: list[PricePoint]
    prediction: list[PredictionPoint]


def _compute_price_prediction(
    closes: list[float],
    last_ts: int,
    interval_seconds: int,
    n_forecast: int = 10,
    composite_score: float | None = None,
) -> list[PredictionPoint]:
    """
    Holt's double exponential smoothing projected n_forecast periods forward.

    Models both price level and trend separately, giving recent candles
    exponentially more weight than older ones (unlike OLS which weights all
    equally). composite_score (0–1) adjusts beta (trend sensitivity):
    >0.5 bullish → more trend momentum captured; <0.5 bearish → dampened.
    """
    if len(closes) < 5:
        return []

    recent = closes[-30:]

    # alpha: level smoothing — 0.3 means each new price gets 30% weight
    alpha = 0.3
    # beta: trend smoothing — composite_score shifts it ±0.15 around 0.2
    beta_base = 0.2
    if composite_score is not None:
        beta = beta_base + (composite_score - 0.5) * 0.3
        beta = max(0.05, min(0.5, beta))
    else:
        beta = beta_base

    # Initialise level and trend from first two observations
    level = recent[0]
    trend = recent[1] - recent[0]

    # Smooth over the full recent window
    for price in recent[1:]:
        prev_level = level
        level = alpha * price + (1 - alpha) * (level + trend)
        trend = beta * (level - prev_level) + (1 - beta) * trend

    # Project forward
    result: list[PredictionPoint] = []
    for i in range(1, n_forecast + 1):
        forecast_price = level + i * trend
        result.append(PredictionPoint(
            time=last_ts + interval_seconds * i,
            close=round(max(forecast_price, 0.01), 4),
        ))
    return result


@app.get("/prices/history", response_model=PriceHistoryResponse)
def get_price_history(
    symbol: str,
    period: str = "1mo",
    composite_score: float | None = None,
):
    """
    Return OHLCV price history + AI trend projection for a symbol.
    period: 1d (intraday 5m) | 1w (5d 30m) | 1mo (daily) | 1y (weekly) | max (monthly)
    """
    raw = symbol.strip()
    if not SYMBOL_PATTERN.match(raw):
        raise HTTPException(status_code=400, detail=f"invalid symbol format: {raw}")

    period_cfg = {
        "1d":  ("1d",  "5m",   300),
        "1w":  ("5d",  "30m",  1800),
        "1mo": ("1mo", "1d",   86400),
        "1y":  ("1y",  "1wk",  604800),
        "max": ("max", "1mo",  2592000),
    }
    if period not in period_cfg:
        raise HTTPException(status_code=400, detail=f"invalid period: {period}")

    yf_period, yf_interval, interval_secs = period_cfg[period]

    try:
        ticker = yf.Ticker(raw)
        df = ticker.history(period=yf_period, interval=yf_interval, auto_adjust=True)

        if df.empty or len(df) < 2:
            raise HTTPException(status_code=404, detail=f"no data for {raw}")

        df.columns = [c.lower() for c in df.columns]

        prices: list[PricePoint] = []
        for idx, row in df.iterrows():
            try:
                ts = int(pd.Timestamp(idx).timestamp())
            except Exception:
                continue

            def _f(col: str) -> float | None:
                v = row.get(col)
                return float(v) if v is not None and not pd.isna(v) else None

            prices.append(PricePoint(
                time=ts,
                open=_f("open"),
                high=_f("high"),
                low=_f("low"),
                close=_f("close"),
                volume=_f("volume"),
            ))

        closes = [p.close for p in prices if p.close is not None]
        last_ts = prices[-1].time if prices else 0
        prediction = _compute_price_prediction(
            closes, last_ts, interval_secs,
            n_forecast=10,
            composite_score=composite_score,
        )

        return PriceHistoryResponse(
            symbol=raw,
            period=period,
            prices=prices,
            prediction=prediction,
        )

    except HTTPException:
        raise
    except Exception as e:
        logger.error("Price history failed for %s: %s", raw, str(e))
        raise HTTPException(status_code=500, detail="failed to fetch price history")


def _fetch_one(symbol: str, period: str, composite_score: float | None) -> tuple[str, PriceHistoryResponse | None]:
    """Worker used by the batch endpoint — returns (symbol, result_or_None)."""
    try:
        period_cfg = {
            "1d":  ("1d",  "5m",   300),
            "1w":  ("5d",  "30m",  1800),
            "1mo": ("1mo", "1d",   86400),
            "1y":  ("1y",  "1wk",  604800),
            "max": ("max", "1mo",  2592000),
        }
        yf_period, yf_interval, interval_secs = period_cfg[period]
        ticker = yf.Ticker(symbol)
        df = ticker.history(period=yf_period, interval=yf_interval, auto_adjust=True)
        if df.empty or len(df) < 2:
            return symbol, None
        df.columns = [c.lower() for c in df.columns]
        prices: list[PricePoint] = []
        for idx, row in df.iterrows():
            try:
                ts = int(pd.Timestamp(idx).timestamp())
            except Exception:
                continue
            def _f(col: str, r=row) -> float | None:
                v = r.get(col)
                return float(v) if v is not None and not pd.isna(v) else None
            prices.append(PricePoint(
                time=ts, open=_f("open"), high=_f("high"),
                low=_f("low"), close=_f("close"), volume=_f("volume"),
            ))
        closes = [p.close for p in prices if p.close is not None]
        last_ts = prices[-1].time if prices else 0
        prediction = _compute_price_prediction(closes, last_ts, interval_secs, composite_score=composite_score)
        return symbol, PriceHistoryResponse(symbol=symbol, period=period, prices=prices, prediction=prediction)
    except Exception as e:
        logger.warning("Batch fetch failed for %s: %s", symbol, str(e))
        return symbol, None


@app.get("/prices/batch")
def get_price_history_batch(
    symbols: str,
    period: str = "1mo",
    composite_scores: str | None = None,
):
    """
    Fetch price history for multiple symbols concurrently.
    symbols: comma-separated tickers (max 20)
    composite_scores: optional comma-separated floats in same order as symbols
    Returns: { "results": { "AAPL": PriceHistoryResponse, ... } }
    """
    if period not in ("1d", "1w", "1mo", "1y", "max"):
        raise HTTPException(status_code=400, detail=f"invalid period: {period}")

    symbol_list = [s.strip().upper() for s in symbols.split(",") if s.strip()]
    if not symbol_list:
        raise HTTPException(status_code=400, detail="symbols must not be empty")
    if len(symbol_list) > 20:
        raise HTTPException(status_code=400, detail="max 20 symbols per batch")
    for sym in symbol_list:
        if not SYMBOL_PATTERN.match(sym):
            raise HTTPException(status_code=400, detail=f"invalid symbol format: {sym}")

    score_map: dict[str, float] = {}
    if composite_scores:
        raw_scores = composite_scores.split(",")
        for i, sym in enumerate(symbol_list):
            if i < len(raw_scores) and raw_scores[i].strip():
                try:
                    score_map[sym] = float(raw_scores[i].strip())
                except ValueError:
                    pass

    results: dict[str, PriceHistoryResponse] = {}
    with ThreadPoolExecutor(max_workers=min(len(symbol_list), 10)) as executor:
        futures = {
            executor.submit(_fetch_one, sym, period, score_map.get(sym)): sym
            for sym in symbol_list
        }
        for future in as_completed(futures):
            sym, data = future.result()
            if data is not None:
                results[sym] = data

    return {"results": results}


# --- News endpoint (yfinance; no API quota) ---

def _fetch_news_one(symbol: str, limit: int) -> list[dict]:
    try:
        items = yf.Ticker(symbol).news or []
    except Exception as e:
        logger.warning("News fetch failed for %s: %s", symbol, str(e))
        return []
    out = []
    for item in items[:limit]:
        c = item.get("content", item) or {}
        url = ((c.get("canonicalUrl") or {}).get("url")
               or (c.get("clickThroughUrl") or {}).get("url")
               or c.get("link"))
        title = c.get("title")
        if not title or not url:
            continue
        out.append({
            "symbol": symbol,
            "title": title,
            "summary": (c.get("summary") or c.get("description") or "")[:300],
            "source": (c.get("provider") or {}).get("displayName") or c.get("publisher") or "Yahoo Finance",
            "timestamp": c.get("pubDate") or c.get("displayTime") or "",
            "url": url,
        })
    return out


# --- Daily closes for recommendation outcome tracking -------------------------

DAILY_CLOSES_MAX_SYMBOLS = 50
DAILY_CLOSES_MAX_LOOKBACK_DAYS = 400


class DailyClose(BaseModel):
    date: str   # exchange-local trading date, YYYY-MM-DD
    close: float


class DailyClosesResponse(BaseModel):
    start: str
    closes: dict[str, list[DailyClose]]


def _daily_closes_one(symbol: str, start: str) -> tuple[str, list[DailyClose]]:
    try:
        df = yf.Ticker(symbol).history(start=start, interval="1d", auto_adjust=True)
    except Exception:
        logger.warning("Daily closes failed for %s", symbol)
        return symbol, []
    if df is None or df.empty:
        return symbol, []
    out: list[DailyClose] = []
    for idx, row in df.iterrows():
        close = row.get("Close")
        if close is None or pd.isna(close):
            continue
        out.append(DailyClose(date=pd.Timestamp(idx).date().isoformat(), close=float(close)))
    return symbol, out


@app.get("/prices/daily", response_model=DailyClosesResponse)
def get_daily_closes(symbols: str, start: str):
    """
    Split- and dividend-adjusted daily closes from `start` (YYYY-MM-DD) to today.

    Used by the API's outcome tracker to measure how each recommendation's stock
    moved versus the SPY benchmark. Symbols with no data return an empty list.
    """
    syms = sorted({s.strip().upper() for s in symbols.split(",") if s.strip()})
    if not syms:
        raise HTTPException(status_code=400, detail="symbols is required")
    if len(syms) > DAILY_CLOSES_MAX_SYMBOLS:
        raise HTTPException(status_code=400, detail=f"at most {DAILY_CLOSES_MAX_SYMBOLS} symbols")
    bad = [s for s in syms if not SYMBOL_PATTERN.match(s)]
    if bad:
        raise HTTPException(status_code=400, detail=f"invalid symbol: {bad[0]}")
    try:
        start_date = datetime.date.fromisoformat(start)
    except ValueError:
        raise HTTPException(status_code=400, detail="start must be YYYY-MM-DD")
    today = datetime.date.today()
    if start_date > today or (today - start_date).days > DAILY_CLOSES_MAX_LOOKBACK_DAYS:
        raise HTTPException(status_code=400, detail="start is out of range")

    closes: dict[str, list[DailyClose]] = {}
    with ThreadPoolExecutor(max_workers=min(8, len(syms))) as pool:
        for sym, rows in pool.map(lambda s: _daily_closes_one(s, start_date.isoformat()), syms):
            closes[sym] = rows
    return DailyClosesResponse(start=start_date.isoformat(), closes=closes)


@app.get("/news")
def get_news(symbols: str = "SPY,QQQ,DIA", limit: int = 10):
    """
    Latest news for comma-separated tickers (max 10), newest first, de-duplicated by URL.
    Returns: { "articles": [ {symbol, title, summary, source, timestamp, url}, ... ] }
    """
    symbol_list = [s.strip().upper() for s in symbols.split(",") if s.strip()]
    if not symbol_list or len(symbol_list) > 10:
        raise HTTPException(status_code=400, detail="provide 1-10 symbols")
    for sym in symbol_list:
        if not SYMBOL_PATTERN.match(sym):
            raise HTTPException(status_code=400, detail=f"invalid symbol format: {sym}")
    limit = max(1, min(limit, 20))

    by_url: dict[str, dict] = {}
    with ThreadPoolExecutor(max_workers=min(len(symbol_list), 10)) as executor:
        for articles in executor.map(lambda s: _fetch_news_one(s, limit), symbol_list):
            for a in articles:
                existing = by_url.get(a["url"])
                if existing:
                    existing["symbols"].append(a["symbol"])
                else:
                    a["symbols"] = [a.pop("symbol")]
                    by_url[a["url"]] = a
                    continue
                a.pop("symbol", None)

    articles = sorted(by_url.values(), key=lambda a: a["timestamp"], reverse=True)
    return {"articles": articles}


# --- Signal computation endpoint ---

SYMBOL_PATTERN = re.compile(r"^[A-Z]{1,10}$")


@app.post("/signals/compute", response_model=SignalResponse)
def compute_signals(request: SignalRequest):
    """
    Compute ML signals for a list of stock symbols.

    Returns each symbol's composite opportunity score plus individual indicator values,
    ordered by composite_score descending. Symbols with insufficient data are included
    as first-class response objects with signal="insufficient_data".

    Security mitigations:
      T-02-08: Symbol format validated with SYMBOL_PATTERN before any external call.
      T-02-09: List capped at 50 symbols.
      T-02-10: Error responses use generic messages; stack traces go to logger only.
    """
    # Input validation (T-02-08, T-02-09)
    if not request.symbols:
        raise HTTPException(status_code=400, detail="symbols list must not be empty")
    if len(request.symbols) > 50:
        raise HTTPException(status_code=400, detail="symbols list must not exceed 50")
    for symbol in request.symbols:
        if not SYMBOL_PATTERN.match(symbol):
            raise HTTPException(status_code=400, detail=f"invalid symbol format: {symbol}")

    news_key = os.environ.get("THENEWSAPI_KEY", "")
    hf_token = os.environ.get("HF_API_TOKEN", "")
    sentiment_mode = os.environ.get("SENTIMENT_MODEL", "vader")

    results = []
    for symbol in request.symbols:
        try:
            # Fetch OHLCV
            df = fetch_ohlcv(symbol)

            # Check data sufficiency (also computes indicators if needed)
            sufficient, reason = has_sufficient_data(df)
            if not sufficient:
                results.append(SymbolSignal(
                    symbol=symbol,
                    signal="insufficient_data",
                    composite_score=None,
                    indicators=None,
                    reason=reason,
                ))
                continue

            # has_sufficient_data() computes indicators as a side-effect; they are
            # guaranteed present in df after a True return.
            last = df.iloc[-1]

            def _safe_float(col):
                val = last.get(col)
                return float(val) if val is not None and not pd.isna(val) else None

            rsi = _safe_float("RSI_14")
            macd_val = _safe_float("MACD_12_26_9")
            macd_hist = _safe_float("MACDh_12_26_9")
            macd_sig = _safe_float("MACDs_12_26_9")
            bb_upper = _safe_float("BBU_20_2.0")
            bb_middle = _safe_float("BBM_20_2.0")
            bb_lower = _safe_float("BBL_20_2.0")
            ema_20 = _safe_float("EMA_20")
            ema_50 = _safe_float("EMA_50")
            sma_50 = _safe_float("SMA_50")
            sma_200 = _safe_float("SMA_200")

            # Volume + Momentum
            vol_z = compute_volume_zscore(df)
            mom_5, mom_20 = compute_momentum(df)

            # Sentiment
            headlines = fetch_news_headlines(symbol, news_key) if news_key else []
            sentiment_vader = compute_sentiment(headlines)
            sentiment_finbert = compute_sentiment_finbert(headlines, hf_token)
            sentiment, sentiment_model = select_sentiment(sentiment_vader, sentiment_finbert, sentiment_mode)

            # Composite score
            rsi_score = normalize_rsi(rsi if rsi is not None else 50.0, macd_hist if macd_hist is not None else 0.0)
            macd_score = normalize_macd(macd_hist if macd_hist is not None else 0.0)
            vol_score = normalize_volume_zscore(vol_z)
            mom_score = normalize_momentum(mom_20)
            sent_score = normalize_sentiment(sentiment)
            composite = compute_composite(rsi_score, macd_score, vol_score, mom_score, sent_score)

            results.append(SymbolSignal(
                symbol=symbol,
                signal="ok",
                composite_score=round(composite, 4),
                indicators=IndicatorData(
                    rsi=round(rsi, 4) if rsi is not None else None,
                    macd=round(macd_val, 4) if macd_val is not None else None,
                    macd_histogram=round(macd_hist, 4) if macd_hist is not None else None,
                    macd_signal=round(macd_sig, 4) if macd_sig is not None else None,
                    bb_upper=round(bb_upper, 4) if bb_upper is not None else None,
                    bb_middle=round(bb_middle, 4) if bb_middle is not None else None,
                    bb_lower=round(bb_lower, 4) if bb_lower is not None else None,
                    ema_20=round(ema_20, 4) if ema_20 is not None else None,
                    ema_50=round(ema_50, 4) if ema_50 is not None else None,
                    sma_50=round(sma_50, 4) if sma_50 is not None else None,
                    sma_200=round(sma_200, 4) if sma_200 is not None else None,
                    volume_zscore=round(vol_z, 4),
                    momentum_5d=round(mom_5, 4),
                    momentum_20d=round(mom_20, 4),
                    sentiment_score=round(sentiment, 4),
                    sentiment_vader=round(sentiment_vader, 4),
                    sentiment_finbert=round(sentiment_finbert, 4) if sentiment_finbert is not None else None,
                    sentiment_model=sentiment_model,
                ),
                reason=None,
            ))
        except HTTPException:
            raise
        except Exception as e:
            # T-02-10: Use generic message in response; full error goes to logger only
            logger.error("Error processing symbol %s: %s", symbol, str(e))
            results.append(SymbolSignal(
                symbol=symbol,
                signal="insufficient_data",
                composite_score=None,
                indicators=None,
                reason="processing error",
            ))

    # Order by composite_score descending; insufficient_data symbols go last
    results.sort(
        key=lambda r: r.composite_score if r.composite_score is not None else -1.0,
        reverse=True,
    )
    return SignalResponse(symbols=results)
