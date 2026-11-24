# Phase 4: Approval Dashboard - Context

**Gathered:** 2026-11-23
**Status:** Ready for planning
**Mode:** Auto-generated (--auto flag, all recommendations auto-accepted)

<domain>
## Phase Boundary

An Angular route at `/approvals` renders all pending (non-expired) trade recommendations fetched from `GET /api/recommendations`. Each card shows the symbol, verdict, strength, reasoning, and risk level at a glance. Expanding a card reveals the full signal breakdown. Each card has Approve and Reject buttons; clicking either shows an inline confirmation step before any action is taken. An "Analyze Now" button triggers `POST /api/recommendations/analyze`, is debounced, and shows the last-run timestamp.

**Requirements covered:** DASH-01, DASH-02, DASH-03, DASH-04, DASH-05, DASH-06

**Success criteria:**
1. `/approvals` renders one card per pending recommendation showing symbol, verdict, strength, reasoning, risk level without interaction
2. Expanding a card reveals RSI, MACD, Bollinger Band position, EMA/SMA values, volume anomaly, momentum, sentiment score
3. Cards show age and expiry; expired cards are visually distinct and cannot be approved
4. Approve/Reject buttons have equal weight, no default; both require explicit inline confirmation before any action
5. "Analyze Now" button triggers analysis, is debounced (5s), shows last-run timestamp

</domain>

<decisions>
## Implementation Decisions

### Card Layout & Expansion
- Accordion-style expand in place — no modal overlay; keeps user in context of the full list
- Compact default: symbol, verdict badge, strength, one-sentence reasoning, risk level, expiry chip
- Expanded: adds full signal breakdown section below the summary row
- Verdict badges: Buy=green (var(--color-accent)), Sell=red (#ff6a8a), Hold=neutral (#bfbfbf) — reuses existing sentiment palette from HomeComponent
- Expired cards: reduced opacity (0.5), expired chip, Approve/Reject buttons hidden (not disabled — hidden to prevent mis-click)

### Approval Confirmation Flow
- Inline confirmation: clicking Approve/Reject replaces the action buttons with a confirmation row inside the same card — no modal
- Confirmation text matches ROADMAP spec: "You are about to place a market buy order for AAPL. Confirm?" (action verb matches verdict)
- Confirm + Cancel buttons in confirmation row; Cancel returns to Approve/Reject state
- Post-action: card shows outcome badge ("Approved" / "Rejected") and buttons disappear; card stays in list until page refresh
- Reject does NOT place an order — it just marks the recommendation rejected; confirmation text: "Reject this recommendation for SYMBOL?"

### Analyze Now Button
- Lives at the top of the page above the card list
- During analysis: button disabled with spinner, text changes to "Analyzing..."
- Debounce: 5-second hard disable after click (regardless of response timing) to prevent rapid re-triggering
- On success: refresh card list (re-fetch GET /api/recommendations), update "Last run: X minutes ago" timestamp
- On error: show inline error message below the button ("Analysis failed. Please try again.")
- Last-run timestamp persisted in component signal only (not localStorage) — resets on page navigation

### Service & State Architecture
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

</decisions>

<code_context>
## Existing Code Insights

### Reusable Assets
- `AuthGuard` (`core/auth/auth.guard.ts`) — canActivate guard for protected routes
- `AuthInterceptor` — automatically attaches Bearer token to all HTTP requests
- `HomeComponent` sentiment palette pattern: `Record<Sentiment, string>` with CSS variables
- `ChangeDetectionStrategy.OnPush` + signals pattern used in all page components
- `inject()` function for DI (not constructor injection) — consistent across all pages
- `WatchlistService` as pattern for new service: Observable-returning HTTP methods, `providedIn: 'root'`

### Established Patterns
- Pages: standalone `@Component` with `OnInit`/`OnDestroy` in `frontend/src/app/pages/[feature]/`
- Services: `@Injectable({ providedIn: 'root' })`, `private readonly http = inject(HttpClient)`
- Signals for UI state: `readonly isLoading = signal(false)`
- RxJS Observables for HTTP; `toSignal()` for template bindings where appropriate
- Error handling: `error: (err) => console.error(...)` in subscribe, inline error signals for UI

### Integration Points
- `app.routes.ts` — add `{ path: 'approvals', component: ApprovalsComponent, canActivate: [authGuard] }`
- `app.component.ts` — add `{ path: '/approvals', label: 'Approvals' }` to `links` computed array
- Backend: `GET /api/recommendations` returns `RecommendationResponse[]` (from Phase 3)
- Backend: `POST /api/recommendations/analyze` returns `{ count: number }` with 202 Accepted
- Backend: `POST /api/recommendations/{id}/approve` and `POST /api/recommendations/{id}/reject` — these endpoints do NOT yet exist (Phase 5 handles order execution); for Phase 4, approve/reject are UI-state-only with a placeholder call that returns 501 if the backend doesn't have them yet

</code_context>

<specifics>
## Specific Ideas

- The confirmation step text must match ROADMAP exactly: "You are about to place a market buy order for AAPL. Confirm?" — word-for-word per success criterion 4
- Expired cards must be "visually distinct and cannot be approved" per ROADMAP — hidden buttons (not disabled) is the intended interpretation
- Signal breakdown must include exactly: RSI, MACD, Bollinger Band position, EMA/SMA values, volume anomaly, momentum, sentiment score — these map to the IndicatorDataDto fields from Phase 3

</specifics>

<deferred>
## Deferred Ideas

- Real-time WebSocket updates for new recommendations — polling or manual refresh is sufficient for v1.0
- Sorting/filtering the recommendation list — single user, small list, not needed yet
- Persisting last-run timestamp to localStorage — resets on navigation, acceptable for v1.0
- Approve/Reject API calls that actually place orders — Phase 5 responsibility; Phase 4 wires the UI flow only

</deferred>
