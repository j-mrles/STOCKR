---
phase: 05-order-execution
plan: 01
subsystem: auth_service
tags: [order-execution, robinhood, fastapi, tdd, python]
dependency_graph:
  requires: []
  provides: [POST /orders/execute in auth_service]
  affects: [05-02-PLAN.md — .NET backend will call this endpoint on approval]
tech_stack:
  added: []
  patterns: [TDD red-green, FastAPI route with Pydantic models, robin_stocks preflight + order]
key_files:
  created:
    - auth_service/tests/test_orders.py
  modified:
    - auth_service/main.py
decisions:
  - Validate raw symbol against SYMBOL_PATTERN before uppercasing so lowercase input returns 400
  - user_id accepted in request model for future multi-account support but unused (single session)
  - Preflight exception returns 502 (not 400) to distinguish auth/network failure from business logic rejection
metrics:
  duration: ~8 minutes
  completed: 2026-11-24T20:11:31Z
  tasks_completed: 2
  files_created: 1
  files_modified: 1
requirements: [ORD-01, ORD-02]
---

# Phase 05 Plan 01: POST /orders/execute — Order Placement Endpoint Summary

**One-liner:** FastAPI route with tradability preflight via get_instruments_by_symbols and market buy via order_buy_market, backed by 10 TDD tests covering all error paths.

## What Was Built

Added `POST /orders/execute` to `auth_service/main.py`. The route:

1. Validates the raw symbol against `SYMBOL_PATTERN` (`^[A-Z]{1,10}$`) — rejects lowercase, symbols with spaces, and symbols exceeding 10 characters with HTTP 400.
2. Calls `rh.stocks.get_instruments_by_symbols(sym)` as a tradability preflight — returns 400 if the instrument is not found or not tradable, 502 if the call raises.
3. Calls `rh.orders.order_buy_market(sym, request.quantity)` — returns 502 on None result or exception.
4. Returns `ExecuteOrderResponse(order_id, status, symbol, quantity, created_at)` on success.

New Pydantic models: `ExecuteOrderRequest`, `ExecuteOrderResponse`.

## TDD Execution

**RED commit:** `8f39e722` — 10 failing tests in `auth_service/tests/test_orders.py`

**GREEN commit:** `3c78c17a` — implementation in `auth_service/main.py`; all 10 tests pass

No REFACTOR phase needed — implementation is clean and matches plan spec exactly.

## Test Coverage

| Test | Scenario | Expected |
|------|----------|----------|
| test_execute_order_success | Tradable instrument, order placed | 200 with order fields |
| test_execute_order_not_tradable | instrument returns untradable | 400 with symbol + reason |
| test_execute_order_none_response | order_buy_market returns None | 502 "no response" |
| test_execute_order_instrument_not_found_empty | get_instruments returns [] | 400 "instrument not found" |
| test_execute_order_instrument_not_found_none_element | get_instruments returns [None] | 400 "instrument not found" |
| test_execute_order_invalid_symbol_lowercase | symbol="aapl" | 400 "invalid symbol format" |
| test_execute_order_invalid_symbol_too_long | symbol="TOOLONGSYMBOL" | 400 "invalid symbol format" |
| test_execute_order_invalid_symbol_with_spaces | symbol="AA PL" | 400 "invalid symbol format" |
| test_execute_order_session_expired | order_buy_market raises Exception | 502 "order placement failed" |
| test_execute_order_preflight_exception | get_instruments raises Exception | 502 |

All 44 tests in the test suite pass (10 new + 34 pre-existing).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Validate raw symbol before uppercasing**
- **Found during:** GREEN phase (test_execute_order_invalid_symbol_lowercase failed)
- **Issue:** Plan says "uppercase and strip then validate" — but that converts "aapl" → "AAPL" which passes SYMBOL_PATTERN, allowing the route to reach the Robinhood preflight call and return 502 instead of 400
- **Fix:** Validate `request.symbol.strip()` (the raw stripped value) against SYMBOL_PATTERN before assigning `sym`; SYMBOL_PATTERN already enforces uppercase via `[A-Z]`, so no separate `.upper()` needed
- **Files modified:** `auth_service/main.py`
- **Commit:** `3c78c17a` (included in GREEN commit)

## Known Stubs

None — the route is fully wired. `user_id` is accepted but intentionally unused (documented in comment).

## Threat Flags

No new threat surface beyond what was modeled in the plan's threat register. The endpoint uses the same CORS middleware as the rest of `main.py` (localhost:4200 and localhost:5100 only).

## Self-Check: PASSED

- `auth_service/tests/test_orders.py` exists: FOUND
- `auth_service/main.py` contains `execute_order`: FOUND
- RED commit `8f39e722` exists: FOUND
- GREEN commit `3c78c17a` exists: FOUND
- All 44 tests pass: CONFIRMED
