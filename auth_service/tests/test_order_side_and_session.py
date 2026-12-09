"""
Tests for order side routing (sell must call order_sell_market, hold/invalid sides
rejected) and per-request Robinhood token isolation (token required, installed for
the duration of the call only, cleared afterwards — even on errors).
"""
import os

import pytest
from unittest.mock import patch, MagicMock
from fastapi.testclient import TestClient

import robin_stocks.robinhood.helper as rh_helper
from robin_stocks.robinhood import globals as rh_globals

from main import app

client = TestClient(app)

TOKEN = "user-one-access-token"
AUTH = {"Authorization": f"Bearer {TOKEN}"}
AAPL_URL = "https://api.robinhood.com/instruments/aapl-id/"
MSFT_URL = "https://api.robinhood.com/instruments/msft-id/"


def _instrument():
    return {
        "tradability": "tradable",
        "tradeable": True,
        "rhs_tradability": "tradable",
        "symbol": "AAPL",
        "url": AAPL_URL,
        "id": "aapl-id",
    }


def _order_response():
    return {
        "id": "abc123",
        "state": "queued",
        "symbol": "AAPL",
        "quantity": "1.0",
        "created_at": "2026-01-01T12:00:00Z",
    }


def _position(quantity: str, held_for_sells: str = "0.0", instrument: str = AAPL_URL):
    return {
        "instrument": instrument,
        "instrument_id": instrument.rstrip("/").rsplit("/", 1)[-1],
        "quantity": quantity,
        "shares_held_for_sells": held_for_sells,
    }


def _post_order(side="buy", quantity=1.0, headers=AUTH):
    return client.post(
        "/orders/execute",
        json={"symbol": "AAPL", "side": side, "quantity": quantity, "user_id": 1},
        headers=headers,
    )


def _assert_session_cleared():
    assert "Authorization" not in rh_globals.SESSION.headers
    assert rh_helper.LOGGED_IN is False


# --- Side routing ------------------------------------------------------------

def test_sell_routes_to_order_sell_market_not_buy():
    sell = MagicMock(return_value=_order_response())
    buy = MagicMock(return_value=_order_response())
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols", return_value=[_instrument()]), \
         patch("robin_stocks.robinhood.account.get_open_stock_positions", return_value=[_position("5.0")]), \
         patch("robin_stocks.robinhood.orders.order_sell_market", sell), \
         patch("robin_stocks.robinhood.orders.order_buy_market", buy):
        response = _post_order(side="sell", quantity=2.0)

    assert response.status_code == 200, response.text
    sell.assert_called_once_with("AAPL", 2.0)
    buy.assert_not_called()


def test_buy_routes_to_order_buy_market_not_sell():
    sell = MagicMock(return_value=_order_response())
    buy = MagicMock(return_value=_order_response())
    positions = MagicMock()
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols", return_value=[_instrument()]), \
         patch("robin_stocks.robinhood.account.get_open_stock_positions", positions), \
         patch("robin_stocks.robinhood.orders.order_sell_market", sell), \
         patch("robin_stocks.robinhood.orders.order_buy_market", buy):
        response = _post_order(side="buy")

    assert response.status_code == 200
    buy.assert_called_once_with("AAPL", 1.0)
    sell.assert_not_called()
    positions.assert_not_called()


def test_sell_rejected_when_user_holds_too_few_shares():
    sell = MagicMock(return_value=_order_response())
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols", return_value=[_instrument()]), \
         patch("robin_stocks.robinhood.account.get_open_stock_positions",
               return_value=[_position("3.0", held_for_sells="2.0"), _position("100.0", instrument=MSFT_URL)]), \
         patch("robin_stocks.robinhood.orders.order_sell_market", sell):
        response = _post_order(side="sell", quantity=2.0)

    assert response.status_code == 400
    assert "insufficient shares" in response.json()["detail"].lower()
    sell.assert_not_called()


def test_sell_rejected_when_position_not_held():
    sell = MagicMock(return_value=_order_response())
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols", return_value=[_instrument()]), \
         patch("robin_stocks.robinhood.account.get_open_stock_positions", return_value=[]), \
         patch("robin_stocks.robinhood.orders.order_sell_market", sell):
        response = _post_order(side="sell")

    assert response.status_code == 400
    assert "insufficient shares" in response.json()["detail"].lower()
    sell.assert_not_called()


@pytest.mark.parametrize("side", ["hold", "Buy", "SELL", "", "short"])
def test_invalid_side_rejected_without_robinhood_calls(side):
    instruments, buy, sell = MagicMock(), MagicMock(), MagicMock()
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols", instruments), \
         patch("robin_stocks.robinhood.orders.order_buy_market", buy), \
         patch("robin_stocks.robinhood.orders.order_sell_market", sell):
        response = _post_order(side=side)

    assert response.status_code == 422
    instruments.assert_not_called()
    buy.assert_not_called()
    sell.assert_not_called()


def test_missing_side_rejected():
    response = client.post(
        "/orders/execute",
        json={"symbol": "AAPL", "quantity": 1.0, "user_id": 1},
        headers=AUTH,
    )
    assert response.status_code == 422


# --- Token requirement and isolation -------------------------------------------

@pytest.mark.parametrize("headers", [
    {},
    {"Authorization": "Bearer "},
    {"Authorization": "Basic dXNlcjpwYXNz"},
    {"Authorization": "Bearer has spaces in it"},
])
def test_execute_order_requires_token(headers):
    buy = MagicMock()
    with patch("robin_stocks.robinhood.orders.order_buy_market", buy):
        response = _post_order(headers=headers)
    assert response.status_code == 401
    buy.assert_not_called()


@pytest.mark.parametrize("path", ["/auth/portfolio", "/auth/positions"])
def test_account_endpoints_require_token(path):
    assert client.get(path).status_code == 401


def test_token_is_set_during_call_and_cleared_after():
    seen = {}

    def _capture(sym, qty):
        seen["auth"] = rh_globals.SESSION.headers.get("Authorization")
        seen["logged_in"] = rh_helper.LOGGED_IN
        return _order_response()

    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols", return_value=[_instrument()]), \
         patch("robin_stocks.robinhood.orders.order_buy_market", side_effect=_capture):
        response = _post_order()

    assert response.status_code == 200
    assert seen == {"auth": f"Bearer {TOKEN}", "logged_in": True}
    _assert_session_cleared()


def test_token_cleared_even_when_robinhood_raises():
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols", side_effect=Exception("boom")):
        response = _post_order()
    assert response.status_code == 502
    _assert_session_cleared()


def test_each_request_uses_its_own_users_token():
    """Two users back-to-back: each call sees only its own token (X-Robinhood-Token also accepted)."""
    seen = []

    def _capture():
        seen.append(rh_globals.SESSION.headers.get("Authorization"))
        return {"equity": "100", "adjusted_equity_previous_close": "90"}

    with patch("robin_stocks.robinhood.profiles.load_portfolio_profile", side_effect=_capture), \
         patch("robin_stocks.robinhood.profiles.load_account_profile", return_value={"buying_power": "5"}):
        r1 = client.get("/auth/portfolio", headers={"Authorization": "Bearer token-user-one"})
        r2 = client.get("/auth/portfolio", headers={"X-Robinhood-Token": "token-user-two"})

    assert r1.status_code == 200 and r2.status_code == 200
    assert r1.json()["totalValue"] == 100.0
    assert seen == ["Bearer token-user-one", "Bearer token-user-two"]
    _assert_session_cleared()


def test_positions_uses_callers_token_and_clears():
    seen = {}

    def _capture():
        seen["auth"] = rh_globals.SESSION.headers.get("Authorization")
        return []

    with patch("robin_stocks.robinhood.account.get_open_stock_positions", side_effect=_capture):
        response = client.get("/auth/positions", headers=AUTH)

    assert response.status_code == 200
    assert response.json() == []
    assert seen["auth"] == f"Bearer {TOKEN}"
    _assert_session_cleared()


def test_login_returns_tokens_without_leaving_a_shared_session():
    captured = {}

    def _fake_login(**kwargs):
        captured.update(kwargs)
        # Simulate robin_stocks installing the token globally during login.
        rh_helper.update_session("Authorization", "Bearer fresh-token")
        rh_helper.set_login_state(True)
        return {"access_token": "fresh-token", "refresh_token": "r", "expires_in": 3600}

    with patch("robin_stocks.robinhood.login", side_effect=_fake_login):
        response = client.post("/auth/login", json={"username": "u", "password": "p"})

    body = response.json()
    assert body["success"] is True
    assert body["access_token"] == "fresh-token"
    # Pickle only goes to a throw-away per-call dir, removed afterwards.
    assert captured["pickle_path"]
    assert not os.path.exists(captured["pickle_path"])
    _assert_session_cleared()


def test_logout_does_not_touch_robinhood_session():
    with patch("robin_stocks.robinhood.logout") as rh_logout:
        response = client.post("/auth/logout")
    assert response.status_code == 200
    rh_logout.assert_not_called()
