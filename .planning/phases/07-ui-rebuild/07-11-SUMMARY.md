---
phase: 07-ui-rebuild
plan: 11
subsystem: testing
tags: [playwright, review-harness, phase-gate, pull-request, netlify-preview]
requires:
  - phase: 07-ui-rebuild
    provides: "07-07..07-10 screens, a11y fixes, mock-api helper"
provides:
  - "tests/review.spec.ts: D-16 mocked review harness (skipped unless STOCKR_REVIEW=1)"
  - "Green phase gate certification for branch phase-07-ui-rebuild"
  - "Open PR #43 to main (not merged)"
affects: [07-12]
tech-stack:
  added: []
  patterns: ["env-gated Playwright spec that pauses for manual click-through on mocks"]
key-files:
  created: [tests/review.spec.ts]
  modified: []
key-decisions:
  - "Review harness is a Playwright spec, not app code: nothing under frontend/src changes, production bundle unaffected (D-16)"
patterns-established:
  - "STOCKR_REVIEW / STOCKR_REVIEW_DEVICE / STOCKR_REVIEW_NO_PAUSE env contract for the mocked review browser"
status: complete
completed: 2026-12-04
commits: 1
plan_head_before: a73ceab95eec7df29945c499f28f331455e5836d
plan_head_after: e696583283745c16d1f76551b7389856934e3257
actuals:
  tokens: 700
  tasks: 3
  commits: 1
---

# Phase 7 Plan 11: Review Harness, Phase Gate and Pull Request Summary

**Env-gated mocked review browser (`tests/review.spec.ts`), every automated phase gate green, branch pushed and PR #43 open against main with CI and Netlify preview passing.**

## Pull request

- PR: https://github.com/j-mrles/STOCKR/pull/43 (state OPEN, base main, head phase-07-ui-rebuild; not merged, no auto-merge)
- `build-frontend`: pass (57s)
- `build-backend`: pass (30s)
- Netlify deploy preview: https://deploy-preview-43--gilded-druid-af962c.netlify.app (Deploy Preview ready; header/redirect rules pass, pages-changed skipped). Per D-15 use it for logged-out pages only; the PR body forbids adding the preview origin to Render `ALLOWED_ORIGINS`.

## Tasks

1. **Task 1 (tracer): review harness** - commit `e6965832` (only `tests/review.spec.ts`). Default run: 1 skipped. `STOCKR_REVIEW=1 STOCKR_REVIEW_NO_PAUSE=1`: 1 passed at desktop (1440x900) and at phone (390x844, touch). Approve is fulfilled locally with the fake id `REVIEW-ONLY-0001`; the shared mock aborts and records every unmocked non-GET and every production-host request (T-07-24).
2. **Task 2: phase gate** - no file changes needed; all gates green (below).
3. **Task 3: push and PR** - pushed `phase-07-ui-rebuild` only, opened PR #43 with the D-15 / ALLOWED_ORIGINS / D-17 guidance; body ends with the Claude Code line.

## Phase gate results

| Gate | Result |
|------|--------|
| `bash tests/tools/audit-k-deck.sh` | `audit: clean` |
| Production build | exit 0; Initial total **724.07 kB** raw (178.94 kB transfer) vs 07-01 baseline **714.10 kB** (+9.97 kB, under the +100 kB flag threshold); 500 kB budget Warning pre-existing, no `Error:` |
| Full mocked suite (11 spec files) | 168 passed, 1 skipped (review harness, by default), 0 failed, 0 flaky |
| Screenshots | 11 `-390.png` + 11 `-1440.png` in `tests/screenshots/phase-07/`, none tracked (dir is gitignored) |
| Protected files vs main (and vs origin/main) | unchanged: netlify.toml, backend/, frontend/package.json + lockfile, app.routes.ts, frontend/src/app/core/**; root package.json has no build script |
| Selector preservation (D-11) | all 12 template strings the live specs rely on present |

## D-17: live-backend specs not run

`tests/stockr-dashboard.spec.ts` and `tests/v1-uat.spec.ts` need a running backend (no .NET here) and were not run. To run them manually against a live backend (non-blocking), from the repo root with the API on :5100 and the Angular dev server available:

```
npx playwright test tests/stockr-dashboard.spec.ts tests/v1-uat.spec.ts
```

## How to open the mocked review browser (for the 07-12 checkpoint)

- Git Bash: `STOCKR_REVIEW=1 PW_PORT=4211 npx playwright test tests/review.spec.ts --headed` (add `STOCKR_REVIEW_DEVICE=phone` for phone size)
- PowerShell: `$env:STOCKR_REVIEW='1'; $env:PW_PORT='4211'; npx playwright test tests/review.spec.ts --headed`

## Deviations from Plan

None - plan executed exactly as written. No gate failed, so no owning-file fixes were made.

## Known Stubs

None.

## Deferred items (pre-existing, out of scope)

Portfolio Symbol sort no-op (`sortedPositions()` subtracts strings, NaN) is logged in `deferred-items.md` and mentioned in the PR body.

## Threat Flags

None. The harness adds no network surface; `T-07-24` to `T-07-26` mitigations applied (fake approve id, abort of unmocked non-GET and prod host, clean-tree check before push, screenshots/test output gitignored). No package was added (T-07-SC).

## Self-Check: PASSED

- `tests/review.spec.ts` present; commit `e6965832` present; PR #43 OPEN; STATE.md and ROADMAP.md not modified.
