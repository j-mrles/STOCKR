---
phase: 06-scheduler-automation
fixed_at: 2026-11-24T00:00:00Z
review_path: .planning/phases/06-scheduler-automation/06-REVIEW.md
iteration: 1
findings_in_scope: 4
fixed: 4
skipped: 0
status: all_fixed
---

# Phase 06: Code Review Fix Report

**Fixed at:** 2026-11-24
**Source review:** .planning/phases/06-scheduler-automation/06-REVIEW.md
**Iteration:** 1

**Summary:**
- Findings in scope: 4 (CR-01, WR-01, WR-02, WR-03)
- Fixed: 4
- Skipped: 0

## Fixed Issues

### CR-01: Timing Attack on Cron Secret Comparison

**Files modified:** `backend/src/Stockr.Api/Controllers/SignalsController.cs`
**Commit:** 2cc0fbc4
**Applied fix:** Added `using System.Security.Cryptography` and `using System.Text` directives. Replaced the `providedSecret != expectedSecret` string equality check with `CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes)` after encoding both secrets as UTF-8 byte arrays, eliminating the timing side-channel.

### WR-01: Pipeline Integration Test Does Not Execute (Silent Broken Test)

**Files modified:** `backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs`
**Commit:** 20cf9a37
**Applied fix:** Replaced the broken mock-only approach (which set up `CreateScope()` while production calls `CreateAsyncScope()`, an extension method unmockable via Moq) with a real `ServiceCollection`/`ServiceProvider` backed by an in-memory database. The controller now receives a real `IServiceScopeFactory` from the built provider, ensuring `RunPipelineAsync` exercises the actual `CreateAsyncScope()` path and `AnalyzeAsync` is genuinely invoked. Also addresses WR-02 (see below).

### WR-02: `Task.Delay(500)` as Synchronization in Test is Flaky

**Files modified:** `backend/tests/Stockr.Tests/Api/SignalsControllerTests.cs`
**Commit:** 20cf9a37
**Applied fix:** Removed the fixed `Task.Delay(500)` race condition. Replaced with a `TaskCompletionSource` that is signalled inside a `Callback()` on the `AnalyzeAsync(2, ...)` mock setup. The test awaits `pipelineDone.Task.WaitAsync(TimeSpan.FromSeconds(5))`, which completes deterministically as soon as the background task reaches user 2, with a 5-second safety timeout. Fixed in the same commit as WR-01 since both issues were in the same test method.

### WR-03: `http://localhost:4200` Hardcoded in Production CORS Allow-List

**Files modified:** `backend/src/Stockr.Api/Program.cs`
**Commit:** 3b468dba
**Applied fix:** Changed the production `allowedOrigins` initializer from `new List<string> { "http://localhost:4200" }` to `new List<string>()`. Production origins now derive exclusively from `FrontendUrl` configuration and the `ALLOWED_ORIGINS` environment variable, eliminating the unnecessary localhost entry from the production allow-list.

---

_Fixed: 2026-11-24_
_Fixer: Claude (gsd-code-fixer)_
_Iteration: 1_
