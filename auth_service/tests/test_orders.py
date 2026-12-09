"""
Tests for POST /orders/execute endpoint.

TDD RED phase: these tests are written before the implementation exists.
They cover success, preflight failure, instrument not found, None response,
invalid symbol format, and session expiry (exception from order placement).
"""
import pytest
from unittest.mock import patch, MagicMock
from fastapi.testclient import TestClient

from main import app

client = TestClient(app)

TOKEN = "user-one-access-token"
AUTH = {"Authorization": f"Bearer {TOKEN}"}

# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------

def _tradable_instrument():
    """Instrument dict returned by get_instruments_by_symbols for a tradable symbol."""
    return {
        "tradability": "tradable",
        "tradeable": True,
        "rhs_tradability": "tradable",
        "symbol": "AAPL",
    }


def _untradable_instrument():
    """Instrument dict returned by get_instruments_by_symbols for a non-tradable symbol."""
    return {
        "tradability": "untradable",
        "tradeable": False,
        "rhs_tradability": "position_closing_only",
        "symbol": "AAPL",
    }


def _order_response():
    """Successful order dict returned by order_buy_market."""
    return {
        "id": "abc123",
        "state": "queued",
        "symbol": "AAPL",
        "quantity": "1.0",
        "created_at": "2026-01-01T12:00:00Z",
    }


# ---------------------------------------------------------------------------
# Tests
# ---------------------------------------------------------------------------

def test_execute_order_success():
    """
    POST /orders/execute with a tradable symbol calls rh.orders.order_buy_market
    and returns order_id, status, symbol, quantity, created_at with HTTP 200.
    """
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols",
               return_value=[_tradable_instrument()]), \
         patch("robin_stocks.robinhood.orders.order_buy_market",
               return_value=_order_response()):
        response = client.post(
            "/orders/execute",
            json={"symbol": "AAPL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
        )

    assert response.status_code == 200
    body = response.json()
    assert body["order_id"] == "abc123"
    assert body["status"] == "queued"
    assert body["symbol"] == "AAPL"
    assert body["quantity"] == 1.0
    assert body["created_at"] == "2026-01-01T12:00:00Z"


def test_execute_order_not_tradable():
    """
    POST /orders/execute returns HTTP 400 when symbol is not tradable.
    Detail must contain symbol name and reason from rhs_tradability.
    """
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols",
               return_value=[_untradable_instrument()]):
        response = client.post(
            "/orders/execute",
            json={"symbol": "AAPL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
        )

    assert response.status_code == 400
    body = response.json()
    assert "detail" in body
    assert "AAPL" in body["detail"]
    assert "not currently tradable" in body["detail"]


def test_execute_order_none_response():
    """
    POST /orders/execute returns HTTP 502 when order_buy_market returns None
    (Robinhood rejection or AttributeError in robin_stocks).
    """
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols",
               return_value=[_tradable_instrument()]), \
         patch("robin_stocks.robinhood.orders.order_buy_market",
               return_value=None):
        response = client.post(
            "/orders/execute",
            json={"symbol": "AAPL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
        )

    assert response.status_code == 502
    body = response.json()
    assert "detail" in body
    assert "no response" in body["detail"].lower()


def test_execute_order_instrument_not_found_empty():
    """
    POST /orders/execute returns HTTP 400 when get_instruments_by_symbols returns [].
    """
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols",
               return_value=[]):
        response = client.post(
            "/orders/execute",
            json={"symbol": "AAPL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
        )

    assert response.status_code == 400
    body = response.json()
    assert "detail" in body
    assert "instrument not found" in body["detail"].lower()


def test_execute_order_instrument_not_found_none_element():
    """
    POST /orders/execute returns HTTP 400 when get_instruments_by_symbols returns [None].
    """
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols",
               return_value=[None]):
        response = client.post(
            "/orders/execute",
            json={"symbol": "AAPL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
        )

    assert response.status_code == 400
    body = response.json()
    assert "detail" in body
    assert "instrument not found" in body["detail"].lower()


def test_execute_order_invalid_symbol_lowercase():
    """
    POST /orders/execute returns HTTP 400 when symbol is lowercase.
    Detail must contain 'invalid symbol format'.
    """
    response = client.post(
        "/orders/execute",
        json={"symbol": "aapl", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
    )
    assert response.status_code == 400
    body = response.json()
    assert "detail" in body
    assert "invalid symbol format" in body["detail"].lower()


def test_execute_order_invalid_symbol_too_long():
    """
    POST /orders/execute returns HTTP 400 when symbol is more than 10 characters.
    """
    response = client.post(
        "/orders/execute",
        json={"symbol": "TOOLONGSYMBOL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
    )
    assert response.status_code == 400
    body = response.json()
    assert "detail" in body
    assert "invalid symbol format" in body["detail"].lower()


def test_execute_order_invalid_symbol_with_spaces():
    """
    POST /orders/execute returns HTTP 400 when symbol contains spaces.
    """
    response = client.post(
        "/orders/execute",
        json={"symbol": "AA PL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
    )
    assert response.status_code == 400
    body = response.json()
    assert "detail" in body
    assert "invalid symbol format" in body["detail"].lower()


def test_execute_order_session_expired():
    """
    POST /orders/execute returns HTTP 502 when order_buy_market raises Exception
    (session expired or Robinhood auth failure). Detail should indicate order
    placement failed.
    """
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols",
               return_value=[_tradable_instrument()]), \
         patch("robin_stocks.robinhood.orders.order_buy_market",
               side_effect=Exception("Please log in first")):
        response = client.post(
            "/orders/execute",
            json={"symbol": "AAPL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
        )

    assert response.status_code == 502
    body = response.json()
    assert "detail" in body
    assert "order placement failed" in body["detail"].lower()


def test_execute_order_preflight_exception():
    """
    POST /orders/execute returns HTTP 502 when get_instruments_by_symbols raises Exception
    (network error or session issue during preflight).
    """
    with patch("robin_stocks.robinhood.stocks.get_instruments_by_symbols",
               side_effect=Exception("Connection error")):
        response = client.post(
            "/orders/execute",
            json={"symbol": "AAPL", "side": "buy", "quantity": 1.0, "user_id": 1},
            headers=AUTH,
        )

    assert response.status_code == 502
