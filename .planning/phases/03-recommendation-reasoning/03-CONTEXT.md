# Phase 3: Recommendation & Reasoning - Context

**Gathered:** 2026-11-23
**Status:** Ready for planning
**Mode:** Auto-generated (--auto flag, all recommendations auto-accepted)

<domain>
## Phase Boundary

The .NET backend fetches the authenticated user's watchlist symbols, calls the Python signal engine (`POST /signals/compute`), feeds the results to Gemini 2.5 Flash via Semantic Kernel, and persists structured Buy/Hold/Sell recommendations with expiry to the database. A `GET /api/recommendations` endpoint returns only non-expired recommendations for the authenticated user.

**Requirements covered:** REC-01, REC-02, REC-03, REC-04, REC-05

**Success criteria:**
1. Stored recommendation has Action (Buy/Hold/Sell), Strength (Strong/Moderate/Weak)
2. Evidence field quotes at least one specific signal value — generic text triggers one retry
3. One-sentence plain-English reasoning field for non-technical users
4. RiskLevel field exactly one of Low/Medium/High
5. GeneratedAt + ExpiresAt (GeneratedAt + 4 hours or next market close, whichever sooner); GET endpoint returns only non-expired records

**Important discovery:** `TradeRecommendation` entity was created in Phase 1 (commit eae6599e) but accidentally deleted in Phase 2 (commit 5c46e471). Phase 3 must restore and extend this entity rather than creating from scratch.

</domain>

<decisions>
## Implementation Decisions

### Gemini Integration Approach
- New dedicated service `RecommendationService` in `Stockr.Infrastructure/Recommendations/` — keep separate from `TradingAgentService` which handles chat; cleaner single-responsibility separation
- Call Python signal engine via `HttpClient` with `ISignalServiceClient` abstraction — mirrors existing `RobinhoodMcpClient` pattern; `SignalService:BaseUrl` env var (default `http://localhost:8000`)
- Gemini prompt requests structured JSON output directly — parse and validate field values against allowed enums; if Evidence is generic (no signal values quoted), retry once then accept
- Use same `gemini-2.5-flash` model and `GOOGLE_AI_API_KEY` already configured for `TradingAgentService`

### TradeRecommendation Entity Design
- Restore and expand `TradeRecommendation` in `Stockr.Domain/Trading/TradeRecommendation.cs` with new fields: `Action` (string), `Strength` (string), `Evidence` (string), `Reasoning` (string), `RiskLevel` (string), `GeneratedAt` (DateTime), `ExpiresAt` (DateTime)
- Keep existing Phase 1 fields: Id, UserId, Symbol, Side, Quantity, Status, CreatedAt, UpdatedAt — backward compatible with any tests that survived
- EF migration: `ExpandTradeRecommendations` — restores DbSet and adds new columns; DbContext needs `DbSet<TradeRecommendation> TradeRecommendations` restored
- Index on `(UserId, ExpiresAt)` for the GET endpoint's non-expired filter

### API Design & Persistence
- New `RecommendationsController` at `/api/recommendations` with two endpoints:
  - `POST /api/recommendations/analyze` — triggers signal fetch → Gemini reasoning → persist for user's watchlist (202 Accepted, runs synchronously for now)
  - `GET /api/recommendations` — returns non-expired records for authenticated user, ordered by composite score descending
- Both endpoints require `[Authorize]` — user ID from `ICurrentUserService.GetUserId()`
- `IRecommendationRepository` abstraction for persistence — follows existing `IWatchlistRepository` pattern

### Expiry Calculation
- ExpiresAt = GeneratedAt + 4 hours unless next market close (4:00 PM ET) is sooner
- Market hours check: if current time is before 4 PM ET on a weekday, ExpiresAt = today 4 PM ET; otherwise ExpiresAt = GeneratedAt + 4 hours
- Helper method in domain or service: `GetExpiresAt(DateTime generatedAt)`

### Testing Strategy
- Unit test: Gemini response validation logic (evidence check, retry on generic response, enum validation)
- Unit test: Expiry calculation helper with edge cases (before/after market close, weekend)
- Integration test: Full pipeline mocked at `ISignalServiceClient` level — verify recommendation is persisted with all required fields
- xUnit pattern matching existing `Stockr.Tests` project

### Claude's Discretion
- Exact Gemini prompt wording (must produce JSON with Action/Strength/Evidence/Reasoning/RiskLevel)
- Whether to process symbols sequentially or in a batch Gemini call
- Maximum evidence length before truncation
- Status field value for newly generated recommendations ("Active" vs keeping "Pending")

</decisions>

<code_context>
## Existing Code Insights

### Reusable Assets
- `TradingAgentService.cs` — Semantic Kernel + Gemini 2.5 Flash integration pattern; reuse `BuildKernel()` approach and same model/API key config
- `WatchlistRepository.cs` — `GetSymbolsAsync(userId)` returns user's watchlist; call this to get symbols for analysis
- `StockrDbContext.cs` — EF Core DbContext; add `DbSet<TradeRecommendation>` following existing entity registration pattern
- `ICurrentUserService` / `CurrentUserService` — `GetUserId()` returns numeric user ID string; inject into new controller

### Established Patterns
- Controller pattern: `[ApiController]`, `[Authorize]`, constructor-inject services, try-catch with `_logger.LogError`
- Repository pattern: Interface in Application layer, implementation in Infrastructure with EF Core
- DI registration: `DependencyInjection.cs` in both Application and Infrastructure
- HttpClient: `AddHttpClient<IInterface, Implementation>()` pattern for external service clients
- Entity pattern: Public properties with `= string.Empty` defaults, `DateTime.UtcNow` defaults

### Integration Points
- `POST /signals/compute` on auth service returns `SignalResponse` with `List<SymbolSignal>` — each has `symbol`, `signal` ("ok"/"insufficient_data"), `composite_score`, `indicators` (RSI, MACD, etc.)
- Phase 4 (Approval Dashboard) will call `GET /api/recommendations` — ensure response includes all fields needed for card display
- Phase 6 (Scheduler) will call `POST /api/recommendations/analyze` externally — endpoint must be callable with just the auth token

</code_context>

<specifics>
## Specific Ideas

The `TradeRecommendation` entity expansion must be non-destructive — the EF migration must ADD columns, not recreate the table. The existing Phase 1 migration created the table; Phase 3 migration adds the new Gemini fields to it.

Symbols returning `signal: "insufficient_data"` from the signal engine should be skipped (no recommendation generated) rather than passed to Gemini with null indicators.

The evidence quality check should look for numeric values in the string (e.g., regex for digit + optional decimal) — if no numbers found, treat as generic and retry once.

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope.

</deferred>
