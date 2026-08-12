"""
Robinhood Auth Service — uses robin_stocks to handle the full login flow
including device approval and MFA. Returns bearer tokens to the C# backend.
"""
from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
import robin_stocks.robinhood as rh
import os

app = FastAPI(title="STOCKR Auth Service")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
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

        return LoginResponse(
            success=False,
            message=f"Login error: {error_msg}"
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
