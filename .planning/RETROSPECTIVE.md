# Project Retrospective

*A living document updated after each milestone. Lessons feed forward into future planning.*

---

## Milestone: v1.0 — AI Trading Intelligence

**Shipped:** 2026-11-24
**Phases:** 6 | **Plans:** 15 (14 executed + 1 human verification checkpoint) | **Commits:** 131

### What Was Built

- Python signal engine: 8 technical indicators + VADER news sentiment + composite scoring per watchlist stock
- Gemini 2.5 Flash reasoning layer via Semantic Kernel: structured Buy/Hold/Sell with evidence field, plain-English reasoning, risk level, and market-aware expiry
- Angular approval dashboard: expandable signal breakdown cards, inline confirmation, expiry display, Analyze Now
- Full order execution pipeline: tradability preflight, robin_stocks market order, idempotency guard, OrderAttempt audit log
- Secret-keyed cron trigger endpoint + GET /health keepalive for daily automated pipeline scheduling
- Four pre-existing multi-user isolation and logging bugs fixed before any feature work began

### What Worked

- **Correctness-first ordering** — fixing all four bugs in Phase 1 before writing any new feature code prevented silent corruption in every downstream phase; the dependency chain enforced this
- **TDD red-green throughout** — every phase started with failing tests; .NET xUnit and Python pytest were consistent anchors
- **Phase scoping** — single-responsibility phases (signal engine separated from reasoning layer) made failures easy to isolate
- **Code review gate per phase** — REVIEW.md + REVIEW-FIX.md pattern caught security and correctness issues (constant-time secret comparison, null guards, error message leakage) before they accumulated

### What Was Inefficient

- **Roadmap progress table never updated** — the ROADMAP.md progress table still showed "Planning complete / 0/N" at milestone end; should update it after each phase completes
- **STATE.md velocity metrics not tracked** — the performance metrics section was never populated during execution; not useful without data
- **Phase 04-03 as a "human verification plan"** — a checkpoint plan that can't be executed by the AI creates ambiguity; better to encode verification criteria in the PLAN.md itself and track UAT separately
- **pandas-ta compatibility surprise** — Python 3.14 / numba incompatibility with pandas-ta wasn't caught in pre-research; a quick `pip install` test before planning would have surfaced this in Phase 2 research

### Patterns Established

- **ICurrentUserService injection everywhere** — never source user ID from request body; always from JWT claims via `ICurrentUserService`
- **Generic error messages in HTTP responses** — full exception string goes only to logger, never to response body
- **Fire-and-forget with IServiceScopeFactory** — `CreateAsyncScope()` for background DI tasks prevents scope lifetime violations
- **404 for IDOR prevention** — return 404 (not 403) for wrong-user resource access to prevent enumeration
- **EF migration per phase** — one focused migration per phase keeps schema history readable

### Key Lessons

1. **Fix isolation bugs before adding features** — multi-user data isolation bugs are the most dangerous to defer; they silently corrupt every new feature built on top
2. **Evidence retry pattern for LLM validation** — a single retry with a correction hint appended to the prompt is sufficient to enforce structured output from Gemini; don't add more retries
3. **Composite scoring weights should be locked early** — RSI(25%) + MACD(25%) + volume(20%) + momentum(20%) + sentiment(10%) was debated; locking in Phase 2 and not revisiting saved time
4. **pandas-ta library vet before coding** — verify Python library compatibility with the target runtime version in research before writing any implementation code

### Cost Observations

- Model: claude-sonnet-4-6 throughout
- Sessions: ~8-10 estimated
- Notable: Phase 2 (signal engine) was the highest-complexity phase due to pandas-ta compatibility issue — required library swap mid-implementation

---

## Cross-Milestone Trends

### Process Evolution

| Milestone | Phases | Plans | Key Change |
|-----------|--------|-------|------------|
| v1.0 | 6 | 15 | First milestone — baseline established |

### Cumulative Quality

| Milestone | xUnit Tests | pytest Tests | Key Patterns |
|-----------|-------------|--------------|--------------|
| v1.0 | ~40 | ~20 | TDD red-green, code review per phase |

### Top Lessons (Verified Across Milestones)

1. Fix data isolation bugs before feature work — they corrupt everything built on top
2. Single-responsibility phases make failures easy to isolate and fix
