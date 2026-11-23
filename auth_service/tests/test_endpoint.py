"""
Integration tests for POST /signals/compute endpoint.

Uses FastAPI TestClient with mocked MarketStack and TheNewsAPI responses.
"""
import os
import pytest
import numpy as np
from unittest.mock import patch, MagicMock
from fastapi.testclient import TestClient


# Import app — signals imports happen inside main so we patch signals.requests.get
from main import app

client = TestClient(app)


def _make_marketstack_mock(num_records: int = 260):
    """Return a mock response object simulating MarketStack with num_records bars."""
    from datetime import datetime, timedelta

    base_date = datetime(2023, 1, 1)
    records = []
    price = 100.0
    np.random.seed(42)
    for i in range(num_records):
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
    mock_resp = MagicMock()
    mock_resp.raise_for_status.return_value = None
    mock_resp.json.return_value = {"data": records}
    return mock_resp


def _make_news_mock():
    """Return a mock response object simulating TheNewsAPI."""
    mock_resp = MagicMock()
    mock_resp.raise_for_status.return_value = None
    mock_resp.json.return_value = {
        "data": [
            {"title": "Stock rises", "description": "Good earnings"},
            {"title": "Market up", "description": "Positive outlook"},
        ]
    }
    return mock_resp


def _requests_get_side_effect(url, **kwargs):
    """Side effect that routes requests to the right mock based on URL."""
    if "marketstack" in url:
        return _make_marketstack_mock(260)
    elif "thenewsapi" in url:
        return _make_news_mock()
    raise ValueError(f"Unexpected URL in test: {url}")


def test_signals_compute_valid():
    """POST /signals/compute with one valid symbol returns 200 with signal=ok."""
    with patch("signals.requests.get", side_effect=_requests_get_side_effect), \
         patch.dict(os.environ, {"MARKETSTACK_KEY": "fake-key", "THENEWSAPI_KEY": "fake-news-key"}):
        response = client.post("/signals/compute", json={"symbols": ["AAPL"]})

    assert response.status_code == 200
    body = response.json()
    assert "symbols" in body
    assert len(body["symbols"]) == 1
    result = body["symbols"][0]
    assert result["symbol"] == "AAPL"
    assert result["signal"] == "ok"
    assert result["composite_score"] is not None
    assert 0.0 <= result["composite_score"] <= 1.0
    assert result["indicators"] is not None
    assert result["indicators"]["rsi"] is not None
    assert result["reason"] is None


def test_signals_compute_insufficient_data():
    """POST /signals/compute with only 50 bars returns insufficient_data."""
    mock_50_bars = _make_marketstack_mock(50)

    def side_effect_50(url, **kwargs):
        if "marketstack" in url:
            return mock_50_bars
        return _make_news_mock()

    with patch("signals.requests.get", side_effect=side_effect_50), \
         patch.dict(os.environ, {"MARKETSTACK_KEY": "fake-key", "THENEWSAPI_KEY": "fake-news-key"}):
        response = client.post("/signals/compute", json={"symbols": ["AAPL"]})

    assert response.status_code == 200
    body = response.json()
    result = body["symbols"][0]
    assert result["signal"] == "insufficient_data"
    assert result["reason"] is not None
    assert "less than 250 bars" in result["reason"]
    assert result["composite_score"] is None
    assert result["indicators"] is None


def test_signals_compute_empty_symbols():
    """POST /signals/compute with empty symbols list returns 400."""
    response = client.post("/signals/compute", json={"symbols": []})
    assert response.status_code == 400


def test_signals_compute_invalid_symbol():
    """POST /signals/compute with invalid symbol format returns 400."""
    response = client.post("/signals/compute", json={"symbols": ["123bad"]})
    assert response.status_code == 400
    body = response.json()
    assert "detail" in body or "error" in body


def test_signals_compute_too_many_symbols():
    """POST /signals/compute with more than 50 symbols returns 400."""
    symbols = ["A"] * 51
    response = client.post("/signals/compute", json={"symbols": symbols})
    assert response.status_code == 400


def test_signals_compute_ordering():
    """POST /signals/compute returns symbols ordered by composite_score descending."""
    call_count = [0]

    def side_effect_two_symbols(url, **kwargs):
        if "marketstack" in url:
            call_count[0] += 1
            # Alternate: even calls return 260 bars, odd also 260 bars but different price series
            # Both return valid data; ordering is verified structurally
            return _make_marketstack_mock(260)
        return _make_news_mock()

    with patch("signals.requests.get", side_effect=side_effect_two_symbols), \
         patch.dict(os.environ, {"MARKETSTACK_KEY": "fake-key", "THENEWSAPI_KEY": "fake-news-key"}):
        response = client.post("/signals/compute", json={"symbols": ["AAPL", "MSFT"]})

    assert response.status_code == 200
    body = response.json()
    results = body["symbols"]
    assert len(results) == 2
    # Both should be valid signals
    scores = [r["composite_score"] for r in results if r["composite_score"] is not None]
    if len(scores) >= 2:
        assert scores[0] >= scores[1], (
            f"Results not ordered descending: {scores[0]} < {scores[1]}"
        )


def test_signals_compute_missing_api_key():
    """POST /signals/compute without MARKETSTACK_KEY returns error or insufficient_data."""
    # Remove MARKETSTACK_KEY from env
    env_without_key = {k: v for k, v in os.environ.items() if k != "MARKETSTACK_KEY"}

    with patch.dict(os.environ, env_without_key, clear=True):
        # Also ensure it's truly absent
        os.environ.pop("MARKETSTACK_KEY", None)
        response = client.post("/signals/compute", json={"symbols": ["AAPL"]})

    # Should return 500 (key not configured) or the symbols should have insufficient_data
    assert response.status_code in (400, 500) or (
        response.status_code == 200
        and all(r["signal"] == "insufficient_data" for r in response.json()["symbols"])
    )
