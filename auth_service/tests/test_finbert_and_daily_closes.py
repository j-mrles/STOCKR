"""
Tests for FinBERT shadow sentiment and the /prices/daily endpoint used by
recommendation outcome tracking. No test touches the network.
"""
import datetime
from types import SimpleNamespace
from unittest.mock import MagicMock, patch

import pandas as pd
from fastapi.testclient import TestClient

from main import app
from signals import compute_sentiment_finbert, select_sentiment, FINBERT_MODEL, FINBERT_MAX_HEADLINES

client = TestClient(app)


def _el(label, score):
    return SimpleNamespace(label=label, score=score)


class FakeFinbert:
    def __init__(self, results):
        self.results = list(results)
        self.calls = []

    def text_classification(self, text, model=None):
        self.calls.append((text, model))
        r = self.results.pop(0)
        if isinstance(r, Exception):
            raise r
        return r


# --- compute_sentiment_finbert ---------------------------------------------

def test_finbert_averages_positive_minus_negative():
    fake = FakeFinbert([
        [_el("positive", 0.9), _el("negative", 0.05), _el("neutral", 0.05)],
        [_el("negative", 0.7), _el("positive", 0.1), _el("neutral", 0.2)],
    ])
    score = compute_sentiment_finbert(["Apple beats estimates", "Losses widen"], "tok", client=fake)
    assert score == ((0.9 - 0.05) + (0.1 - 0.7)) / 2
    assert all(model == FINBERT_MODEL for _, model in fake.calls)


def test_finbert_without_token_returns_none_and_makes_no_calls():
    fake = FakeFinbert([])
    assert compute_sentiment_finbert(["anything"], "", client=fake) is None
    assert fake.calls == []


def test_finbert_no_headlines_is_neutral():
    assert compute_sentiment_finbert([], "tok", client=FakeFinbert([])) == 0.0


def test_finbert_skips_failed_headlines_and_returns_none_if_all_fail():
    fake = FakeFinbert([RuntimeError("quota"), [_el("positive", 0.6), _el("negative", 0.2)]])
    assert abs(compute_sentiment_finbert(["a", "b"], "tok", client=fake) - 0.4) < 1e-9

    all_fail = FakeFinbert([RuntimeError("down"), RuntimeError("down")])
    assert compute_sentiment_finbert(["a", "b"], "tok", client=all_fail) is None


def test_finbert_caps_headline_count_and_accepts_dict_results():
    fake = FakeFinbert([[{"label": "Neutral", "score": 1.0}]] * (FINBERT_MAX_HEADLINES + 10))
    score = compute_sentiment_finbert(["h"] * (FINBERT_MAX_HEADLINES + 10), "tok", client=fake)
    assert score == 0.0
    assert len(fake.calls) == FINBERT_MAX_HEADLINES


# --- select_sentiment --------------------------------------------------------

def test_select_defaults_to_vader():
    assert select_sentiment(0.3, 0.8, "vader") == (0.3, "vader")
    assert select_sentiment(0.3, 0.8, "") == (0.3, "vader")


def test_select_finbert_when_enabled_and_available():
    assert select_sentiment(0.3, 0.8, "FinBERT") == (0.8, "finbert")


def test_select_finbert_falls_back_to_vader_when_missing():
    assert select_sentiment(0.3, None, "finbert") == (0.3, "vader")


# --- /prices/daily -------------------------------------------------------------

def _history(dates, closes):
    idx = pd.DatetimeIndex(pd.to_datetime(dates)).tz_localize("America/New_York")
    return pd.DataFrame({"Close": closes}, index=idx)


def _recent(days_ago):
    return (datetime.date.today() - datetime.timedelta(days=days_ago)).isoformat()


@patch("main.yf.Ticker")
def test_daily_closes_returns_dates_and_closes_per_symbol(mock_ticker):
    frames = {
        "AAPL": _history(["2026-12-01", "2026-12-02"], [100.0, 101.5]),
        "SPY": _history(["2026-12-01", "2026-12-02"], [600.0, 603.0]),
    }
    mock_ticker.side_effect = lambda sym: MagicMock(history=MagicMock(return_value=frames[sym]))

    r = client.get("/prices/daily", params={"symbols": "aapl, SPY", "start": _recent(30)})

    assert r.status_code == 200
    body = r.json()
    assert body["closes"]["AAPL"] == [{"date": "2026-12-01", "close": 100.0}, {"date": "2026-12-02", "close": 101.5}]
    assert [c["close"] for c in body["closes"]["SPY"]] == [600.0, 603.0]


@patch("main.yf.Ticker")
def test_daily_closes_empty_or_failing_symbol_returns_empty_list(mock_ticker):
    def make(sym):
        if sym == "BAD":
            return MagicMock(history=MagicMock(side_effect=RuntimeError("yahoo down")))
        return MagicMock(history=MagicMock(return_value=pd.DataFrame()))
    mock_ticker.side_effect = make

    r = client.get("/prices/daily", params={"symbols": "BAD,EMPTY", "start": _recent(10)})

    assert r.status_code == 200
    assert r.json()["closes"] == {"BAD": [], "EMPTY": []}


def test_daily_closes_validates_input():
    assert client.get("/prices/daily", params={"symbols": "", "start": _recent(5)}).status_code == 400
    assert client.get("/prices/daily", params={"symbols": "AAPL1", "start": _recent(5)}).status_code == 400
    assert client.get("/prices/daily", params={"symbols": "AAPL", "start": "12/01/2026"}).status_code == 400
    assert client.get("/prices/daily", params={"symbols": "AAPL", "start": _recent(-3)}).status_code == 400
    assert client.get("/prices/daily", params={"symbols": "AAPL", "start": _recent(1000)}).status_code == 400
    too_many = ",".join(f"S{chr(65 + i // 26)}{chr(65 + i % 26)}" for i in range(51))
    assert client.get("/prices/daily", params={"symbols": too_many, "start": _recent(5)}).status_code == 400


@patch("main.compute_sentiment_finbert", return_value=0.5)
@patch("main.fetch_news_headlines", return_value=["Apple beats estimates"])
@patch("main.yf.Ticker")
def test_signals_report_both_sentiment_models(mock_ticker, _news, _finbert, monkeypatch):
    import numpy as np
    rng = np.random.default_rng(1)
    dates = pd.date_range("2023-01-02", periods=260, freq="B", tz="America/New_York")
    close = 100.0 + np.cumsum(rng.normal(0, 0.5, 260))
    df = pd.DataFrame({"Open": close, "High": close + 0.5, "Low": close - 0.5, "Close": close,
                       "Volume": np.full(260, 5_000_000.0)}, index=dates)
    mock_ticker.return_value = MagicMock(history=MagicMock(return_value=df))
    monkeypatch.setenv("THENEWSAPI_KEY", "k")
    monkeypatch.setenv("SENTIMENT_MODEL", "vader")

    r = client.post("/signals/compute", json={"symbols": ["AAPL"]})

    assert r.status_code == 200
    ind = r.json()["symbols"][0]["indicators"]
    assert ind["sentiment_model"] == "vader"
    assert ind["sentiment_finbert"] == 0.5
    assert ind["sentiment_score"] == ind["sentiment_vader"]

    monkeypatch.setenv("SENTIMENT_MODEL", "finbert")
    ind = client.post("/signals/compute", json={"symbols": ["AAPL"]}).json()["symbols"][0]["indicators"]
    assert ind["sentiment_model"] == "finbert"
    assert ind["sentiment_score"] == 0.5
