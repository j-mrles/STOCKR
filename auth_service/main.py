"""
Robinhood Auth Service — uses robin_stocks to handle the full login flow
including device approval and MFA. Returns bearer tokens to the C# backend.
"""
import os
import re
import logging

import pandas as pd
from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
import robin_stocks.robinhood as rh

from signals import (
    fetch_ohlcv,
    compute_indicators,
    compute_volume_zscore,
    compute_momentum,
    fetch_news_headlines,
    compute_sentiment,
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
    allow_headers=["Content-Type", "Authorization"],
)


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
    quantity: float = 1.0
    # user_id is accepted for future multi-account support but is not currently
    # used — the Python service operates a single Robinhood session via
    # store_session=True in the login flow.
    user_id: int


class ExecuteOrderResponse(BaseModel):
    order_id: str
    status: str
    symbol: str
    quantity: float
    created_at: str


@app.post("/orders/execute", response_model=ExecuteOrderResponse)
def execute_order(request: ExecuteOrderRequest):
    """
    Place a market buy order via Robinhood.

    Performs a tradability preflight using rh.stocks.get_instruments_by_symbols
    before calling rh.orders.order_buy_market. All Robinhood calls are wrapped
    in try/except to handle session expiry and None returns.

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

    # Step 3: Place market buy order (T-05-02)
    try:
        result = rh.orders.order_buy_market(sym, request.quantity)
    except Exception as e:
        logger.error("Order placement failed for %s: %s", sym, str(e))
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
    """
    try:
        # robin_stocks handles the full flow: device approval polling,
        # MFA challenges, session management, etc.
        kwargs = {
            "username": request.username,
            "password": request.password,
            "store_session": True,
        }
        if request.mfa_code:
            kwargs["mfa_code"] = request.mfa_code

        login_result = rh.login(**kwargs)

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
    """Logout from Robinhood."""
    try:
        rh.logout()
        return {"success": True, "message": "Logged out."}
    except Exception as e:
        return {"success": False, "message": str(e)}


@app.get("/auth/portfolio")
def get_portfolio():
    """Get portfolio data using active robin_stocks session."""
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
def get_positions():
    """Get equity positions using active robin_stocks session."""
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

    # API key check
    marketstack_key = os.environ.get("MARKETSTACK_KEY")
    news_key = os.environ.get("THENEWSAPI_KEY", "")
    if not marketstack_key:
        raise HTTPException(status_code=500, detail="MARKETSTACK_KEY not configured")

    results = []
    for symbol in request.symbols:
        try:
            # Fetch OHLCV
            df = fetch_ohlcv(symbol, marketstack_key)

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
            sentiment = compute_sentiment(headlines)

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
