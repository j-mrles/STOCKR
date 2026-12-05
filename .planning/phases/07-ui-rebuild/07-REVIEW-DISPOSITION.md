---
phase: "7"
review: 07-REVIEW.md
updated: 2026-12-04
counts: { critical: 1, warning: 8, info: 6 }
fixed: 3
open: 12
---

# Phase 7 — Code Review Disposition

One row per finding in `07-REVIEW.md`. `open` means seen and not yet acted on.

| ID | Severity | Disposition | Where / note |
|----|----------|-------------|--------------|
| CR-01 | critical | fixed | Hotfix PR #44 (merge e510d911, live in production 2026-12-04). Focus goes to the confirm sentence, not the Confirm button; test "held Enter on Approve cannot confirm" fails on the old code and passes now. |
| WR-01 | warning | fixed | PR #44: `confirmAction` re-checks submitting/outcome/expiry and an in-flight reject guard. Test: double Confirm on Reject sends one reject. |
| WR-02 | warning | fixed | PR #44: `firstSentence` / `showFullReasoning` tolerate null reasoning. Test: null reasoning renders. |
| WR-03 | warning | open | Overlapping `loadRecommendations` can apply a stale response. |
| WR-04 | warning | open | Portfolio Symbol sort never sorts (pre-existing; also in `deferred-items.md`). |
| WR-05 | warning | open | Nested `<main>` on Landing inside the shell `<main>`. |
| WR-06 | warning | open | Footer `href="#"` links cause a full navigation. |
| WR-07 | warning | open | Chart period control uses tab roles without the tab pattern. |
| WR-08 | warning | open | Mock overrides bypass the order counter; routes are per page, not per context. Test-only. |
| IN-01 | info | open | Leftover `console.log` in the app shell. |
| IN-02 | info | open | Settings shows the MFA prompt twice. |
| IN-03 | info | open | Redundant ARIA on the deck card. |
| IN-04 | info | open | `firstSentence` splits on abbreviations. |
| IN-05 | info | open | Audit script hex pattern false positives. |
| IN-06 | info | open | Landing performance claims are unsourced (copy carried over from the old landing page). |
