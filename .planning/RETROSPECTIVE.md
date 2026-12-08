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

## Milestone: v1.1 — UI Rebuild

**Shipped:** 2026-12-07
**Phases:** 1 | **Plans:** 18 (12 planned + 6 gap closures) | **Commits:** 113 (phase 07)

### What Was Built

- K · Deck design system: tokens, Bricolage Grotesque with metric-matched fallbacks, global primitives in `styles.scss`
- New app shell: glass header, desktop text nav, phone tab bar with raised Approvals circle, account-menu popover
- `SignalDeckComponent` — approval logic moved verbatim into a card deck on Approvals and the top of Home
- Every remaining page (Landing, Login, Register, Portfolio, Analytics, News, Trading, Settings, Learn, stock chart) rebuilt on K surfaces
- Backend-free mocked Playwright harness, axe a11y suite (22 route + 6 overlay scans), review browser; merged as PR #43

### What Worked

- **Safety-critical flow first** — building the deck end to end (Wave 3) before cosmetic pages, with tests proving zero order requests before Confirm, made the real-money risk explicit and pinned early
- **Mock that aborts order-capable requests** — let every visual and a11y test run with no backend and no chance of a real Robinhood order
- **Locked decisions with reversibility tags** (D-01..D-18) — one-way steps (merge to main) were gated by an explicit human checkpoint
- **Debug sessions → targeted gap plans** — three UAT issues each got a diagnosed root cause and a one-property fix (e.g. `flex-shrink: 0`) with geometry/regression tests

### What Was Inefficient

- **No `/gsd-new-milestone` before Phase 7** — the phase ran under the closed v1.0 milestone with "Requirements: TBD" and a stale REQUIREMENTS.md, which made closeout an override and forced requirements to be reconstructed after the fact
- **6 gap-closure plans after merge** — chart race, font-swap shift and phone spacing were only caught at human UAT/UI review; perceptual checks at 390px earlier in the phase would have caught several
- **Debug sessions left open** after their fixes shipped — they surfaced as audit items at close
- **Live-backend specs can't run on this machine** (no .NET SDK) — D-11 coverage relies on selector preservation, not execution

### Patterns Established

- **Request-count assertions for money paths** — assert exactly 0 order requests before Confirm and exactly 1 after
- **Geometry/hit tests for layout bugs** — pin the fix numerically (circle size, lift, clearance) instead of screenshots
- **Theme read once from CSS tokens** for canvas-based charts (`CHART_PALETTE`), keeping one source of truth
- **Audit rule A7** — automated ≥44px touch target sweep

### Key Lessons

1. Open a new milestone for any post-ship phase, even a "just restyle" — it keeps requirements and closeout honest
2. For visual rebuilds, review at phone width before merge, not after — most gap closures were 390px issues
3. Close debug sessions as part of the fix plan, not at milestone close

### Cost Observations

- Model mix: not tracked this milestone
- Sessions: multiple (6-day span, 2026-12-02 → 2026-12-07)
- Notable: 18 plans for one frontend phase — the largest single phase so far; gap closures were small (6-40 min each)

---

## Cross-Milestone Trends

### Process Evolution

| Milestone | Phases | Plans | Key Change |
|-----------|--------|-------|------------|
| v1.0 | 6 | 15 | First milestone — baseline established |
| v1.1 | 1 | 18 | Frontend-only rebuild; mocked Playwright + axe gates; human merge checkpoint |

### Cumulative Quality

| Milestone | xUnit Tests | pytest Tests | Key Patterns |
|-----------|-------------|--------------|--------------|
| v1.0 | ~40 | ~20 | TDD red-green, code review per phase |
| v1.1 | (unchanged) | (unchanged) | Mocked Playwright deck/a11y/geometry suites; UAT 5/5; verification 19/19 |

### Top Lessons (Verified Across Milestones)

1. Fix data isolation bugs before feature work — they corrupt everything built on top
2. Single-responsibility phases make failures easy to isolate and fix
3. Pin safety-critical behavior with tests before polishing around it (v1.0 isolation bugs, v1.1 order-request counts)
