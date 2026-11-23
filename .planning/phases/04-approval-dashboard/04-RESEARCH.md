# Phase 4: Approval Dashboard - Research

**Researched:** 2026-11-23
**Domain:** Angular 17+ frontend (signals, accordion cards, confirmation UX) + .NET 10 backend (approve/reject endpoints, indicator persistence)
**Confidence:** HIGH

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions
- Accordion-style expand in place — no modal overlay; keeps user in context of the full list
- Compact default: symbol, verdict badge, strength, one-sentence reasoning, risk level, expiry chip
- Expanded: adds full signal breakdown section below the summary row
- Verdict badges: Buy=green (var(--color-accent)), Sell=red (#ff6a8a), Hold=neutral (#bfbfbf) — reuses existing sentiment palette from HomeComponent
- Expired cards: reduced opacity (0.5), expired chip, Approve/Reject buttons hidden (not disabled — hidden to prevent mis-click)
- Inline confirmation: clicking Approve/Reject replaces the action buttons with a confirmation row inside the same card — no modal
- Confirmation text matches ROADMAP spec: "You are about to place a market buy order for AAPL. Confirm?" (action verb matches verdict)
- Confirm + Cancel buttons in confirmation row; Cancel returns to Approve/Reject state
- Post-action: card shows outcome badge ("Approved" / "Rejected") and buttons disappear; card stays in list until page refresh
- Reject does NOT place an order — it just marks the recommendation rejected; confirmation text: "Reject this recommendation for SYMBOL?"
- "Analyze Now" lives at top of page above card list; during analysis button disabled with spinner text "Analyzing..."
- Debounce: 5-second hard disable after click (regardless of response timing)
- On success: refresh card list (re-fetch GET /api/recommendations), update "Last run: X minutes ago" timestamp
- On error: show inline error message below the button ("Analysis failed. Please try again.")
- Last-run timestamp persisted in component signal only (not localStorage) — resets on page navigation
- New `RecommendationsService` in `frontend/src/app/core/recommendations/recommendations.service.ts`
- Methods: `getRecommendations(): Observable<RecommendationResponse[]>` and `triggerAnalysis(): Observable<{ count: number }>`
- Component state via Angular signals: `recommendations`, `loading`, `analyzing`, `analyzeError`, `lastRunAt`
- Per-card UI state (expanded, pendingConfirm) tracked in a signal-based map keyed by recommendation id
- Route: `/approvals` with `authGuard`, added to `app.routes.ts`
- Navigation link added to `app.component.ts` links array (shown for authenticated users)

### Claude's Discretion
- Exact signal breakdown label formatting (e.g., "RSI: 64.2" vs "RSI 64.2 (Overbought)")
- Loading skeleton vs. spinner for initial card list fetch
- Whether to show an empty state illustration or plain text when no recommendations exist

### Deferred Ideas (OUT OF SCOPE)
- Real-time WebSocket updates for new recommendations — polling or manual refresh is sufficient for v1.0
- Sorting/filtering the recommendation list — single user, small list, not needed yet
- Persisting last-run timestamp to localStorage — resets on navigation, acceptable for v1.0
- Approve/Reject API calls that actually place orders — Phase 5 responsibility; Phase 4 wires the UI flow only
</user_constraints>

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| DASH-01 | User sees pending recommendations as cards (one per symbol) on a dedicated dashboard | `GET /api/recommendations` exists and returns non-expired records ordered by composite score; `RecommendationsService.getRecommendations()` will call it |
| DASH-02 | User can expand a recommendation card to see the full signal breakdown (RSI, MACD, sentiment, etc.) | **GAP FOUND**: Indicator data is not persisted in `TradeRecommendation`; `RecommendationResponse` has no indicator fields. Backend must add `IndicatorsJson` column + return in DTO. See Critical Gap section. |
| DASH-03 | Each card shows the recommendation age and expiry time | `GeneratedAt` and `ExpiresAt` fields exist in `RecommendationResponse`; frontend computes elapsed time and remaining time from these UTC timestamps |
| DASH-04 | User can approve or reject a recommendation (equal-weight buttons, no default) | Approve/Reject backend endpoints do NOT exist yet. Phase 4 adds stub endpoints returning 202 Accepted; full order logic is Phase 5 |
| DASH-05 | Approval requires an explicit confirmation step before any order is placed | Inline confirmation row replaces action buttons; frontend-only state machine |
| DASH-06 | User can manually trigger analysis with an "Analyze now" button (debounced, shows last-run timestamp) | `POST /api/recommendations/analyze` exists and returns `{ count: number }` with 202 Accepted |
</phase_requirements>

---

## Summary

Phase 4 is primarily a frontend build: an Angular standalone component at `/approvals` rendering recommendation cards with accordion expansion, inline confirmation, and an "Analyze Now" trigger. The backend work is smaller but critical: two new stub endpoints (`POST /recommendations/{id}/approve` and `POST /recommendations/{id}/reject`) must be added, and — most importantly — the `TradeRecommendation` entity must be extended to persist indicator data so the signal breakdown can be displayed (DASH-02).

**Critical gap from Phase 3:** The `RecommendationService.AnalyzeAsync` method receives a `SymbolSignalDto` with structured `IndicatorDataDto` (RSI, MACD, Bollinger Bands, EMA/SMA, volume z-score, momentum, sentiment) but discards it after sending to Gemini. The `TradeRecommendation` entity stores only the Gemini output fields (action, strength, evidence string, reasoning, risk level). There is no column in the database — and no field in `RecommendationResponse` — for the individual signal values. To satisfy DASH-02, the plan must include serializing `IndicatorDataDto` as a JSON blob column on `TradeRecommendation`, mapping it through `RecommendationResponse`, and deserializing it in the Angular component.

The Angular work follows established project patterns precisely: `ChangeDetectionStrategy.OnPush`, Angular signals for all UI state, `inject()` for DI, `@Injectable({ providedIn: 'root' })` service, CommonModule imports, and the `data-verdict` attribute-based CSS approach (mirroring `data-sentiment` in `HomeComponent`). No new libraries are required.

**Primary recommendation:** Build the backend indicator persistence fix first (new EF Core migration + updated DTO + updated service), then build the Angular component against the enriched `RecommendationResponse` shape.

---

## Standard Stack

### Core (Frontend)
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| Angular | 17+ (project) | Component framework | Already in use |
| @angular/core signals | Built-in | Reactive UI state | Established project pattern — all pages use it |
| @angular/common | Built-in | NgIf, NgFor, DatePipe, AsyncPipe | Used by all components |
| @angular/router | Built-in | Route registration, `authGuard` | Already wires all protected routes |
| rxjs | Built-in | Observable-based HTTP, debounce | Used by all services |

### Core (Backend)
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| .NET 10 / ASP.NET Core | 10.0 | Controller endpoints | Project target framework |
| Entity Framework Core | Included | Migration for new column | Already used for all persistence |
| xunit + Moq | 2.9.3 / 4.20.72 | Unit tests | Established backend test stack |

### No new packages required
Phase 4 introduces no new npm packages or NuGet packages. All needed capabilities exist in the current stack.

---

## Architecture Patterns

### Recommended Project Structure (new files)
```
frontend/src/app/
├── core/
│   └── recommendations/
│       └── recommendations.service.ts        # NEW
├── pages/
│   └── approvals/
│       ├── approvals.component.ts            # NEW
│       ├── approvals.component.html          # NEW
│       └── approvals.component.scss          # NEW

backend/src/
├── Stockr.Domain/Trading/
│   └── TradeRecommendation.cs               # EDIT — add IndicatorsJson property
├── Stockr.Application/Recommendations/Dtos/
│   └── RecommendationResponse.cs            # EDIT — add IndicatorData field
├── Stockr.Infrastructure/
│   ├── Recommendations/
│   │   └── RecommendationService.cs         # EDIT — persist IndicatorsJson
│   ├── Persistence/
│   │   └── RecommendationRepository.cs      # EDIT — add UpdateStatusAsync
│   └── Migrations/
│       └── [timestamp]_AddIndicatorsJson.cs  # NEW — EF Core migration
├── Stockr.Api/Controllers/
│   └── RecommendationsController.cs         # EDIT — add approve/reject endpoints
```

### Pattern 1: Angular Signal-Based Per-Card State Map
**What:** A `WritableSignal<Map<number, CardUiState>>` where `CardUiState = { expanded: boolean, pendingConfirm: 'approve' | 'reject' | null, outcome: 'approved' | 'rejected' | null }`. Keyed by recommendation id.
**When to use:** When multiple list items need independent, non-shared UI state without cluttering the item data model.

```typescript
// Source: [VERIFIED: existing project pattern — trading.component.ts uses per-message state similarly]
interface CardUiState {
  expanded: boolean;
  pendingConfirm: 'approve' | 'reject' | null;
  outcome: 'approved' | 'rejected' | null;
}

readonly cardState = signal<Map<number, CardUiState>>(new Map());

toggleExpand(id: number): void {
  this.cardState.update(map => {
    const current = map.get(id) ?? { expanded: false, pendingConfirm: null, outcome: null };
    const next = new Map(map);
    next.set(id, { ...current, expanded: !current.expanded });
    return next;
  });
}
```

### Pattern 2: Verdict Badge Using data-attribute CSS
**What:** Set `[attr.data-verdict]="rec.action"` on the badge span; CSS rules target `[data-verdict="Buy"]`, `[data-verdict="Sell"]`, `[data-verdict="Hold"]` — same mechanism as `data-sentiment` in `HomeComponent`.
**When to use:** Avoids `[ngStyle]` or inline style bindings for state-driven color; keeps styling in SCSS.

```html
<!-- Source: [VERIFIED: home.component.html data-sentiment pattern] -->
<span class="verdict-badge" [attr.data-verdict]="rec.action">{{ rec.action }}</span>
```

```scss
/* mirrors home.component.scss data-sentiment pattern */
[data-verdict="Buy"]  { background: rgba(14,165,233,0.1); color: var(--accent); }
[data-verdict="Sell"] { background: rgba(255,106,138,0.1); color: #ff6a8a; }
[data-verdict="Hold"] { background: var(--gradient-subtle); color: #bfbfbf; }
```

### Pattern 3: 5-Second Debounce on "Analyze Now"
**What:** Set `analyzing` signal to true on click, disable the button, start a `setTimeout` for 5 seconds, re-enable regardless of response timing.

```typescript
// Source: [ASSUMED — standard Angular pattern, no library needed]
triggerAnalysis(): void {
  if (this.analyzing()) return;
  this.analyzing.set(true);
  this.analyzeError.set(null);

  // Hard 5-second debounce: re-enable button after 5s regardless of response
  const debounceTimer = setTimeout(() => this.analyzing.set(false), 5000);

  this.recommendationsService.triggerAnalysis().subscribe({
    next: () => {
      this.lastRunAt.set(new Date());
      this.loadRecommendations();
    },
    error: () => {
      this.analyzeError.set('Analysis failed. Please try again.');
      clearTimeout(debounceTimer);
      this.analyzing.set(false);
    }
  });
}
```

### Pattern 4: Relative Time Display (Age + Expiry)
**What:** `DatePipe` from `@angular/common` can format absolute dates, but relative time ("3 hours ago") requires a simple helper method or a getter. Use an `interval`-based refresh OR compute once on load — given CONTEXT.md says per-card expiry state is computed at load time, a helper method called in the template is sufficient.

```typescript
// Source: [ASSUMED — no library required; similar to home.component.ts formatPercent/formatCurrency helpers]
getAge(generatedAt: string): string {
  const diffMs = Date.now() - new Date(generatedAt).getTime();
  const mins = Math.floor(diffMs / 60000);
  if (mins < 60) return `${mins}m ago`;
  const hrs = Math.floor(mins / 60);
  return `${hrs}h ago`;
}

isExpired(expiresAt: string): boolean {
  return new Date(expiresAt) <= new Date();
}
```

### Pattern 5: Backend Approve/Reject Stubs
**What:** Two new endpoints on `RecommendationsController` that update `Status` on the recommendation to "Approved" or "Rejected". Phase 5 adds the actual order placement logic.

```csharp
// Source: [VERIFIED: existing RecommendationsController structure]
[HttpPost("{id}/approve")]
[ProducesResponseType(StatusCodes.Status202Accepted)]
public async Task<IActionResult> Approve(int id, CancellationToken ct)
{
    var userId = GetUserId();
    if (userId == 0) return Unauthorized();
    await _recommendationService.SetStatusAsync(id, userId, "Approved", ct);
    return Accepted();
}

[HttpPost("{id}/reject")]
[ProducesResponseType(StatusCodes.Status202Accepted)]
public async Task<IActionResult> Reject(int id, CancellationToken ct)
{
    var userId = GetUserId();
    if (userId == 0) return Unauthorized();
    await _recommendationService.SetStatusAsync(id, userId, "Rejected", ct);
    return Accepted();
}
```

### Anti-Patterns to Avoid
- **Modal for confirmation:** CONTEXT.md explicitly locks accordion-in-place. No `<dialog>`, no overlay.
- **Disabling expired buttons:** CONTEXT.md locks hidden (not disabled) for expired cards. `*ngIf` on the button row, not `[disabled]`.
- **`constructor()` injection:** Project uses `inject()` function exclusively. No constructor parameter injection in components or services.
- **`ngStyle` for verdict colors:** Use `data-verdict` attribute + CSS selector. Avoids inline style pollution and respects OnPush change detection.
- **Storing `analyzing` state via RxJS subject:** Use `signal(false)` per established project pattern.
- **Parsing the `Evidence` string to extract signal values:** The Evidence field is free text Gemini-generated prose. Do not attempt regex parsing for DASH-02. The structured `IndicatorsJson` backend field is the only reliable source.

---

## Critical Gap: Indicator Data Not Persisted (DASH-02)

**What the requirement says:** Expanding a card reveals RSI, MACD, Bollinger Band position, EMA/SMA values, volume anomaly, momentum, and sentiment score.

**What exists today:** `RecommendationResponse` has these fields:
```
Id, Symbol, Action, Strength, Evidence, Reasoning, RiskLevel, CompositeScore, GeneratedAt, ExpiresAt
```

`Evidence` is a string like `"RSI at 34.2 and MACD at -0.0123 suggest..."` — unstructured Gemini prose. There are no individual numeric fields for RSI, MACD, Bollinger Band values, etc.

**Root cause:** `RecommendationService.AnalyzeAsync` receives `SymbolSignalDto` with `IndicatorDataDto` (all numeric fields), passes them to Gemini in a formatted string prompt, then discards the structured data. Only the Gemini verdict fields are stored.

**Required fix (backend — must be part of Phase 4 plan):**

1. Add `string? IndicatorsJson` property to `TradeRecommendation` entity.
2. In `RecommendationService.AnalyzeAsync`, serialize `signal.Indicators` to JSON before discarding: `rec.IndicatorsJson = JsonSerializer.Serialize(signal.Indicators)`.
3. Create EF Core migration: `dotnet ef migrations add AddIndicatorsJson --project Stockr.Infrastructure --startup-project Stockr.Api`.
4. Add `IndicatorData? IndicatorData` to `RecommendationResponse` DTO, populated by deserializing `IndicatorsJson`.
5. Add corresponding TypeScript interface `IndicatorData` in the Angular service to match `IndicatorDataDto` field names (camelCase from JSON serializer).

**TypeScript interface:**
```typescript
// Source: [VERIFIED: SignalDtos.cs JsonPropertyName attributes]
export interface IndicatorData {
  rsi: number | null;
  macd: number | null;
  macd_histogram: number | null;
  macd_signal: number | null;
  bb_upper: number | null;
  bb_middle: number | null;
  bb_lower: number | null;
  ema_20: number | null;
  ema_50: number | null;
  sma_50: number | null;
  sma_200: number | null;
  volume_zscore: number | null;
  momentum_5d: number | null;
  momentum_20d: number | null;
  sentiment_score: number | null;
}

export interface RecommendationResponse {
  id: number;
  symbol: string;
  action: string;
  strength: string;
  evidence: string;
  reasoning: string;
  riskLevel: string;
  compositeScore: number | null;
  generatedAt: string;
  expiresAt: string;
  indicatorData: IndicatorData | null;  // new
}
```

**Existing recommendations in DB** (before migration): `IndicatorsJson` will be null for pre-existing rows. The UI must handle `indicatorData: null` gracefully — show "Signal data not available for this recommendation" in the expanded section.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Relative time formatting | Custom date library | Helper method (< 10 lines) | The requirement is only "X minutes/hours ago" — a small helper is sufficient; date-fns adds bundle size for no gain here |
| Debounce for "Analyze Now" | RxJS debounceTime operator | setTimeout (5s hard disable) | CONTEXT.md specifies 5-second hard disable; `debounceTime` on input streams is different and would not prevent double-fire after first request completes |
| Accordion animation | CSS animation library | CSS `max-height` transition | Project uses plain SCSS; no animation framework is in use |
| JSON serialization of IndicatorsJson | Custom serializer | `System.Text.Json.JsonSerializer.Serialize` | Already imported throughout backend |

---

## Common Pitfalls

### Pitfall 1: Expired Card Filtering
**What goes wrong:** `GET /api/recommendations` already filters `ExpiresAt > DateTime.UtcNow` server-side. But UTC timestamps cross-compared to `new Date()` on the client can mismatch if the server and client clocks differ, or if the page is left open past expiry.
**Why it happens:** `ExpiresAt` from the API is a UTC string. `new Date()` on the client uses local time internally but compares correctly if the string includes timezone info.
**How to avoid:** Treat `ExpiresAt` as a UTC ISO string; `new Date(expiresAt) <= new Date()` works correctly when the string ends in `Z` or has an offset. Verify that ASP.NET Core JSON serializes `DateTime` as UTC ISO 8601 (it does by default with `JsonSerializerOptions.PropertyNamingPolicy`).
**Warning signs:** Cards shown as expired immediately after page load; cards that should be expired still appear active.

### Pitfall 2: Signal Map Mutation with OnPush
**What goes wrong:** Directly mutating the `Map` inside the signal (e.g., `this.cardState().set(id, state)`) does not trigger OnPush change detection because the signal value reference doesn't change.
**Why it happens:** Angular's OnPush only re-renders when signal value reference changes.
**How to avoid:** Always use `signal.update(map => { const next = new Map(map); next.set(id, state); return next; })` — creates a new Map reference on every update.
**Warning signs:** Click to expand does nothing visually; confirmation row doesn't appear.

### Pitfall 3: Confirm Text Mismatch
**What goes wrong:** Confirmation text doesn't match the ROADMAP spec exactly.
**Why it happens:** Easy to generalize confirmation text ("Are you sure?") instead of matching the spec.
**How to avoid:** Per CONTEXT.md specifics, the text must be exactly: "You are about to place a market buy order for AAPL. Confirm?" — with the action verb matching the verdict. For Sell: "market sell order". For Reject: "Reject this recommendation for SYMBOL?"
**Warning signs:** Approval confirmation says "approve" for a Sell recommendation; reject confirmation says "place order."

### Pitfall 4: `analyzing` Flag Stuck True on HTTP Error
**What goes wrong:** If `triggerAnalysis()` errors and the `debounceTimer` is not cleared, the `analyzing` signal stays true for 5 seconds even after the error UI appears. If errors clear it immediately but the timer also fires, there's a double-false-set (benign but sloppy).
**Why it happens:** Timer and HTTP callbacks are concurrent.
**How to avoid:** In the error handler: `clearTimeout(debounceTimer); this.analyzing.set(false)`. In the success handler, let the timer run to enforce the debounce.

### Pitfall 5: EF Core Migration Ordering
**What goes wrong:** Running `dotnet ef migrations add` in the wrong project or without `--startup-project` fails because Stockr.Infrastructure doesn't have an entry point.
**Why it happens:** Multi-project solution with migrations in a class library.
**How to avoid:** Always run from the solution root: `dotnet ef migrations add AddIndicatorsJson --project backend/src/Stockr.Infrastructure --startup-project backend/src/Stockr.Api`. Then `dotnet ef database update --project backend/src/Stockr.Infrastructure --startup-project backend/src/Stockr.Api`.

### Pitfall 6: `GET /api/recommendations` returns expired records for already-expired-at-load cards
**What goes wrong:** The endpoint only returns non-expired records, so "expired cards that are visually distinct and cannot be approved" (from success criteria) will never appear — the backend already filters them out.
**Why it happens:** `GetActiveAsync` uses `ExpiresAt > DateTime.UtcNow` — expired records are excluded from the query.
**Resolution:** This is correct behavior. The expired-card UI state is for the edge case where a card expires WHILE the page is open (the user loaded the page at T=0, a card expires at T+2h, and the user hasn't refreshed). The initial load will not show expired cards. The expiry chip is still needed for time-remaining display.

---

## Code Examples

### RecommendationsService (Angular)
```typescript
// Source: [VERIFIED: WatchlistService pattern — watchlist.service.ts]
import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

@Injectable({ providedIn: 'root' })
export class RecommendationsService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  getRecommendations(): Observable<RecommendationResponse[]> {
    return this.http.get<RecommendationResponse[]>(`${this.config.apiUrl}/api/recommendations`);
  }

  triggerAnalysis(): Observable<{ count: number }> {
    return this.http.post<{ count: number }>(`${this.config.apiUrl}/api/recommendations/analyze`, {});
  }

  approve(id: number): Observable<void> {
    return this.http.post<void>(`${this.config.apiUrl}/api/recommendations/${id}/approve`, {});
  }

  reject(id: number): Observable<void> {
    return this.http.post<void>(`${this.config.apiUrl}/api/recommendations/${id}/reject`, {});
  }
}
```

### ApprovalsComponent skeleton
```typescript
// Source: [VERIFIED: HomeComponent + SettingsComponent patterns]
import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RecommendationsService } from '../../core/recommendations/recommendations.service';

@Component({
  selector: 'app-approvals',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './approvals.component.html',
  styleUrls: ['./approvals.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ApprovalsComponent implements OnInit {
  private readonly recommendationsService = inject(RecommendationsService);

  readonly recommendations = signal<RecommendationResponse[]>([]);
  readonly loading = signal(false);
  readonly analyzing = signal(false);
  readonly analyzeError = signal<string | null>(null);
  readonly lastRunAt = signal<Date | null>(null);
  readonly cardState = signal<Map<number, CardUiState>>(new Map());

  ngOnInit(): void {
    this.loadRecommendations();
  }

  loadRecommendations(): void { /* ... */ }
  triggerAnalysis(): void { /* ... */ }
  toggleExpand(id: number): void { /* ... */ }
  startConfirm(id: number, action: 'approve' | 'reject'): void { /* ... */ }
  cancelConfirm(id: number): void { /* ... */ }
  confirmAction(id: number): void { /* ... */ }
  getAge(generatedAt: string): string { /* ... */ }
  getTimeRemaining(expiresAt: string): string { /* ... */ }
  isExpired(expiresAt: string): boolean { /* ... */ }
}
```

### Route registration
```typescript
// Source: [VERIFIED: app.routes.ts existing pattern]
{
  path: 'approvals',
  component: ApprovalsComponent,
  canActivate: [authGuard]
}
```

### Navigation link
```typescript
// Source: [VERIFIED: app.component.ts links computed array]
{ label: 'Approvals', path: '/approvals' }
// Insert after 'Trading' or 'Analytics' in the authenticated links list
```

---

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| Constructor injection | `inject()` function | Angular 14+ | All project code uses `inject()` — do not use constructor params |
| `ngOnChanges` + `@Input()` | Angular Signals | Angular 17+ | Project uses signals for all mutable UI state; `ngOnChanges` not needed |
| `BehaviorSubject` for state | `WritableSignal` | Angular 17+ | Simpler, no `.value` getter, works with OnPush natively |

---

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | 5-second hard disable via `setTimeout` satisfies the CONTEXT.md debounce spec | Architecture Patterns, Pattern 3 | Low — CONTEXT.md says "5-second hard disable after click (regardless of response timing)" which is exactly what setTimeout achieves |
| A2 | `GET /api/recommendations` will never return expired cards (server-side filter) so expired-card UI only matters for cards that expire while the page is open | Common Pitfalls, Pitfall 6 | Low — verified by reading `GetActiveAsync` query (`ExpiresAt > DateTime.UtcNow`) |
| A3 | Angular `DatePipe` is sufficient for absolute timestamps; a small helper method is sufficient for relative time | Standard Stack, Don't Hand-Roll | Low — requirement only needs "X hours ago" and "expires in Y hours", not full internationalized relative time |

---

## Open Questions

1. **Signal breakdown for pre-Phase-4 recommendations**
   - What we know: Existing recommendations in the DB have no `IndicatorsJson` (column will be added by migration as nullable)
   - What's unclear: Should the UI silently hide the signal section or show a message?
   - Recommendation: Show "Signal data unavailable for this recommendation" in the expanded section when `indicatorData` is null. No data loss, graceful degradation.

2. **Approve/Reject endpoint behavior when id not found or not owned by user**
   - What we know: `GetUserId()` extracts the authenticated user id; the stub endpoints call `SetStatusAsync(id, userId, ...)`
   - What's unclear: Should the stub return 404 if `id` not found, or just 202?
   - Recommendation: Return 404 if the recommendation doesn't exist or doesn't belong to the user. This matches the pattern for other resource-scoped endpoints and prevents id-guessing.

3. **Navigation link position**
   - What we know: Current `links` array order is Home, Analytics, News, Trading, Portfolio, Settings, Learn
   - What's unclear: Where does "Approvals" fit?
   - Recommendation: Insert after "Home" since it's the primary action flow: view signals → approve. This is Claude's discretion per CONTEXT.md.

---

## Environment Availability

Step 2.6: SKIPPED — Phase 4 is code-only frontend and backend changes. No new external tools, services, or CLI utilities beyond what already exists (dotnet, npm, Angular CLI).

**Verification of dotnet ef tools availability for migration:**
```bash
dotnet ef --version  # Required for EF Core migration generation
```
Migration command requires `dotnet-ef` global tool. This is already in use in the project (Phase 3 produced a migration). [ASSUMED — not re-verified in this session, but Phase 3 migration file exists confirming it was used.]

---

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xunit 2.9.3 (backend) + Karma/Jasmine (frontend, not actively used) |
| Config file | `backend/tests/Stockr.Tests/Stockr.Tests.csproj` |
| Quick run command | `dotnet test backend/tests/Stockr.Tests --filter "Category=Phase4" --no-build` |
| Full suite command | `dotnet test backend/tests/Stockr.Tests --no-build` |

### Phase Requirements → Test Map
| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| DASH-01 | `GET /api/recommendations` returns active recommendations | integration | `dotnet test --filter "Category=Phase4&FullyQualifiedName~RecommendationsController"` | ❌ Wave 0 |
| DASH-02 | `RecommendationResponse` includes `IndicatorData` when `IndicatorsJson` is set | unit | `dotnet test --filter "Category=Phase4&FullyQualifiedName~RecommendationResponse"` | ❌ Wave 0 |
| DASH-03 | `RecommendationResponse` exposes `GeneratedAt` and `ExpiresAt` | unit | Covered by existing Phase 3 tests | ✅ exists |
| DASH-04 | `POST /api/recommendations/{id}/approve` returns 202 | integration | `dotnet test --filter "Category=Phase4&FullyQualifiedName~ApproveReject"` | ❌ Wave 0 |
| DASH-05 | Approval confirmation is a UI state machine (no test at this layer) | manual | n/a — frontend-only logic | manual |
| DASH-06 | `POST /api/recommendations/analyze` returns 202 Accepted | integration | Covered by Phase 3 tests | ✅ exists |

### Wave 0 Gaps
- [ ] `backend/tests/Stockr.Tests/Recommendations/ApprovalsControllerTests.cs` — covers DASH-01, DASH-04 approve/reject endpoint stubs
- [ ] `backend/tests/Stockr.Tests/Recommendations/IndicatorDataPersistenceTests.cs` — covers DASH-02 IndicatorsJson round-trip

*(Frontend component tests are not part of the established project test pattern — no `.spec.ts` files exist in `frontend/src/app`. Backend xunit tests are the validation layer.)*

---

## Security Domain

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | yes | `[Authorize]` on controller; `authGuard` on route |
| V3 Session Management | no | Handled by existing JWT middleware; no new session logic |
| V4 Access Control | yes | `GetUserId()` scopes approve/reject to authenticated user; endpoint validates recommendation ownership |
| V5 Input Validation | yes | `id` route parameter is an `int` — ASP.NET model binding rejects non-numeric; no additional validation needed |
| V6 Cryptography | no | No new cryptographic operations |

### Known Threat Patterns

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Approve another user's recommendation (IDOR) | Elevation of Privilege | `SetStatusAsync(id, userId, ...)` must verify `UserId == userId` before updating; return 404 if not found/not owned |
| Double-approve race condition | Tampering | Phase 4 stubs return 202 regardless; Phase 5 (order execution) handles idempotency (ORD-03) |
| Analyze endpoint spam before 5-second debounce | Denial of Service | Existing rate limiting in `Program.cs` (429 on rejection); debounce is UI-only, not a server-side guarantee |

---

## Sources

### Primary (HIGH confidence)
- `[VERIFIED: codebase]` — `backend/src/Stockr.Api/Controllers/RecommendationsController.cs` — existing endpoint signatures, `GetUserId()` pattern
- `[VERIFIED: codebase]` — `backend/src/Stockr.Application/Recommendations/Dtos/RecommendationResponse.cs` — current DTO fields, confirmed no indicator fields
- `[VERIFIED: codebase]` — `backend/src/Stockr.Application/Recommendations/Dtos/SignalDtos.cs` — `IndicatorDataDto` field names and JSON property names
- `[VERIFIED: codebase]` — `backend/src/Stockr.Infrastructure/Recommendations/RecommendationService.cs` — confirmed indicators are discarded, not persisted
- `[VERIFIED: codebase]` — `backend/src/Stockr.Infrastructure/Persistence/RecommendationRepository.cs` — `GetActiveAsync` filter logic
- `[VERIFIED: codebase]` — `frontend/src/app/core/watchlist/watchlist.service.ts` — canonical service pattern
- `[VERIFIED: codebase]` — `frontend/src/app/pages/home/home.component.ts` — `sentimentPalette`, `signal()`, `ChangeDetectionStrategy.OnPush`, `inject()` patterns
- `[VERIFIED: codebase]` — `frontend/src/app/pages/home/home.component.scss` — `data-sentiment` CSS attribute selector pattern
- `[VERIFIED: codebase]` — `frontend/src/app/app.component.ts` — `links` computed array structure
- `[VERIFIED: codebase]` — `frontend/src/app/app.routes.ts` — route registration with `authGuard`
- `[VERIFIED: codebase]` — `frontend/src/styles.scss` — CSS custom properties: `--accent`, `--success`, `--error`, `--border`, `--text-secondary`

### Secondary (MEDIUM confidence)
- `[VERIFIED: codebase]` — `backend/src/Stockr.Infrastructure/Migrations/20261123210108_ExpandTradeRecommendations.cs` — confirms `IndicatorsJson` column does NOT currently exist

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — no new libraries; all patterns verified against existing code
- Architecture: HIGH — service structure, route pattern, state pattern all directly derived from verified existing code
- Critical gap (DASH-02 indicator data): HIGH — confirmed by reading domain entity, migration schema, and service implementation
- Pitfalls: HIGH — derived from code-verified observations (signal mutation with OnPush, UTC datetime handling, etc.)
- Backend approve/reject stubs: HIGH — pattern matches existing controller exactly

**Research date:** 2026-11-23
**Valid until:** 2027-01-23 (stable Angular/ASP.NET stack; CSS/signal patterns don't change)
