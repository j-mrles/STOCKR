# Phase 7: UI Rebuild - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-12-02
**Phase:** 07-ui-rebuild
**Areas discussed:** Deck feel on phone/desktop, Thin signal cards, Rollout & shipping, How we check it's right

---

## Deck feel on phone/desktop

| Option | Description | Selected |
|--------|-------------|----------|
| Buttons only | Tap check / cross; no accidental swipes on a real-order action | ✓ |
| Swipe opens confirm | Swipe opens the same Confirm step, never places an order itself | |
| You decide | Builder picks the safest option | |

**User's choice:** Buttons only

| Option | Description | Selected |
|--------|-------------|----------|
| Short slide + settle | ~250ms slide-off, next card settles; off under reduced motion | ✓ |
| Instant swap | No animation | |
| Playful toss | Tilted fly-off toward the chosen side, ~400ms | |

**User's choice:** Short slide + settle

| Option | Description | Selected |
|--------|-------------|----------|
| No shortcuts | Tab + Enter on real buttons only | ✓ |
| Navigation-only keys | Arrow keys move between cards; actions still need the button | |

**User's choice:** No shortcuts

| Option | Description | Selected |
|--------|-------------|----------|
| No deck, KPIs lead | Deck disappears when nothing is pending | ✓ |
| Small 'all caught up' card | Slim card with next scan time and Analyze Now link | |

**User's choice:** No deck, KPIs lead

---

## Thin signal cards

| Option | Description | Selected |
|--------|-------------|----------|
| Ship thin, backend later | Frontend-only; API additions become a follow-up phase | ✓ |
| Fill from existing frontend data | Pull name/price from data the app already loads | |
| Pull backend into Phase 7 | Extend the recommendations API now | |

**User's choice:** Ship thin, backend later

| Option | Description | Selected |
|--------|-------------|----------|
| First sentence, rest on 'Tell me more' | Big text is the first sentence of reasoning | ✓ |
| Full reasoning, clamped to 4 lines | Current UI-SPEC rule | |

**User's choice:** First sentence, rest on 'Tell me more'

| Option | Description | Selected |
|--------|-------------|----------|
| Strength word + dots | From the existing strength field | ✓ |
| Time left until it expires | Expiry up top, strength in the sub-row | |

**User's choice:** Strength word + dots

---

## Rollout & shipping

| Option | Description | Selected |
|--------|-------------|----------|
| One feature branch, one switch | Build on a branch, check a Netlify preview, merge once | ✓ |
| Page by page to main | Merge each page as it is done | |

**User's choice:** One feature branch, one switch

| Option | Description | Selected |
|--------|-------------|----------|
| Foundation + Approvals deck | Tokens/shell, then the deck on Approvals, then Home, then the rest | ✓ |
| Foundation + Landing | Public page first | |
| You decide | Planner picks the order | |

**User's choice:** Foundation + Approvals deck

| Option | Description | Selected |
|--------|-------------|----------|
| Yes, I review the preview | Checkpoint with the preview link before merge | ✓ |
| No, merge when checks pass | Automated checks are enough | |

**User's choice:** Yes, I review the preview

---

## How we check it's right

| Option | Description | Selected |
|--------|-------------|----------|
| Deck tests + screenshots | Mocked deck flow tests plus 390/1440 screenshots of every page | ✓ |
| Deck tests only | No screenshots | |
| Existing tests only | Current specs plus manual review | |

**User's choice:** Deck tests + screenshots

| Option | Description | Selected |
|--------|-------------|----------|
| Saved for review | Screenshots generated into a folder, no pixel-diff failures | ✓ |
| Baseline diff | toHaveScreenshot fails on pixel changes | |

**User's choice:** Saved for review

| Option | Description | Selected |
|--------|-------------|----------|
| Yes, fail on serious issues | @axe-core/playwright as a root dev dependency | ✓ |
| No | Rely on the spec's contrast table | |

**User's choice:** Yes, fail on serious issues
**Notes:** Requires a root package.json devDependency; recorded as an exception to UI-SPEC Rule 5 (CLAUDE.md's no-build-script rule still holds).

---

## Claude's Discretion

- Animation easing/stagger within ~250ms; deck test mock organization; screenshot naming and folder layout.

## Deferred Ideas

- Company name, price, confidence and price history in the recommendations API (backend follow-up phase).
- Confirmations for Remove from watchlist, Disconnect Robinhood, Logout.
- Baseline screenshot diffing once the look settles.
