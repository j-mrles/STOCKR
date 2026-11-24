---
phase: 4
slug: approval-dashboard
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-11-23
---

# Phase 4 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit (.NET backend) |
| **Config file** | `backend/tests/Stockr.Tests/Stockr.Tests.csproj` |
| **Quick run command** | `dotnet test tests/Stockr.Tests --filter "Category=Phase4" -v q` |
| **Full suite command** | `dotnet test tests/Stockr.Tests -v q` |
| **Estimated runtime** | ~15 seconds |

---

## Sampling Rate

- **After every task commit:** Run `dotnet test tests/Stockr.Tests --filter "Category=Phase4" -v q`
- **After every plan wave:** Run `dotnet test tests/Stockr.Tests -v q`
- **Before `/gsd-verify-work`:** Full suite must be green
- **Max feedback latency:** 20 seconds

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 4-01-01 | 01 | 1 | DASH-02 | — | IndicatorsJson column only writable at analysis time | unit | `dotnet test tests/Stockr.Tests --filter "Category=Phase4" -v q` | ❌ W0 | ⬜ pending |
| 4-01-02 | 01 | 1 | DASH-04 | — | Approve/Reject scoped to authenticated userId | unit | `dotnet test tests/Stockr.Tests --filter "Category=Phase4" -v q` | ❌ W0 | ⬜ pending |
| 4-02-01 | 02 | 2 | DASH-01 | — | GET /api/recommendations returns only non-expired | unit | `dotnet test tests/Stockr.Tests --filter "Category=Phase4" -v q` | ❌ W0 | ⬜ pending |
| 4-03-01 | 03 | 3 | DASH-01 | — | Angular component renders cards from API data | manual | — | — | ⬜ pending |
| 4-03-02 | 03 | 3 | DASH-02 | — | Expand card shows all signal breakdown fields | manual | — | — | ⬜ pending |
| 4-03-03 | 03 | 3 | DASH-03 | — | Expired cards shown with reduced opacity and no buttons | manual | — | — | ⬜ pending |
| 4-03-04 | 03 | 3 | DASH-04 | — | Approve/Reject shows inline confirmation row | manual | — | — | ⬜ pending |
| 4-03-05 | 03 | 3 | DASH-05 | — | Analyze Now button disables for 5s after click | manual | — | — | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `backend/tests/Stockr.Tests/Infrastructure/RecommendationRepositoryPhase4Tests.cs` — stubs for DASH-02 (IndicatorsJson persistence)
- [ ] `backend/tests/Stockr.Tests/Api/RecommendationsControllerPhase4Tests.cs` — stubs for DASH-04 (approve/reject IDOR guard)

*Wave 0 creates test stubs before implementation begins.*

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Card list renders with real API data | DASH-01 | Angular template rendering requires browser | Navigate to /approvals while backend is running; verify one card per recommendation |
| Signal breakdown visible on expand | DASH-02 | DOM interaction (click to expand) requires browser | Click a card; verify RSI, MACD, Bollinger, EMA/SMA, volume, momentum, sentiment visible |
| Expired cards visually distinct | DASH-03 | CSS visual state requires browser | Wait for or mock an expiring card; verify opacity and hidden buttons |
| Confirmation row on Approve/Reject | DASH-04 | DOM interaction requires browser | Click Approve; verify confirmation row appears with confirm text and "Go Back" button |
| Analyze Now 5s debounce | DASH-05 | Timer-based behavior requires browser | Click Analyze Now twice quickly; verify second click has no effect for 5 seconds |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 20s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
