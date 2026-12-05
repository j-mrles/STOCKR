---
status: testing
phase: 07-ui-rebuild
source: [07-VERIFICATION.md]
started: 2026-12-04T00:00:00Z
updated: 2026-12-04T00:00:00Z
---

## Current Test

number: 1
name: Font swap shift on the 112px deck ticker
expected: |
  On /approvals at 1440 and 390 with a cold cache and throttled network, the Bricolage ticker does not visibly jump when the web font swaps in. If it does, add size-adjust fallback metrics.
awaiting: user response

## Tests

### 1. Font swap shift on the 112px deck ticker
expected: On /approvals at 1440 and 390 with a cold cache and throttled network, the Bricolage ticker does not visibly jump when the web font swaps in.
result: [pending]

### 2. Sticky phone action row vs the raised Approvals tab
expected: At 360x640 and 390x844 the sticky Reject/Approve row never overlaps or is hidden by the raised yellow Approvals tab or the tab bar, including with the card expanded.
result: [pending]

### 3. Header glass
expected: The sticky header shows blurred translucent green over scrolled content in current Chrome/Safari/Firefox, and falls back to opaque green where backdrop-filter is unsupported.
result: [pending]

### 4. Chart legibility with 8 series on cream
expected: With 8 watchlist symbols on Home, all 8 lines are distinguishable, the dashed trend projection is readable, and toggle chips match line colors.
result: [pending]

### 5. Visual-density ladder
expected: On desktop the 44px small pills, 56px landing CTAs and 92px round Approve feel balanced. Any change becomes a follow-up, not an edit.
result: [pending]

### 6. Overall K look at 360, 390, 768, 1024, 1440
expected: Signed-in screens read as K Deck (forest green, cream cards, butter-yellow actions, Bricolage) against the mockups in .planning/phases/07-ui-rebuild/mockups. Optional: `STOCKR_REVIEW=1 PW_PORT=4214 npx playwright test tests/review.spec.ts --headed`.
result: [pending]

## Summary

total: 6
passed: 0
issues: 0
pending: 6
skipped: 0
blocked: 0

## Gaps
