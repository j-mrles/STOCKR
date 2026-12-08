---
phase: 07
review: 07-REVIEW.md
titles: json
findings:
  - id: WR-01
    severity: warning
    disposition: open
    title: "In-flow Home action row can be left under the fixed tab bar by keyboard focus"
  - id: WR-02
    severity: warning
    disposition: open
    title: "Phone legend scroll row has no allowance for classic (non-overlay) scrollbars"
  - id: IN-01
    severity: info
    disposition: open
    title: "`deck--embedded` is keyed to an unrelated input"
  - id: IN-02
    severity: info
    disposition: open
    title: "Probe builds `colors` with duplicate `options()` calls and ships a test hook to production"
  - id: IN-03
    severity: info
    disposition: open
    title: "Audit A7 has narrow coverage and one false-positive shape"
  - id: IN-04
    severity: info
    disposition: open
    title: "Leftover `console.log` in the new chart specs"
  - id: IN-05
    severity: info
    disposition: open
    title: "Test coverage gaps and fixed sleeps around the 07-16 behaviour"
  - id: WR-03
    severity: warning
    disposition: open
    title: "`expect.poll(...).toBe(batchRequests(state))` evaluates its expected value once, before polling"
  - id: WR-04
    severity: warning
    disposition: open
    title: "The font-swap tests silently skip on any machine without Google Fonts access or local Arial"
  - id: WR-05
    severity: warning
    disposition: open
    title: "Display fallback is calibrated for one ticker at 112px and 88px; the 72px `.deck-ticker--long` case and per-ticker variance are unguarded"
  - id: CR-01
    severity: critical
    disposition: fixed
  - id: WR-06
    severity: warning
    disposition: open
  - id: WR-07
    severity: warning
    disposition: open
  - id: WR-08
    severity: warning
    disposition: open
  - id: IN-06
    severity: info
    disposition: open
open: 14
total: 15
recorded: 2026-12-08T00:58:34.839Z
---

# Phase 07: Code Review Disposition

| Finding | Severity | Disposition | Source |
|---------|----------|-------------|--------|
| WR-01 | warning | open | - |
| WR-02 | warning | open | - |
| IN-01 | info | open | - |
| IN-02 | info | open | - |
| IN-03 | info | open | - |
| IN-04 | info | open | - |
| IN-05 | info | open | - (not in the current review) |
| WR-03 | warning | open | - (not in the current review) |
| WR-04 | warning | open | - (not in the current review) |
| WR-05 | warning | open | - (not in the current review) |
| CR-01 | critical | fixed | Hotfix PR #44 (merge e510d911, live in production 2026-12-04). Focus goes to the confirm sentence, not the Confirm button; test "held Enter on Approve cannot confirm" fails on the old code and passes now. (not in the current review) |
| WR-06 | warning | open | Footer `href="#"` links cause a full navigation. (not in the current review) |
| WR-07 | warning | open | Chart period control uses tab roles without the tab pattern. (not in the current review) |
| WR-08 | warning | open | Mock overrides bypass the order counter; routes are per page, not per context. Test-only. (not in the current review) |
| IN-06 | info | open | Landing performance claims are unsourced (copy carried over from the old landing page). (not in the current review) |

Dispositions: `open` (recorded, not yet triaged), `fixed`, `skipped`, `deferred`.
Set `deferred` by hand and put the reason in the Source cell; both are preserved. A `|` in the reason is kept as prose and escaped on the next run.
Re-running the gate keeps every row it can. A row the current review no longer reports is kept and its Source cell flagged, so a finding does not leave this record silently. ONE exception: when a finding id is REUSED by a different finding, the earlier decision cannot keep a row — the id is taken — and it is dropped. A RECORDED decision (anything but `open`) is named on the console when that happens; a row still at `open` is replaced silently, because `open` records no decision to lose.
