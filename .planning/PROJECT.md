# STOCKR

## What This Is

STOCKR is a personal AI-powered stock trading dashboard for Javier. It connects to a real Robinhood account, displays portfolio positions and watchlist, and uses AI to analyze trade opportunities and execute orders with user approval. It runs as three services: an Angular frontend on Netlify, an ASP.NET Core API on Render, and a Python FastAPI auth service for Robinhood integration.

## Core Value

The AI analyzes your watchlist and tells you when and why to trade — you stay in control by approving before anything executes.

## Current Milestone: v1.0 AI Trading Intelligence

**Goal:** Build a hybrid ML + LLM system that analyzes the watchlist daily, generates trade recommendations with reasoning, and lets the user approve/reject before any order is placed.

**Target features:**
- ML signal engine — technical indicators (RSI, MACD, Bollinger Bands, moving averages), news sentiment scores, volume anomalies, price momentum per watchlist stock
- Gemini reasoning layer — feed ML signals to Gemini to produce structured Buy/Hold/Sell recommendation with explanation
- Trade approval dashboard — in-app UI showing pending recommendations with Gemini's reasoning; approve or reject
- Scheduled + manual trigger — daily pre-market run AND a manual "Analyze now" button in the dashboard
- Actual order execution — close the gap where ExecuteTrade logs but never places real Robinhood orders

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

- Three-service architecture: Angular (Netlify) + ASP.NET Core (Render) + Python FastAPI (Render)
- Robinhood integration uses robin_stocks Python library — official OAuth doesn't support third-party web apps
- ExecuteTrade endpoint in AgentController currently logs trades but does NOT place orders (known TODO)
- RobinhoodOAuthService has a hardcoded "default" UserId bug — tokens stored with wrong user ID
- Three overlapping Robinhood auth paths exist (DirectApiClient, OAuthService, FastAPI service) — needs consolidation
- ML signal computation complete — `POST /signals/compute` in Python auth service returns indicators, sentiment, and composite score (Phase 2 complete)
- Recommendation & Reasoning complete — `.NET` backend calls signal engine, invokes Gemini 2.5 Flash via Semantic Kernel, persists structured Buy/Hold/Sell recommendations with expiry (Phase 3 complete)
- `POST /api/recommendations/analyze` and `GET /api/recommendations` endpoints live; evidence retry, enum validation, and market-close expiry calculation in place
- MarketStack API available for price history needed by technical indicators
- TheNewsAPI available for news sentiment per ticker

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
| Human approval before order execution | Safety-first; autonomous trading too risky for v1 | Validated in Phase 4 |
| Hybrid ML + LLM for trade signals | ML detects patterns, Gemini reasons — better than either alone | Validated in Phase 3 |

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
*Last updated: 2026-11-24 — Phase 6 complete — full v1.0 pipeline with scheduler automation and liveness keepalive*
