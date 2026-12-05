---
status: complete
phase: 07-ui-rebuild
source: [07-VERIFICATION.md]
started: 2026-12-04T00:00:00Z
updated: 2026-12-04T23:30:00Z
---

## Current Test

[testing complete]

## Method

Run by Claude with Playwright against the mocked signed-in app (tests/helpers/mock-api.ts, no backend, PW_PORT=4214), at the user's request ("verify through the UI using Playwright"). Measurements came from a temporary spec (now deleted). Screenshots were reviewed by eye. Test 3 ran in Chromium 151, Firefox 153 and WebKit 26.5. Every other test ran in Chromium only.

## Tests

### 1. Font swap shift on the 112px deck ticker
expected: On /approvals at 1440 and 390 with a cold cache and throttled network, the Bricolage ticker does not visibly jump when the web font swaps in.
result: issue
source: automated
reported: "Font files held until after first paint, then released (reduced motion). The ticker's line box does not move: deck card and ticker box dx/dy/dh = 0, CLS after swap 0.0027 at 1440 and 0.0010 at 390. The glyphs do visibly change: in the fallback font NVDA is about 318px wide and in Bricolage about 270px (~15% narrower), and the cap height and baseline shift a few px. At 1440 the desktop nav links also slide ~25px sideways. The page around the ticker stays put, but the word visibly changes size."
severity: minor

### 2. Sticky phone action row vs the raised Approvals tab
expected: At 360x640 and 390x844 the sticky Reject/Approve row never overlaps or is hidden by the raised yellow Approvals tab or the tab bar, including with the card expanded.
result: issue
source: automated
reported: "No overlap. In every state (collapsed, expanded, scrolled 0/200/400/700/bottom) the row clears the tab bar by at least 23px and the center tab by at least 32px, and Reject, Tell me more and Approve each pass an elementFromPoint hit test while on screen. However, the Approvals tab is not raised. It renders as a 56x32 pill inside the bar (top 9px below the bar edge), not the 56px circle lifted 16px above the bar that UI-SPEC specifies. Likely cause: .tab-bar__item is 48px tall with flex-end, so the 56px icon shrinks to 32px."
severity: minor

### 3. Header glass
expected: The sticky header shows blurred translucent green over scrolled content in current Chrome/Safari/Firefox, and falls back to opaque green where backdrop-filter is unsupported.
result: pass
source: automated
note: "All three engines support it. Computed backdrop-filter: blur(4px) (WebKit also has -webkit-backdrop-filter), background rgba(11,61,46,0.92), sticky at top 0. Blurred scrolled content shows under the header in the screenshots. The fallback could not be exercised because every tested engine supports backdrop-filter. The fallback is 92% green, not fully opaque, because the second background declaration overrides the opaque one unconditionally."

### 4. Chart legibility with 8 series on cream
expected: With 8 watchlist symbols on Home, all 8 lines are distinguishable, the dashed trend projection is readable, and toggle chips match line colors.
result: issue
source: automated
reported: "The 8 lines are distinguishable (NVDA #1D4ED8 and META #0369A1 are the closest pair but still separable). Dashed projections are visible, and all 8 chip dots match their line colors exactly. However, the right price-scale labels are broken. Every symbol's last-value label is drawn 3 times. This also happens with the default 4-symbol watchlist. With 8 symbols, the META and AMD labels are missing entirely. At 390 the stacked labels cover roughly the right third of the plot, including the dashed projections. Likely cause: series are added again on each data load without removing the old ones."
severity: major

### 5. Visual-density ladder
expected: On desktop the 44px small pills, 56px landing CTAs and 92px round Approve feel balanced. Any change becomes a follow-up, not an edit.
result: pass
source: automated
note: "Measured: landing CTAs 56px, desktop Reject 76px, Approve 92px, Tell me more 48px. The landing hero, /approvals and /home screenshots look balanced."

### 6. Overall K look at 360, 390, 768, 1024, 1440
expected: Signed-in screens read as K Deck (forest green, cream cards, butter-yellow actions, Bricolage) against the mockups in .planning/phases/07-ui-rebuild/mockups.
result: pass
source: automated
note: "8 routes x 5 widths captured. No horizontal overflow on any of them (scrollWidth - innerWidth = 0). Bricolage is the body font, and no unexpected network calls were made. The home and approvals deck match Deck.dc.html and PhoneDeck.dc.html: forest green, cream cards, butter-yellow Approve, outlined Reject, Tell me more link, Today's picks rail."

## Summary

total: 6
passed: 3
issues: 3
pending: 0
skipped: 0
blocked: 0

## Gaps

- gap_id: G-07-1
  truth: "Bricolage ticker does not visibly jump when the web font swaps in"
  status: failed
  reason: "Automated UAT: ticker glyphs narrow ~15% (318px to 270px at 1440) on swap; desktop nav links slide ~25px; line box stable (CLS 0.003)"
  severity: minor
  test: 1
  artifacts: []
  missing: []

- gap_id: G-07-2
  truth: "Approvals center tab is a 56px circle lifted 16px above the tab bar (UI-SPEC); sticky action row never overlaps it"
  status: failed
  reason: "Automated UAT: no overlap, but center tab renders 56x32 inside the bar, not raised"
  severity: minor
  test: 2
  artifacts: []
  missing: []

- gap_id: G-07-4
  truth: "With 8 watchlist symbols all lines, projections and labels are legible"
  status: failed
  reason: "Automated UAT: each symbol's price-scale label drawn 3x (also with 4 symbols); META/AMD labels missing at 8; label stack covers right third of plot at 390"
  severity: major
  test: 4
  artifacts: []
  missing: []
