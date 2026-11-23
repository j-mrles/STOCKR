# Phase 1: Bug Fixes - Context

**Gathered:** 2026-11-23
**Status:** Ready for planning
**Mode:** Auto-generated (infrastructure phase — discuss skipped)

<domain>
## Phase Boundary

Eliminate four correctness bugs that silently break multi-user data isolation, logging, and order state before any new feature code is written.

**Requirements covered:** FIX-01, FIX-02, FIX-03, FIX-04

**Success criteria:**
1. TradingGuardrails queries and records daily spend under the authenticated user's ID, not "default" — two different logged-in users have independent daily limits
2. RobinhoodOAuthService stores and retrieves tokens under the authenticated user's numeric ID — connecting Robinhood as user "1" does not leave a token under "default"
3. Calling the ExecuteTrade endpoint with a valid symbol creates a Pending recommendation record in the database instead of returning a fake success with no DB write
4. All caught exceptions in AgentController, RobinhoodOAuthService, and RobinhoodAuthController emit structured log entries via ILogger<T> that appear in Render's log stream

</domain>

<decisions>
## Implementation Decisions

### Claude's Discretion
All implementation choices are at Claude's discretion — pure infrastructure/bug-fix phase with no user-facing behavior.

Key implementation notes from research:
- TradingGuardrails.cs: inject ICurrentUserService, replace hardcoded "default" on lines 35 and 48
- RobinhoodOAuthService.cs: thread authenticated user ID through all 5 OAuth methods (ExchangeCodeAsync, RefreshTokenAsync, GetValidTokenAsync, IsConnectedAsync, DisconnectAsync)
- AgentController.ExecuteTrade: create a TradeRecommendation entity with Status=Pending and persist via EF Core — do NOT place any real orders yet (order execution is Phase 5)
- ILogger<T>: inject into AgentController, RobinhoodOAuthService, RobinhoodAuthController — replace every Console.WriteLine with appropriate logger.LogError/LogWarning/LogInformation

</decisions>

<code_context>
## Existing Code Insights

### Files to modify
- `backend/src/Stockr.Api/Controllers/AgentController.cs` — ExecuteTrade stub + Console.WriteLine
- `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs` — hardcoded "default" UserId + Console.WriteLine
- `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs` — Console.WriteLine
- `backend/src/Stockr.Domain/Trading/TradingGuardrails.cs` — hardcoded "default" UserId

### New files needed
- EF Core migration for TradeRecommendations table (needed by ExecuteTrade fix in FIX-03)
- TradeRecommendation domain entity (if not already exists)

### Established patterns
- ICurrentUserService already exists and returns numeric user ID as string
- EF Core pattern already established — follow existing entity/DbContext conventions
- ILogger<T> pattern: constructor inject, use _logger field

</code_context>

<specifics>
## Specific Ideas

No specific UI requirements — all changes are backend correctness fixes.

TradeRecommendation entity for FIX-03 should be minimal for now (Symbol, UserId, Status, CreatedAt) — it will be expanded in Phase 3 when Gemini reasoning is added.

</specifics>

<deferred>
## Deferred Ideas

None — phase scope is tightly defined to the 4 bug fixes.

</deferred>
