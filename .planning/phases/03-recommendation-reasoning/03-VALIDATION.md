---
phase: 3
slug: recommendation-reasoning
status: draft
nyquist_compliant: false
wave_0_complete: false
created: 2026-11-23
---

# Phase 3 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit 2.9.3 + Moq 4.20.72 + EF InMemory |
| **Config file** | `backend/tests/Stockr.Tests/Stockr.Tests.csproj` |
| **Quick run command** | `cd backend && dotnet test tests/Stockr.Tests --filter "Category=Phase3" -v q` |
| **Full suite command** | `cd backend && dotnet test tests/Stockr.Tests -v q` |
| **Estimated runtime** | ~15 seconds |

---

## Sampling Rate

- **After every task commit:** Run `cd backend && dotnet test tests/Stockr.Tests --filter "Category=Phase3" -v q`
- **After every plan wave:** Run `cd backend && dotnet test tests/Stockr.Tests -v q`
- **Before `/gsd-verify-work`:** Full suite must be green
- **Max feedback latency:** 15 seconds

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 03-01-01 | 01 | 1 | REC-01, REC-03, REC-04 | — | Enum values validated strictly (no arbitrary strings stored) | unit | `dotnet test --filter "RecommendationValidation"` | ❌ W0 | ⬜ pending |
| 03-01-02 | 01 | 1 | REC-02 | — | Evidence retry on generic response | unit | `dotnet test --filter "EvidenceQualityCheck"` | ❌ W0 | ⬜ pending |
| 03-01-03 | 01 | 1 | REC-05 | — | ExpiresAt = min(GeneratedAt+4h, market close ET) | unit | `dotnet test --filter "ExpiryCalculation"` | ❌ W0 | ⬜ pending |
| 03-02-01 | 02 | 2 | REC-01..REC-05 | — | Full pipeline persists valid recommendation | integration | `dotnet test --filter "RecommendationRepositoryTests"` | ❌ W0 | ⬜ pending |
| 03-02-02 | 02 | 2 | REC-05 | — | GET returns only non-expired records | integration | `dotnet test --filter "RecommendationRepositoryTests"` | ❌ W0 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `backend/tests/Stockr.Tests/Recommendations/RecommendationValidationTests.cs` — stubs for REC-01, REC-03, REC-04
- [ ] `backend/tests/Stockr.Tests/Recommendations/EvidenceQualityTests.cs` — stubs for REC-02
- [ ] `backend/tests/Stockr.Tests/Recommendations/ExpiryCalculationTests.cs` — stubs for REC-05a
- [ ] `backend/tests/Stockr.Tests/Recommendations/RecommendationRepositoryTests.cs` — integration stubs for REC-05b

*xUnit + Moq already installed — no new framework installs needed.*

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| POST /api/recommendations/analyze returns 202 and triggers pipeline | REC-01..05 | Requires running services + Gemini API key | 1. Ensure local backend + auth service running. 2. POST to /api/recommendations/analyze with valid JWT. 3. GET /api/recommendations — verify at least one record with Action/Strength/Evidence/Reasoning/RiskLevel populated. |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 15s
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
