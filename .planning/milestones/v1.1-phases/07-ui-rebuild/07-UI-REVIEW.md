# Phase 7 — UI Review

**Audited:** 2026-12-07
**Baseline:** 07-UI-SPEC.md (K · Deck)
**Screenshots:** Not freshly captured. Existing UAT captures were reviewed (test-results/uat07/: approvals-1440/390, landing-1440, chart8-390). Other routes were audited from code only.
**Interaction captures:** off (workflow.ui_interaction_capture is false). Interaction findings are code-derived.

---

## Pillar Scores

| Pillar | Score | Key Finding |
|--------|-------|-------------|
| 1. Copywriting | 3/4 | Spec copy is present. The deck shows raw indicator values and no generic labels were found. The phone view hides the Approvals page header and Analyze context. |
| 2. Visuals | 3/4 | The deck, stack depth and hero type match the spec. On phone, the sticky action row overlaps the card bottom, and the Approve circle duplicates the center-tab check. |
| 3. Color | 3/4 | No raw hex/rgb outside the token block and the chart. `--accent` appears in only 6 SCSS places. Two identical yellow check circles compete on phone. |
| 4. Typography | 3/4 | Weights are 400/600/800 only, with no gradient text. The 12px tab label is the documented exception. |
| 5. Spacing | 3/4 | No off-scale padding, margin or gap values were found by grep. One 40px control remains. |
| 6. Experience Design | 3/4 | Deck states are all present and the reduced-motion rule exists. Chart legibility and phone overlap remain open. |

**Overall: 18/24**

No pillar is at 1, so there are no BLOCKERs. All findings below are WARNING.

---

## Top 3 Priority Fixes

1. **Phone Approvals: the sticky action row covers the bottom of the deck card.** In approvals-390-b-bricolage.png the card's bottom edge and padding are cut off by the floating Reject / Tell me more / Approve row. The tally and "Nothing trades until you approve and confirm" copy sit below the fold. Fix: add bottom padding to the deck column equal to the action row height plus the sticky offset, or make the row non-sticky when the card fits. The row's sticky `bottom` is `calc(64px + 24px + safe-area)`.
2. **Phone Approvals: two identical yellow check circles are on screen** (the 88px Approve button and the 56px raised center tab, both yellow with a check). This weakens the accent reservation and invites a mis-tap on a real-money action. Fix: keep the raised center tab as the entry point but render the in-deck Approve with a distinct treatment on phone (for example an outlined approve circle or a label). Alternatively, drop the check glyph on the tab for a stack or card icon.
3. **Chart multi-series legibility (the known 999.1 item is excluded).** In chart8-390.png the eight series compress into three bands, and the symbol chips take more than 40% of the card height before the plot starts. The new gap is the legend: each chip is a 2-pixel-bordered pill with large padding, so the plot is only about 280px tall at 390. Fix: use a compact legend (wrap smaller or horizontally scroll) on phone to give the plot more height.

Additional, lower-priority fixes:
- `home.component.scss:278` uses `min-width: 40px`, under the 44px touch target. Verify the control it sizes.
- On phone the stack depth layers (`rotate 3deg`, 8px translate) are barely visible. The "deck" read is weak below 768.
- Desktop Approvals: the tally column is vertically centered against the card while the action row sits below, so the Approve circle (92px) hangs at about y=855 of a 900px viewport and is close to the fold at 1440x900.
- The page `h1` "Approvals" and the Analyze bar sit above the deck, pushing the deck to y=345. The deck is the signature and should be the focal point; consider tightening the header block.
- Only 4 `prefers-reduced-motion` blocks were found. Confirm they cover deck exit, hover lift, button scale and `fadeInUp` as D-spec Motion requires.

---

## Detailed Findings

### Pillar 1: Copywriting (3/4)
- Deck copy matches the spec: "Signal 1 of 3", "Tell me more", "Nothing trades until you approve and confirm." (D8), "Today's picks".
- A grep for "Submit / Click Here / No data / went wrong" found only method names (`onSubmit`) and a code comment. There are no generic UI labels.
- The indicator chips show raw values ("RSI 61.20", "5d momentum 3.40", "Sentiment 0.42") with no unit or interpretation. A beginner cannot tell whether 3.40 is good or bad. The spec mandated this format (D7), so this is a contract limitation and not a defect.
- The phone view has no visible page title (`sr-only` by spec) and "Analyze Now / No analysis run yet" is the only context. This is acceptable but thin.
- The landing page copy is strong and consistent ("Deal me in", "Sample card for illustration. Not a recommendation.").

### Pillar 2: Visuals (3/4)
- Desktop deck and landing match the K mockup intent: Hero ticker, solid Buy chip, strength dots, round X/check, stacked depth layers. The focal point is clear.
- The icon-only round buttons keep `aria-label="Approve/Reject {SYMBOL} recommendation"` (6 aria-labels in signal-deck.component.html).
- Defects are listed in the Top 3: phone overlap, duplicate check circles, weak phone stack depth.
- The landing sample card sparkline is decorative and labeled as illustration, which is acceptable.

### Pillar 3: Color (3/4)
- The raw-literal audit passes: a grep for hex/rgb in app SCSS/HTML (excluding the chart palette TS) returned zero hits. Gradient and gradient-text references are gone. There is no `ThemeService` and no `prefers-color-scheme`.
- `--accent` is referenced directly in only 6 SCSS locations. The only background or border uses are `app.component.scss:178` (active nav) and `:228` (search focus), both on the reserved list. The accent is likely applied through `.btn-primary` and similar primitives, which is correct.
- The 60/30/10 split holds visually on Approvals and landing (green dominant, cream card, yellow limited to buttons and links).
- Phone: the double-yellow check (Top fix 2) is the only accent-discipline issue.

### Pillar 4: Typography (3/4)
- Weights: 19 uses of 400, 39 of 600 and 48 of 800, and no 500/700/900. This matches D12.
- The only sub-14px size is `app.component.scss:164` (12px/600, tagged `tab-label-exception`). It is the documented exception.
- Hero type scales cleanly at 390 (NVDA fits) and at 1440. Tabular-nums were not individually verified.
- Heading and display hierarchy is clear in the screenshots. The score is 3 and not 4 because per-component sizes were not each verified against the four-size scale.

### Pillar 5: Spacing (3/4)
- A grep for padding/margin/gap values off the 4/8/16/24/32/48/64 scale found none.
- Known spec-listed exceptions (12, 20, 56, 128) were not flagged.
- `home.component.scss:278` has `min-width: 40px`, below the 44px control rule, if it is an interactive element.
- Phone: the bottom clearance is handled but the sticky row collides with the card (Top fix 1).

### Pillar 6: Experience Design (3/4)
- The deck handles loading, error, empty, confirm, submitting, outcome, expired and done states in the template (the loadError and state branches appear in signal-deck.component.html and .ts). News and portfolio also handle errors.
- Order placement keeps the explicit confirm step ("Nothing trades until you approve and confirm"), which is correct for a real-money action.
- Chart: eight overlapping series leave labels colliding (known 999.1 defect, excluded). The legend height at 390 is a separate issue (Top fix 3).
- Interaction behaviors (focus move to Confirm, Escape to close menu, aria-live on progress) could not be exercised because interaction capture is off. They are unverified, not confirmed.
- The registry audit was skipped because shadcn is not initialized.

---

## Files Audited
- frontend/src/styles.scss
- frontend/src/app/app.component.{html,scss}
- frontend/src/app/shared/signal-deck/signal-deck.component.{html,scss,ts}
- frontend/src/app/shared/stock-chart/stock-chart.component.{html,scss}
- frontend/src/app/pages/** (scanned by grep: font size and weight, color literals, spacing, copy)
- test-results/uat07/{approvals-1440-b-bricolage, approvals-390-b-bricolage, landing-1440-b-bricolage, chart8-390}.png
