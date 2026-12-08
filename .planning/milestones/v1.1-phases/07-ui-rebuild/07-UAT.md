---
status: complete
phase: 07-ui-rebuild
source: [07-VERIFICATION.md]
started: 2026-12-07T19:46:49Z
updated: 2026-12-08T02:10:00Z
---

## Current Test

[testing complete]

## Tests

### 1. Font swap on a real cold load (G-07-1 residual, 07-15 D5)
expected: On /approvals at 1440 and 390 (and the landing page) with a cold cache and throttled network, the NVDA ticker no longer visibly changes size when Bricolage swaps in, and the desktop nav does not slide. The plan accepts a residual of about 3px cap height at 112px and about +/-8% per-ticker width spread; confirm that is not jarring.
result: pass
source: automated-playwright
evidence: "fonts.gstatic.com held then released, cache disabled; CDP screenshots before/after in test-results/uat07/. Ticker width delta -3.05% (approvals 1440), -4.18% (approvals 390, landing 1440), -6.45% (landing 390); ticker height/box/top delta 0px; desktop nav dx -0.23px; no line rewraps. Within accepted +/-8%."

### 2. Chart legibility with 8 series (07-10 backstop)
expected: On Home with 8 watchlist symbols at 1440 and 390, each symbol shows one right-scale label (META and AMD included), dashed projections are readable, toggles match line colors.
result: pass
source: automated-playwright
evidence: "Realistic distinct prices: all 8 right-scale labels visible at 1440 and 390 (META, AMD included); toggle chip colors equal line colors (computed); dashed projections readable at 1440, short and mostly under the label stack at 390. User approved pass; clustered-price label clipping deferred."

### 3. Card-stack glyph on the raised Approvals tab (07-17)
expected: On a real phone, the 28px card-stack icon in the raised yellow circle reads as "Approvals" navigation and is not mistaken for an action; the in-deck Approve holds the only check.
result: pass
source: automated-playwright
evidence: "390x844 /approvals capture (test-results/uat07/t3-*.png): raised yellow circle shows a card-stack icon labelled Approvals beneath, same treatment as the other tabs; the only check glyph on screen is the in-deck Approve. Judged from emulation at user request ('you verify each'); not checked on a physical phone."

### 4. Home deck action row is one short scroll away on phone (07-17)
expected: At 390x844 the whole NVDA card is visible above the tab bar on first paint, and the Reject / Tell me more / Approve row is reachable by one short scroll. The trade-off (card never covered, row not always on screen) is acceptable on Home.
result: pass
source: automated-playwright
evidence: "390x844 /home first paint: card top 307, bottom 766, tab bar top 779, so the whole card is above the bar. Action row bottom 886; a 107px scroll brings Reject / Tell me more / Approve fully above the bar (t4-home-firstpaint/scrolled-390.png). Trade-off judged acceptable."

### 5. 8-symbol chart legend reads as horizontally scrollable on phone (07-18)
expected: At 390 with 8 symbols the single legend row bleeds to the card edge so a partly cut-off chip signals that it scrolls; chip colors match line colors.
result: pass
source: automated-playwright
evidence: "390x844, 8 symbols: legend spans the card edge to edge (20-370), scrollWidth 810 > clientWidth 350; MSFT chip (324-415) is cut off at the card edge, signalling scroll. All 8 chip dot colors equal line colors (data-series-colors vs computed). t5-chart-card-390.png."

## Summary

total: 5
passed: 5
issues: 0
pending: 0
skipped: 0
blocked: 0

## Gaps

[none]

## Deferred Follow-Ups

- test: 2
  idea: "Right-scale labels clip at the pane bottom when several series share nearly the same price (shared fixture puts AMZN/GOOGL/META/AMD at 100: AMD label missing at 1440, META and AMD missing at 390). Also the TradingView attribution logo overlaps the lowest lines bottom-left."
  deferred_at: 2026-12-07
