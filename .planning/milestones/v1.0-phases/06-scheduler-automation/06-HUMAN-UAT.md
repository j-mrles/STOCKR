---
status: partial
phase: 06-scheduler-automation
source: [06-VERIFICATION.md]
started: 2026-11-24T00:00:00Z
updated: 2026-11-24T00:00:00Z
audit_acknowledged:
  milestone: v1.1
  at: 2026-12-08
  gap_snapshot: "partial::scenarios=5"
---

## Current Test

[awaiting human testing]

## Tests

### 1. Set CRON_SECRET on Render

expected: Env var CRON_SECRET is set to a random 32+ character string in the Render dashboard (Environment section). POST /api/signals/run returns 401 without it, 202 with it.
result: [pending]

### 2. Configure cron-job.org pipeline job

expected: A cron job exists on cron-job.org that sends POST to /api/signals/run at schedule 0 13 * * 1-5 (13:00 UTC, Mon-Fri) with header X-Cron-Secret set to the same value as CRON_SECRET env var.
result: [pending]

### 3. Configure cron-job.org keepalive job

expected: A cron job exists on cron-job.org that sends GET to /health at schedule */10 * * * * (every 10 minutes). Response is 200 OK with { ok: true }.
result: [pending]

### 4. Live end-to-end trigger test

expected: Firing a real POST to /api/signals/run with the correct X-Cron-Secret header causes pipeline logs (Pipeline run <runId> started, Pipeline run <runId> complete) to appear in Render's log stream.
result: [pending]

### 5. Container uptime verification

expected: Render container stays warm throughout a full trading day (9:30 AM - 4:00 PM ET) with no cold-start restarts in Render logs, confirming the keepalive ping is effective.
result: [pending]

## Summary

total: 5
passed: 0
issues: 0
pending: 5
skipped: 0
blocked: 0

## Gaps
