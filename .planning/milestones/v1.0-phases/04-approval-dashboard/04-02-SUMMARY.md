---
phase: 04-approval-dashboard
plan: 02
subsystem: frontend
tags: [angular, approvals, recommendations, accordion, signals, onpush]
dependency_graph:
  requires: [04-01]
  provides: [ApprovalsComponent, RecommendationsService, /approvals-route]
  affects: [04-03-e2e-tests]
tech_stack:
  added: []
  patterns: [Angular-signals, OnPush, inject-DI, accordion-accordion, inline-confirmation]
key_files:
  created:
    - frontend/src/app/core/recommendations/recommendations.service.ts
    - frontend/src/app/pages/approvals/approvals.component.ts
    - frontend/src/app/pages/approvals/approvals.component.html
    - frontend/src/app/pages/approvals/approvals.component.scss
  modified:
    - frontend/src/app/app.routes.ts
    - frontend/src/app/app.component.ts
decisions:
  - "Per-card UI state tracked in signal<Map<number, CardUiState>> with new Map reference on each update for OnPush compatibility"
  - "5-second debounce for Analyze Now uses setTimeout with clearTimeout on error so error path re-enables immediately"
  - "Expired cards use opacity: 0.5 on the card wrapper; action row is hidden via *ngIf (not display:none CSS) for clean Angular template logic"
metrics:
  duration: "~10 minutes"
  completed: "2026-11-24T15:51:45Z"
  tasks_completed: 2
  files_changed: 6
---

# Phase 04 Plan 02: Angular Approval Dashboard Summary

**One-liner:** Standalone ApprovalsComponent with OnPush signal-based state, accordion cards showing 11 signal indicators, inline approve/reject confirmation flow with exact ROADMAP-specified confirmation text, and 5-second debounced Analyze Now button.

## Tasks Completed

| Task | Name | Commit | Key Files |
|------|------|--------|-----------|
| 1 | RecommendationsService + TypeScript interfaces + route/nav wiring | 7738aafa | recommendations.service.ts, app.routes.ts, app.component.ts |
| 2 | ApprovalsComponent -- full page with accordion cards, signal breakdown, confirmation flow, Analyze Now | f0de5b69 | approvals.component.ts, approvals.component.html, approvals.component.scss |

## Verification

- `ng build --configuration production`: Build succeeded, 0 errors (1 pre-existing bundle size warning at 530kB vs 500kB budget)
- `dotnet test tests/Stockr.Tests`: Passed 111/111 tests (backend unaffected)

## What Was Built

### Task 1: RecommendationsService

- `IndicatorData` interface — 15 signal fields (rsi, macd, macd_histogram, macd_signal, bb_upper/middle/lower, ema_20/50, sma_50/200, volume_zscore, momentum_5d/20d, sentiment_score)
- `RecommendationResponse` interface — mirrors backend DTO with `indicatorData: IndicatorData | null`
- `CardUiState` interface — `{ expanded, pendingConfirm, outcome }` for per-card UI tracking
- `RecommendationsService` — `getRecommendations()`, `triggerAnalysis()`, `approve(id)`, `reject(id)` HTTP methods following WatchlistService pattern
- Route `/approvals` with `canActivate: [authGuard]` added to `app.routes.ts`
- `Approvals` nav link added after `Home` in `app.component.ts` authenticated links array

### Task 2: ApprovalsComponent

- **Signals:** `recommendations`, `loading`, `analyzing`, `analyzeError`, `lastRunAt`, `cardState` (Map keyed by id)
- **Accordion:** Click-to-expand card summary row; chevron rotates 90deg; `max-height` CSS transition; multiple cards can be open simultaneously
- **Signal breakdown grid:** 2-column responsive grid showing all 11 required signals (RSI, MACD, BB Position, EMA-20, EMA-50, SMA-50, SMA-200, Volume Z-Score, Momentum (5d), Momentum (20d), Sentiment)
- **Confirmation flow:**
  - Buy: "You are about to place a market buy order for SYMBOL. Confirm?"
  - Sell: "You are about to place a market sell order for SYMBOL. Confirm?"
  - Reject: "Reject this recommendation for SYMBOL?"
  - Post-action: outcome badge ("Approved"/"Rejected") replaces buttons
- **Analyze Now:** 5-second hard debounce with spinner + "Analyzing..." text; re-fetches on success; inline error on failure
- **Expired cards:** `opacity: 0.5` on entire card; `*ngIf` hides action row (not display:none CSS)
- **Verdict/strength/risk badges:** `data-verdict`, `data-strength`, `data-risk` attributes for CSS coloring per UI-SPEC
- **Accessibility:** `aria-expanded`, `aria-controls`, `aria-label` on action buttons, keyboard handlers (Enter/Space for accordion)

## Deviations from Plan

### Noted Differences

**1. [Rule 2 - Enhancement] Task commits bundled: component files created before Task 1 build verification**
- **Found during:** Task 1 build verification
- **Issue:** `app.routes.ts` imports `ApprovalsComponent` before the file exists, so the build would fail without the component files present
- **Fix:** Created all three ApprovalsComponent files before running Task 1 build verification; committed Task 1 and Task 2 as separate commits after the build passed. This is correct behavior per the plan's intent.
- **Impact:** None — both tasks have separate commits and the build passes

No other deviations — plan executed as written.

## Known Stubs

None. All signals are wired from the API response. `formatSignalValue(null)` returns `'--'` to handle null indicator data gracefully — this is defensive display logic, not a stub.

## Threat Flags

None. This plan adds no new network endpoints, auth paths, or trust boundaries. All HTTP calls go through the existing `AuthInterceptor`.

## Self-Check: PASSED

- `frontend/src/app/core/recommendations/recommendations.service.ts` — FOUND
- `frontend/src/app/pages/approvals/approvals.component.ts` — FOUND
- `frontend/src/app/pages/approvals/approvals.component.html` — FOUND
- `frontend/src/app/pages/approvals/approvals.component.scss` — FOUND
- `frontend/src/app/app.routes.ts` — FOUND, contains `path: 'approvals'`
- `frontend/src/app/app.component.ts` — FOUND, contains `Approvals`
- Commit 7738aafa — FOUND
- Commit f0de5b69 — FOUND
