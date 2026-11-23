---
phase: 2
slug: signal-engine
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-11-23
---

# Phase 2 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | pytest |
| **Config file** | `auth_service/pytest.ini` or `auth_service/pyproject.toml` — Wave 0 installs |
| **Quick run command** | `cd auth_service && python -m pytest tests/ -x -q` |
| **Full suite command** | `cd auth_service && python -m pytest tests/ -v` |
| **Estimated runtime** | ~15 seconds |

---

## Sampling Rate

- **After every task commit:** Run `cd auth_service && python -m pytest tests/ -x -q`
- **After every plan wave:** Run `cd auth_service && python -m pytest tests/ -v`
- **Before `/gsd-verify-work`:** Full suite must be green
- **Max feedback latency:** 15 seconds

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 2-01-01 | 01 | 0 | SIG-01 | — | N/A | unit | `pytest tests/test_signals.py::test_compute_indicators -x -q` | ❌ W0 | ⬜ pending |
| 2-01-02 | 01 | 1 | SIG-01 | — | N/A | unit | `pytest tests/test_signals.py::test_rsi_macd_bbands -x -q` | ❌ W0 | ⬜ pending |
| 2-01-03 | 01 | 1 | SIG-02 | — | N/A | unit | `pytest tests/test_signals.py::test_volume_momentum -x -q` | ❌ W0 | ⬜ pending |
| 2-02-01 | 02 | 1 | SIG-03 | — | N/A | unit | `pytest tests/test_signals.py::test_sentiment_score -x -q` | ❌ W0 | ⬜ pending |
| 2-02-02 | 02 | 1 | SIG-04 | — | N/A | unit | `pytest tests/test_signals.py::test_composite_score -x -q` | ❌ W0 | ⬜ pending |
| 2-03-01 | 03 | 2 | SIG-05 | — | Returns insufficient_data, not zeroed indicators | unit | `pytest tests/test_signals.py::test_insufficient_data -x -q` | ❌ W0 | ⬜ pending |
| 2-03-02 | 03 | 2 | SIG-04 | — | Ordered highest to lowest composite | integration | `pytest tests/test_signals.py::test_ordering -x -q` | ❌ W0 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `auth_service/tests/__init__.py` — empty init for pytest discovery
- [ ] `auth_service/tests/test_signals.py` — test stubs for SIG-01 through SIG-05
- [ ] `auth_service/tests/conftest.py` — shared fixtures (mock MarketStack response, mock NewsAPI response, sample OHLCV DataFrame)
- [ ] `pytest` install — `pip install pytest pytest-mock requests-mock`

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| MarketStack v1 vs v2 URL resolves correctly with real API key | SIG-01 | Requires real API key; v1 sunset June 2025 — URL behavior uncertain | POST /signals/compute with real AAPL symbol; verify 250+ bars returned |
| TheNewsAPI returns headlines for watchlist symbols | SIG-03 | Requires real API key; free tier rate limits | POST /signals/compute with real symbol; check sentiment field is numeric |
| Composite score ordering matches expected signal direction | SIG-04 | Requires real market data to validate direction | Run with known bullish/bearish symbols and check ordering makes financial sense |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 15s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
