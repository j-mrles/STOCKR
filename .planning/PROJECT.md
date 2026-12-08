# STOCKR

## What This Is

STOCKR is a personal AI-powered stock trading dashboard for Javier. It connects to a real Robinhood account, displays portfolio positions and watchlist, and uses AI to analyze trade opportunities and execute orders with user approval. It runs as three services: an Angular frontend on Netlify, an ASP.NET Core API on Render, and a Python FastAPI auth service for Robinhood integration.

## Core Value

The AI analyzes your watchlist and tells you when and why to trade — you stay in control by approving before anything executes.

## Shipped: v1.0 AI Trading Intelligence (2026-11-24)

**Delivered:** Full hybrid ML + LLM trade signal pipeline — from watchlist to real Robinhood order placement, with daily scheduling, human approval gate, and idempotency guards. All 26 requirements shipped across 6 phases.

See archive: `.planning/milestones/v1.0-ROADMAP.md`

## Requirements

### Validated

<!-- Shipped and confirmed valuable. -->

- ✓ User can register and log in with email/password (JWT auth)
- ✓ User session persists across browser refresh (localStorage / sessionStorage)
- ✓ User can maintain a personal watchlist (per-user, persisted in backend)
- ✓ User can connect their Robinhood account via auth service
- ✓ User can sync Robinhood portfolio data via Claude Code MCP bridge
- ✓ AI agent can analyze a trade and return a recommendation (Semantic Kernel + Gemini)
- ✓ ML signal engine computes technical indicators + sentiment per watchlist stock (Validated in Phase 2: Signal Engine)
- ✓ Gemini produces structured Buy/Hold/Sell recommendation with reasoning from ML signals (Validated in Phase 3: Recommendation & Reasoning)
- ✓ User sees pending trade recommendations in an approval dashboard (Validated in Phase 4: Approval Dashboard)
- ✓ User can approve or reject a recommendation before any order executes (Validated in Phase 4: Approval Dashboard)
- ✓ Approved trades are actually placed via Robinhood (Validated in Phase 5: Order Execution)
- ✓ User can manually trigger analysis from the dashboard (Validated in Phase 4: Approval Dashboard)
- ✓ System runs analysis on a daily pre-market schedule (Validated in Phase 6: Scheduler & Automation)
- ✓ Every page follows the K · Deck design (forest green, cream cards, butter-yellow actions, signal deck on Approvals and top of Home) with app behavior unchanged (Validated in Phase 7: UI Rebuild, UAT 5/5 on 2026-12-07)

### Active

<!-- Current scope. Building toward these. -->

(All v1.0 requirements complete — pending human verification of external cron setup)

### Out of Scope

<!-- Explicit boundaries. Includes reasoning to prevent re-adding. -->

- Fully autonomous trading (no approval step) — too risky for v1.0; human in the loop is intentional
- Multi-account support — single Robinhood account per user is sufficient now
- Mobile app — web-first
- Real-time streaming prices — MarketStack polling is sufficient for daily signals
- Training a custom ML model on user's own history — not enough data per user; use computed indicators instead

## Context

**v1.0 shipped 2026-11-24. Full pipeline operational.**

- Three-service architecture: Angular (Netlify) + ASP.NET Core (Render) + Python FastAPI (Render)
- Robinhood integration uses robin_stocks Python library — official OAuth doesn't support third-party web apps
- Signal engine (`POST /signals/compute`): RSI, MACD, Bollinger Bands, EMA/SMA, volume z-score, momentum, VADER sentiment per symbol; composite score ordering; insufficient_data guard
- Recommendation pipeline (`POST /api/recommendations/analyze`): .NET calls Python signal engine → Gemini 2.5 Flash via Semantic Kernel → structured Buy/Hold/Sell with evidence retry and market-close expiry
- Approval dashboard (`/approvals`): Angular accordion cards, signal breakdown, inline confirmation, Analyze Now button, expiry display
- Order execution: .NET `ApproveAndExecuteAsync` → Python `POST /orders/execute` → robin_stocks market order; tradability preflight, idempotency guard, OrderAttempt audit log
- Scheduler: `POST /api/signals/run` (secret-keyed, cron-job.org at 8:30 AM ET); `GET /health` liveness ping every 10 min
- Codebase: ~2,000 TypeScript LOC | ~9,750 C# LOC | ~1,000 Python LOC (auth_service core)
- Pending human setup: CRON_SECRET env var on Render, cron-job.org job configuration

## Constraints

- **Tech stack**: Angular 17, ASP.NET Core 10, Python FastAPI, SQLite — no new databases
- **Deployment**: Netlify (frontend), Render (backend + auth service) — Docker for backend services
- **Robinhood**: Must go through Python auth service (robin_stocks) for order placement
- **Budget**: Free tier services — minimize external API calls, batch where possible

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| JWT auth over session cookies | Stateless, works across services | ✓ Good |
| SQLite over PostgreSQL | Simplicity, no managed DB cost | ✓ Good |
| Python auth service for Robinhood | Official OAuth broken for third-party; robin_stocks works | ✓ Good |
| Numeric user IDs (not username) | Needed for proper multi-user token isolation | ✓ Good |
| Human approval before order execution | Safety-first; autonomous trading too risky for v1 | ✓ Good — users appreciated the confirmation step |
| Hybrid ML + LLM for trade signals | ML detects patterns, Gemini reasons — better than either alone | ✓ Good — evidence field links signal values to reasoning |
| pandas-ta-classic over pandas-ta | pandas-ta 0.4.71b0 incompatible with Python 3.14 (numba dependency) | ✓ Good — drop-in replacement, identical API |
| Fire-and-forget Task.Run for pipeline trigger | 202 Accepted immediately; pipeline runs in background scope | ✓ Good — cron endpoint returns before pipeline completes |
| IServiceScopeFactory for background DI scope | Proper async disposal in fire-and-forget context | ✓ Good — prevents scope lifetime violations |

## Evolution

This document evolves at phase transitions and milestone boundaries.

**After each phase transition** (via `/gsd-transition`):
1. Requirements invalidated? → Move to Out of Scope with reason
2. Requirements validated? → Move to Validated with phase reference
3. New requirements emerged? → Add to Active
4. Decisions to log? → Add to Key Decisions
5. "What This Is" still accurate? → Update if drifted

**After each milestone** (via `/gsd-complete-milestone`):
1. Full review of all sections
2. Core Value check — still the right priority?
3. Audit Out of Scope — reasons still valid?
4. Update Context with current state

---
*Last updated: 2026-12-07 after Phase 7 (UI Rebuild)*
