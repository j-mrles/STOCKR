---
phase: 6
slug: scheduler-automation
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-11-24
---

# Phase 6 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit 2.9.3 + Moq 4.20.72 |
| **Config file** | none (implicit xUnit runner) |
| **Quick run command** | `cd backend && dotnet test tests/Stockr.Tests/ --filter "Category=Phase6" -x` |
| **Full suite command** | `cd backend && dotnet test tests/Stockr.Tests/` |
| **Estimated runtime** | ~15 seconds |

---

## Sampling Rate

- **After every task commit:** Run `cd backend && dotnet test tests/Stockr.Tests/ --filter "Category=Phase6" -x`
- **After every plan wave:** Run `cd backend && dotnet test tests/Stockr.Tests/`
- **Before `/gsd-verify-work`:** Full suite must be green
- **Max feedback latency:** ~15 seconds

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 06-01-01 | 01 | 0 | SCHED-01 | — | N/A | unit stub | `dotnet test --filter "Category=Phase6&FullyQualifiedName~SignalsController"` | ❌ W0 | ⬜ pending |
| 06-01-02 | 01 | 0 | SCHED-02 | — | N/A | unit stub | `dotnet test --filter "Category=Phase6&FullyQualifiedName~HealthEndpoint"` | ❌ W0 | ⬜ pending |
| 06-01-03 | 01 | 1 | SCHED-01 | T-6-01 | Secret key required; missing/wrong returns 401 | unit | `dotnet test --filter "Category=Phase6&FullyQualifiedName~SignalsController"` | ✅ W0 | ⬜ pending |
| 06-01-04 | 01 | 1 | SCHED-01 | — | Background task processes all users | unit (mock) | same | ✅ W0 | ⬜ pending |
| 06-01-05 | 01 | 1 | SCHED-01 | — | Per-user exception does not abort run | unit | same | ✅ W0 | ⬜ pending |
| 06-01-06 | 01 | 1 | SCHED-02 | — | GET /health returns 200 | unit | `dotnet test --filter "Category=Phase6&FullyQualifiedName~HealthEndpoint"` | ✅ W0 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs` — stubs for SCHED-01 (secret validation, 202 response, background pipeline dispatch, per-user error isolation)
- [ ] `backend/tests/Stockr.Tests/Api/HealthEndpointTests.cs` — stubs for SCHED-02 (GET /health returns 200)

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| cron-job.org fires at 8:30 AM ET | SCHED-01 | External service configuration | Configure cron-job.org job and verify POST /api/signals/run is called next market day |
| Container stays warm through trading day | SCHED-02 | Requires live Render deployment + 8-hour observation | Monitor Render logs for cold-start restarts between 9:30 AM and 4:00 PM ET |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 15s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
