---
status: partial
phase: 04-approval-dashboard
source: [04-VERIFICATION.md]
started: 2026-11-24T00:00:00Z
updated: 2026-11-24T00:00:00Z
audit_acknowledged:
  milestone: v1.1
  at: 2026-12-08
  gap_snapshot: "partial::scenarios=7"
---

## Current Test

[awaiting human testing]

## Tests

### 1. Visual rendering

expected: Navigate to /approvals and confirm the page loads with one card per pending recommendation

result: [pending]

### 2. Analyze Now debounce behavior

expected: Determine whether response-time re-entrancy guard is acceptable or whether a hard 5-second minimum must be added per original plan spec

result: [pending]

### 3. Accordion signal grid

expected: Expanding a card reveals all 11 signal cells (RSI, MACD, BB Position, EMA-20, EMA-50, SMA-50, SMA-200, Volume Z-Score, Momentum 5d, Momentum 20d, Sentiment) with live values

result: [pending]

### 4. Confirmation text

expected: Clicking Approve or Reject shows exact wording with the live symbol interpolated, e.g. "You are about to place a market buy order for AAPL. Confirm?"

result: [pending]

### 5. Expired card treatment

expected: Expired recommendation cards are visually distinct (opacity 0.5) and have no Approve/Reject buttons visible

result: [pending]

### 6. Nav link visibility

expected: Approvals link appears in nav for authenticated users and is absent for unauthenticated users

result: [pending]

### 7. Plan 04-03 human verification checkpoint

expected: Plan 03 is the designated human verification checkpoint — running it closes out all remaining items

result: [pending]

## Summary

total: 7
passed: 0
issues: 0
pending: 7
skipped: 0
blocked: 0

## Gaps
