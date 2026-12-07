---
status: testing
phase: 07-ui-rebuild
source: [07-VERIFICATION.md]
started: 2026-12-07T19:46:49Z
updated: 2026-12-07T19:46:49Z
---

## Current Test

number: 1
name: Font swap on a real cold load (G-07-1 residual, 07-15 D5)
expected: |
  On /approvals at 1440 and 390 (and the landing page) with a cold cache and throttled network, the NVDA ticker no longer visibly changes size when Bricolage swaps in, and the desktop nav does not slide. The plan accepts a residual of about 3px cap height at 112px and about +/-8% per-ticker width spread; confirm that is not jarring.
awaiting: user response

## Tests

### 1. Font swap on a real cold load (G-07-1 residual, 07-15 D5)
expected: On /approvals at 1440 and 390 (and the landing page) with a cold cache and throttled network, the NVDA ticker no longer visibly changes size when Bricolage swaps in, and the desktop nav does not slide. The plan accepts a residual of about 3px cap height at 112px and about +/-8% per-ticker width spread; confirm that is not jarring.
result: [pending]

### 2. Chart legibility with 8 series (07-10 backstop)
expected: On Home with 8 watchlist symbols at 1440 and 390, each symbol shows one right-scale label (META and AMD included), dashed projections are readable, toggles match line colors.
result: [pending]

## Summary

total: 2
passed: 0
issues: 0
pending: 2
skipped: 0
blocked: 0

## Gaps
