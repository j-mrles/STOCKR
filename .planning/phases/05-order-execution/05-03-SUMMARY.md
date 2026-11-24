---
phase: 05-order-execution
plan: "03"
subsystem: frontend
tags: [angular, approvals, order-execution, ui]
dependency_graph:
  requires: [05-02]
  provides: [approvals-order-id-display, approvals-inline-error]
  affects: [frontend/src/app/pages/approvals]
tech_stack:
  added: []
  patterns: [signal-based state, observable subscription, inline card error state]
key_files:
  created: []
  modified:
    - frontend/src/app/core/recommendations/recommendations.service.ts
    - frontend/src/app/pages/approvals/approvals.component.ts
    - frontend/src/app/pages/approvals/approvals.component.html
decisions:
  - "Reject path error uses analyzeError signal (global) since 05-02 reject endpoint returns void; card-level errorMessage only on approve path"
  - "submitting=true hides action/confirmation rows entirely while in-flight, plus disables Confirm button — belt-and-suspenders double-click guard"
  - "Error zone renders even after a failed attempt while outcome is null, keeping card actionable for retry"
metrics:
  duration_minutes: 15
  completed_date: "2026-11-24"
  tasks_completed: 2
  files_modified: 3
---

# Phase 5 Plan 03: Approvals UI Order Response Handling Summary

Angular approvals component updated to show Robinhood order ID on success and inline error messages on 422/5xx failures, completing the user-visible side of order execution.

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 | Update RecommendationsService.approve() to return ApproveResponse and extend CardUiState | c0c5b9fe | recommendations.service.ts |
| 2 | Update confirmAction() and template to show order ID and inline errors | 356decf8 | approvals.component.ts, approvals.component.html |

## What Was Built

**Task 1 — Service layer changes:**
- Added `ApproveResponse` interface: `{ orderId: string | null; idempotent?: boolean }`
- Extended `CardUiState` with three new optional fields: `orderId`, `errorMessage`, `submitting`
- Changed `approve()` return type from `Observable<void>` to `Observable<ApproveResponse>`

**Task 2 — Component and template changes:**
- Split `confirmAction()` into separate approve and reject branches
- Approve path: sets `submitting=true` before the HTTP call; on success sets `orderId` and `outcome='approved'`; on error extracts `err.error?.error` with fallback message, sets `errorMessage` without setting `outcome` (keeps card actionable for retry)
- Reject path: unchanged (no orderId expected)
- `getCardState()` default extended with `orderId: null`, `errorMessage: null`, `submitting: false`
- Template: success zone shows order ID when `outcome === 'approved'` and `orderId` is truthy
- Template: error zone shows `errorMessage` per card with `role="alert"` for accessibility
- Template: action/confirmation rows hidden while `submitting=true`; Confirm button has explicit `[disabled]` guard on `submitting || outcome !== null || isExpired`
- Template: spinner shown while submitting

## Verification

- `npx tsc --noEmit`: 0 errors
- `npm run build -- --configuration production`: succeeded (bundle size warning is pre-existing, unrelated to this plan)

## Deviations from Plan

None — plan executed exactly as written.

## Known Stubs

None — orderId is wired from actual backend response (Plan 05-02 provides the real Robinhood order ID in the response body).

## Threat Flags

None — error messages rendered via Angular `{{ interpolation }}` which HTML-escapes output automatically (T-05-10 mitigated). Double-click guard implemented via `submitting=true` (T-05-11 mitigated).

## Self-Check: PASSED

- [x] `frontend/src/app/core/recommendations/recommendations.service.ts` — modified, committed c0c5b9fe
- [x] `frontend/src/app/pages/approvals/approvals.component.ts` — modified, committed 356decf8
- [x] `frontend/src/app/pages/approvals/approvals.component.html` — modified, committed 356decf8
- [x] commit c0c5b9fe exists in git log
- [x] commit 356decf8 exists in git log
