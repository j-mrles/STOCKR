---
status: partial
phase: 03-recommendation-reasoning
source: [03-VERIFICATION.md]
started: 2026-11-23T00:00:00Z
updated: 2026-11-23T00:00:00Z
audit_acknowledged:
  milestone: v1.1
  at: 2026-12-08
  gap_snapshot: "partial::scenarios=2"
---

## Current Test

[awaiting human testing]

## Tests

### 1. Live Gemini pipeline end-to-end

expected: Call POST /api/recommendations/analyze with a real GOOGLE_AI_API_KEY and the Python signal engine running. The persisted TradeRecommendations rows must have all 5 fields (Action, Strength, Evidence, Reasoning, RiskLevel) populated with valid enum values, evidence contains at least one number (digit), and ExpiresAt is correctly computed relative to market close or +4 hours.
result: [pending]

### 2. Expiry filter live verification

expected: Call GET /api/recommendations after an analyze run against real Postgres. Results are ordered by CompositeScore DESC, expired records (ExpiresAt <= UtcNow) are excluded from the response, and non-expired records are returned as RecommendationResponse DTOs.
result: [pending]

## Summary

total: 2
passed: 0
issues: 0
pending: 2
skipped: 0
blocked: 0

## Gaps
