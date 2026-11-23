# Phase 3: Recommendation & Reasoning - Research

**Researched:** 2026-11-23
**Domain:** .NET / Semantic Kernel / Gemini 2.5 Flash / EF Core SQLite / structured JSON output
**Confidence:** HIGH

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**Gemini Integration Approach**
- New dedicated service `RecommendationService` in `Stockr.Infrastructure/Recommendations/` — keep separate from `TradingAgentService` which handles chat; cleaner single-responsibility separation
- Call Python signal engine via `HttpClient` with `ISignalServiceClient` abstraction — mirrors existing `RobinhoodMcpClient` pattern; `SignalService:BaseUrl` env var (default `http://localhost:8000`)
- Gemini prompt requests structured JSON output directly — parse and validate field values against allowed enums; if Evidence is generic (no signal values quoted), retry once then accept
- Use same `gemini-2.5-flash` model and `GOOGLE_AI_API_KEY` already configured for `TradingAgentService`

**TradeRecommendation Entity Design**
- Restore and expand `TradeRecommendation` in `Stockr.Domain/Trading/TradeRecommendation.cs` with new fields: `Action` (string), `Strength` (string), `Evidence` (string), `Reasoning` (string), `RiskLevel` (string), `GeneratedAt` (DateTime), `ExpiresAt` (DateTime)
- Keep existing Phase 1 fields: Id, UserId, Symbol, Side, Quantity, Status, CreatedAt, UpdatedAt — backward compatible with any tests that survived
- EF migration: `ExpandTradeRecommendations` — restores DbSet and adds new columns; DbContext needs `DbSet<TradeRecommendation> TradeRecommendations` restored
- Index on `(UserId, ExpiresAt)` for the GET endpoint's non-expired filter

**API Design & Persistence**
- New `RecommendationsController` at `/api/recommendations` with two endpoints:
  - `POST /api/recommendations/analyze` — triggers signal fetch → Gemini reasoning → persist for user's watchlist (202 Accepted, runs synchronously for now)
  - `GET /api/recommendations` — returns non-expired records for authenticated user, ordered by composite score descending
- Both endpoints require `[Authorize]` — user ID from `ICurrentUserService.GetUserId()`
- `IRecommendationRepository` abstraction for persistence — follows existing `IWatchlistRepository` pattern

**Expiry Calculation**
- ExpiresAt = GeneratedAt + 4 hours unless next market close (4:00 PM ET) is sooner
- Market hours check: if current time is before 4 PM ET on a weekday, ExpiresAt = today 4 PM ET; otherwise ExpiresAt = GeneratedAt + 4 hours
- Helper method in domain or service: `GetExpiresAt(DateTime generatedAt)`

**Testing Strategy**
- Unit test: Gemini response validation logic (evidence check, retry on generic response, enum validation)
- Unit test: Expiry calculation helper with edge cases (before/after market close, weekend)
- Integration test: Full pipeline mocked at `ISignalServiceClient` level — verify recommendation is persisted with all required fields
- xUnit pattern matching existing `Stockr.Tests` project

### Claude's Discretion
- Exact Gemini prompt wording (must produce JSON with Action/Strength/Evidence/Reasoning/RiskLevel)
- Whether to process symbols sequentially or in a batch Gemini call
- Maximum evidence length before truncation
- Status field value for newly generated recommendations ("Active" vs keeping "Pending")

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within phase scope.
</user_constraints>

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| REC-01 | Gemini produces a Buy/Hold/Sell verdict with Strong/Moderate/Weak strength per symbol | Semantic Kernel `InvokePromptAsync` with strict JSON schema in system prompt; enum validation post-parse |
| REC-02 | Gemini's response includes an evidence field quoting specific signal values from the input | Evidence quality check: regex for digit pattern in evidence string; retry once if no numeric value found |
| REC-03 | Gemini's response includes a one-sentence plain-English reasoning summary | Prompted via system instructions; validated post-parse that Reasoning is non-empty and contains no newlines |
| REC-04 | Gemini's response includes a Low/Medium/High risk level | Same enum validation pattern as REC-01 — parsed and validated against allowed set |
| REC-05 | Recommendations stored with GeneratedAt + ExpiresAt; GET returns only non-expired | ExpiresAt helper method + EF Core WHERE filter on ExpiresAt > UtcNow |
</phase_requirements>

---

## Summary

Phase 3 adds a structured AI reasoning pipeline to the .NET backend. The pattern is: fetch user watchlist symbols → call Python signal engine → pass signals to Gemini 2.5 Flash via Semantic Kernel → parse and validate the JSON response → persist a `TradeRecommendation` record with expiry.

The core challenge is not Gemini integration itself (that pattern already exists in `TradingAgentService`) — it is structural JSON parsing with validation, the evidence quality check with retry, and the EF Core entity restoration after the Phase 2 accidental deletion. The expiry calculation requires Eastern Time zone awareness in a UTC-based system.

The existing test infrastructure in `Stockr.Tests` uses xUnit + Moq + EF Core InMemory, all of which directly support the testing strategy for this phase. No new test packages are required.

**Primary recommendation:** Use `Kernel.InvokePromptAsync()` with a carefully crafted system prompt that demands raw JSON output (no markdown fences). Parse with `System.Text.Json`, validate all enum fields, check evidence for numeric content with `Regex.IsMatch(@"\d", evidence)`, and retry once if the check fails.

---

## Standard Stack

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| Microsoft.SemanticKernel | 1.79.0 | Gemini 2.5 Flash prompt invocation | Already in codebase; `BuildKernel()` pattern established in `TradingAgentService` [VERIFIED: Stockr.Infrastructure.csproj] |
| Microsoft.SemanticKernel.Connectors.Google | 1.79.0-alpha | `AddGoogleAIGeminiChatCompletion` provider | Only Google connector available for SK at this version [VERIFIED: Stockr.Infrastructure.csproj] |
| Microsoft.EntityFrameworkCore.Sqlite | 9.0.0 | Persist `TradeRecommendation` records | Existing ORM for all entities [VERIFIED: Stockr.Infrastructure.csproj] |
| Microsoft.Extensions.Http | 9.0.0 | `IHttpClientFactory` for `ISignalServiceClient` | Existing pattern for `RobinhoodMcpClient`, `FinnhubStockPriceService` [VERIFIED: Stockr.Infrastructure.csproj] |
| System.Text.Json | (BCL, net10.0) | Parse Gemini JSON response | Built-in; already used throughout codebase [VERIFIED: TradingAgentService.cs] |

### Supporting
| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| xUnit | 2.9.3 | Unit and integration tests | Existing test project [VERIFIED: Stockr.Tests.csproj] |
| Moq | 4.20.72 | Mock `ISignalServiceClient`, `IRecommendationRepository` | Existing test pattern [VERIFIED: Stockr.Tests.csproj] |
| Microsoft.EntityFrameworkCore.InMemory | 9.0.0 | In-memory DB for integration tests | Already referenced in Stockr.Tests [VERIFIED: Stockr.Tests.csproj] |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| `InvokePromptAsync` (SK) | Direct `HttpClient` to Gemini REST API | SK adds abstraction overhead but provides established retry/kernel patterns already in codebase; no reason to bypass it |
| Regex numeric evidence check | NLP library | Regex is sufficient and zero-dependency; NLP adds 400MB+ and is explicitly avoided in this project |

**No new packages to install.** All required libraries are already in `Stockr.Infrastructure.csproj` or `Stockr.Tests.csproj`.

---

## Architecture Patterns

### Recommended Project Structure

```
backend/src/
├── Stockr.Domain/
│   └── Trading/
│       └── TradeRecommendation.cs         # restored + expanded entity
├── Stockr.Application/
│   └── Recommendations/
│       ├── Abstractions/
│       │   ├── IRecommendationRepository.cs
│       │   └── ISignalServiceClient.cs
│       └── Dtos/
│           ├── SignalRequest.cs
│           ├── SymbolSignalDto.cs
│           └── RecommendationResponse.cs
├── Stockr.Infrastructure/
│   ├── Data/
│   │   └── StockrDbContext.cs             # add DbSet<TradeRecommendation>
│   ├── Migrations/
│   │   └── {timestamp}_ExpandTradeRecommendations.cs
│   ├── Persistence/
│   │   └── RecommendationRepository.cs
│   └── Recommendations/
│       ├── RecommendationService.cs       # orchestrates: signals → Gemini → persist
│       └── SignalServiceClient.cs         # HttpClient impl of ISignalServiceClient
└── Stockr.Api/
    └── Controllers/
        └── RecommendationsController.cs
```

### Pattern 1: Signal Service Client (HttpClient abstraction)

**What:** `ISignalServiceClient` mirrors the `IRobinhoodService` / `RobinhoodMcpClient` pattern. Registered with `AddHttpClient<ISignalServiceClient, SignalServiceClient>()`. Base URL read from `configuration["SignalService:BaseUrl"]` with env var fallback.

**When to use:** Any call to `POST /signals/compute` on the Python auth service.

```csharp
// Source: existing RobinhoodMcpClient.cs pattern
// Stockr.Application/Recommendations/Abstractions/ISignalServiceClient.cs
public interface ISignalServiceClient
{
    Task<SignalResponse> ComputeSignalsAsync(IReadOnlyList<string> symbols,
        CancellationToken ct = default);
}

// Stockr.Infrastructure/Recommendations/SignalServiceClient.cs
public class SignalServiceClient : ISignalServiceClient
{
    private readonly HttpClient _httpClient;

    public SignalServiceClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri(
            configuration["SignalService:BaseUrl"]
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000");
    }

    public async Task<SignalResponse> ComputeSignalsAsync(
        IReadOnlyList<string> symbols, CancellationToken ct = default)
    {
        var payload = new SignalRequest { Symbols = symbols };
        var response = await _httpClient.PostAsJsonAsync("/signals/compute", payload, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SignalResponse>(ct)
            ?? throw new InvalidOperationException("Signal service returned null response.");
    }
}
```

### Pattern 2: Gemini Structured JSON Prompt

**What:** A single `InvokePromptAsync` call per symbol (or batched). System prompt demands raw JSON only — no markdown code fences. Response is deserialized and all fields validated against their allowed value sets.

**When to use:** Each symbol with `signal == "ok"` from the signal engine.

```csharp
// Source: TradingAgentService.cs BuildKernel() pattern + SK docs
private Kernel BuildKernel()
{
    var builder = Kernel.CreateBuilder();
#pragma warning disable SKEXP0070
    builder.AddGoogleAIGeminiChatCompletion(
        modelId: "gemini-2.5-flash",
        apiKey: _apiKey);
#pragma warning restore SKEXP0070
    return builder.Build();
}

private const string SystemPrompt = """
    You are a financial signal analyst. Given technical indicator data for a stock,
    return ONLY a valid JSON object — no markdown, no explanation, no code fences.

    Required JSON structure:
    {
      "action": "Buy" | "Hold" | "Sell",
      "strength": "Strong" | "Moderate" | "Weak",
      "evidence": "string quoting at least one specific numeric indicator value",
      "reasoning": "one sentence plain-English explanation for a non-technical investor",
      "risk_level": "Low" | "Medium" | "High"
    }

    Rules:
    - action MUST be exactly one of: Buy, Hold, Sell
    - strength MUST be exactly one of: Strong, Moderate, Weak
    - risk_level MUST be exactly one of: Low, Medium, High
    - evidence MUST quote at least one specific number from the input (e.g., "RSI at 34.2")
    - reasoning MUST be a single sentence with no line breaks
    """;
```

### Pattern 3: Evidence Quality Check with Retry

**What:** After parsing Gemini JSON, check that `Evidence` contains at least one numeric value. If not, re-invoke Gemini once with an explicit correction instruction. Accept whatever the second attempt returns.

**When to use:** After every Gemini parse, before persisting.

```csharp
// Source: CONTEXT.md specifics section
private static bool HasNumericEvidence(string evidence) =>
    Regex.IsMatch(evidence, @"\d");

private async Task<GeminiRecommendation> InvokeWithRetryAsync(
    Kernel kernel, string userPrompt, CancellationToken ct)
{
    var first = await InvokePromptAsync(kernel, userPrompt, ct);
    if (HasNumericEvidence(first.Evidence))
        return first;

    // Retry once with correction hint
    var correctionPrompt = userPrompt +
        "\n\nIMPORTANT: Your previous evidence field contained no specific numbers. " +
        "You MUST quote at least one numeric value from the indicators (e.g., 'RSI at 34.2').";
    return await InvokePromptAsync(kernel, correctionPrompt, ct);
}
```

### Pattern 4: EF Core Entity Restoration

**What:** `TradeRecommendation` table was never actually created in the database (entity existed in domain but DbSet was removed before migrations ran). The safe EF migration approach is to treat this as a `CreateTable` migration (not `AddColumn`), because the table does not exist in the live DB.

**When to use:** Creating the `ExpandTradeRecommendations` migration.

```csharp
// Source: existing migration pattern (20261008232756_AddWatchlistItems.cs)
// The migration creates the table fresh — no existing rows to preserve.
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.CreateTable(
        name: "TradeRecommendations",
        columns: table => new
        {
            Id = table.Column<int>(nullable: false)
                .Annotation("Sqlite:Autoincrement", true),
            UserId = table.Column<int>(nullable: false),
            Symbol = table.Column<string>(maxLength: 10, nullable: false),
            Side = table.Column<string>(maxLength: 10, nullable: false),
            Quantity = table.Column<decimal>(nullable: false),
            Status = table.Column<string>(maxLength: 20, nullable: false),
            Action = table.Column<string>(maxLength: 10, nullable: false),
            Strength = table.Column<string>(maxLength: 10, nullable: false),
            Evidence = table.Column<string>(nullable: false),
            Reasoning = table.Column<string>(nullable: false),
            RiskLevel = table.Column<string>(maxLength: 10, nullable: false),
            CompositeScore = table.Column<double>(nullable: true),
            GeneratedAt = table.Column<DateTime>(nullable: false),
            ExpiresAt = table.Column<DateTime>(nullable: false),
            CreatedAt = table.Column<DateTime>(nullable: false),
            UpdatedAt = table.Column<DateTime>(nullable: false)
        },
        constraints: table => table.PrimaryKey("PK_TradeRecommendations", x => x.Id));

    migrationBuilder.CreateIndex(
        name: "IX_TradeRecommendations_UserId_ExpiresAt",
        table: "TradeRecommendations",
        columns: new[] { "UserId", "ExpiresAt" });
}
```

### Pattern 5: ExpiresAt Calculation (Eastern Time)

**What:** Compare GeneratedAt to 4 PM ET on the same weekday. If the generated time (UTC-converted to ET) is before 4 PM ET and is on a weekday, use 4 PM ET today; otherwise use GeneratedAt + 4 hours.

**Key detail:** `TimeZoneInfo.FindSystemTimeZoneById("America/New_York")` is the cross-platform IANA ID for Eastern Time on .NET 10. The Windows ID `"Eastern Standard Time"` also works on Windows but fails on Linux (Render). Use IANA ID.

```csharp
// Source: [ASSUMED] .NET TimeZoneInfo IANA support (added .NET 6+)
public static DateTime GetExpiresAt(DateTime generatedAtUtc)
{
    var easternZone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    var generatedEt = TimeZoneInfo.ConvertTimeFromUtc(generatedAtUtc, easternZone);

    // Market close: 4 PM ET on weekdays
    var isWeekday = generatedEt.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday;
    var marketCloseEt = generatedEt.Date.AddHours(16); // 4:00 PM ET
    var marketCloseUtc = TimeZoneInfo.ConvertTimeToUtc(marketCloseEt, easternZone);

    var fourHoursLater = generatedAtUtc.AddHours(4);

    if (isWeekday && generatedEt.TimeOfDay < TimeSpan.FromHours(16))
    {
        // Before market close — use whichever is sooner
        return marketCloseUtc < fourHoursLater ? marketCloseUtc : fourHoursLater;
    }

    // After market close or weekend — always 4 hours
    return fourHoursLater;
}
```

### Anti-Patterns to Avoid

- **Parsing Gemini response as markdown:** Gemini sometimes wraps JSON in ` ```json ``` ` even when instructed not to. Always strip markdown fences before `JsonSerializer.Deserialize`. Add a pre-parse strip step: `Regex.Replace(raw, @"```[a-z]*\n?|```", "").Trim()`.
- **Using Windows-only TZ ID:** `"Eastern Standard Time"` works on dev (macOS/Windows) but fails silently on Render (Linux). Always use IANA ID `"America/New_York"`.
- **Storing AI strings without null guard:** Gemini can return null for any field if the model misbehaves. Validate all five required fields are non-null/non-empty before persisting; throw or discard rather than storing a partial record.
- **Using `AddGoogleAIGeminiChatCompletion` directly in `RecommendationService`:** The pattern creates a new `Kernel` per call (see `TradingAgentService.BuildKernel()`). This is acceptable for SK 1.79; don't try to singleton-inject the kernel.
- **Calling signal engine with empty symbol list:** The Python endpoint returns HTTP 400 for empty lists. Guard upstream in the controller/service.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| JSON serialization of Gemini response | Custom string parser | `System.Text.Json` with `PropertyNameCaseInsensitive = true` | Already used in `TradingAgentService`; handles nested objects correctly |
| HttpClient management for signal service | `new HttpClient()` | `IHttpClientFactory` via `AddHttpClient<>()` | Socket exhaustion; existing project pattern |
| EF Core migrations | Manual SQL | `dotnet ef migrations add` + `add-migration` | Existing migration history must be tracked; manual SQL breaks the snapshot |
| TimeZone conversion | Hand-rolled UTC offset math | `TimeZoneInfo.ConvertTimeFromUtc` / `ConvertTimeToUtc` | DST transitions (ET is UTC-5 in winter, UTC-4 in summer) make manual offsets wrong twice a year |

**Key insight:** Every helper problem in this phase has a BCL or EF solution. Complexity lives in the prompt design and validation logic, not in infrastructure plumbing.

---

## Common Pitfalls

### Pitfall 1: Gemini Markdown Wrapping
**What goes wrong:** Even with explicit "return only JSON" instructions, `gemini-2.5-flash` sometimes wraps the response in ` ```json ``` `. `JsonSerializer.Deserialize` throws `JsonException` on the backticks.
**Why it happens:** The model's RLHF training strongly associates JSON with markdown code blocks.
**How to avoid:** Strip markdown fences before deserialization: `Regex.Replace(raw, @"```[a-z]*\n?|```", "").Trim()`.
**Warning signs:** `JsonException: 'backtick' is an invalid start of a value` in logs.

### Pitfall 2: TradeRecommendation Migration Conflict
**What goes wrong:** EF Core's `ModelSnapshot` does not contain `TradeRecommendations`. Running `dotnet ef migrations add ExpandTradeRecommendations` will generate a `CreateTable` migration. If a developer manually runs `AddColumn` migrations expecting the table already exists, the migration will fail at runtime.
**Why it happens:** The entity was deleted after being added in Phase 1 commit `eae6599e` but before any migration ran (Phase 2 commit `5c46e471` removed it). The table was never created.
**How to avoid:** Confirm: `sqlite3 stockr.db ".tables"` does NOT show `TradeRecommendations`. Use `CreateTable` in the migration, not `AddColumn`.
**Warning signs:** `no such table: TradeRecommendations` on first access; or if `AddColumn` migration appears in the generated output — that means the snapshot incorrectly thinks the table exists.

### Pitfall 3: ExpiresAt DST Offset Error
**What goes wrong:** Hardcoding UTC-4 or UTC-5 for Eastern Time causes recommendations to expire 1 hour early or late on the two DST transition days per year.
**Why it happens:** Eastern Time is UTC-5 (EST) in winter and UTC-4 (EDT) in summer; the transition happens at 2 AM.
**How to avoid:** Use `TimeZoneInfo.FindSystemTimeZoneById("America/New_York")` — the IANA ID works on all platforms (.NET 6+). Do NOT use `"Eastern Standard Time"` (Windows registry ID only).
**Warning signs:** Expiry timestamps off by exactly 1 hour in March or November.

### Pitfall 4: `InvokePromptAsync` Returning Null Content
**What goes wrong:** SK `InvokePromptAsync` can return an empty string if the model returns a safety-filtered response or a network timeout occurs. `JsonSerializer.Deserialize(null)` throws.
**Why it happens:** Gemini 2.5 Flash has built-in safety filters that can silently drop responses for financial content in edge cases.
**How to avoid:** Null-guard the result: `var raw = result?.GetValue<string>(); if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("Gemini returned empty response.")`.
**Warning signs:** `NullReferenceException` in deserialization; zero recommendations persisted for a valid watchlist.

### Pitfall 5: Signal Engine "insufficient_data" Symbols Passed to Gemini
**What goes wrong:** Passing a `SymbolSignal` with `signal == "insufficient_data"` and `indicators == null` to Gemini causes the model to hallucinate indicator values.
**Why it happens:** The null indicators object becomes `{}` or `null` in the JSON prompt, and the model fills in plausible-sounding fake numbers.
**How to avoid:** Filter before Gemini: `var validSignals = signals.Where(s => s.Signal == "ok").ToList()`. Log skipped symbols at INFO level.
**Warning signs:** Gemini response contains indicator values that don't match the signal engine output; evidence field quotes numbers that weren't in the input.

### Pitfall 6: `#pragma warning disable SKEXP0070` Required
**What goes wrong:** `AddGoogleAIGeminiChatCompletion` and `GeminiPromptExecutionSettings` are marked experimental in SK 1.79.0-alpha. Without the pragma suppression, the build fails (warnings-as-errors).
**Why it happens:** The Google connector is still in alpha at this SK version.
**How to avoid:** Wrap `BuildKernel()` and execution settings in `#pragma warning disable SKEXP0070` / `#pragma warning restore SKEXP0070` exactly as `TradingAgentService.cs` does. [VERIFIED: TradingAgentService.cs lines 59-64, 123-129]

---

## Code Examples

### SignalServiceClient — POST to Python Engine

```csharp
// Source: RobinhoodMcpClient.cs constructor pattern + WatchlistRepository.cs usage
public class SignalServiceClient : ISignalServiceClient
{
    private readonly HttpClient _httpClient;

    public SignalServiceClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri(
            configuration["SignalService:BaseUrl"]
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000");
    }

    public async Task<SignalResponse> ComputeSignalsAsync(
        IReadOnlyList<string> symbols, CancellationToken ct = default)
    {
        var payload = new { symbols };
        using var response = await _httpClient.PostAsJsonAsync("/signals/compute", payload, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SignalResponse>(ct)
            ?? throw new InvalidOperationException("Signal service returned null.");
    }
}
```

### Signal Request/Response DTOs Matching Python Contract

```csharp
// Source: auth_service/main.py SymbolSignal and IndicatorData models (lines 66-98)
public record SignalRequest(IReadOnlyList<string> Symbols);

public record IndicatorData(
    double? Rsi, double? Macd, double? MacdHistogram, double? MacdSignal,
    double? BbUpper, double? BbMiddle, double? BbLower,
    double? Ema20, double? Ema50, double? Sma50, double? Sma200,
    double? VolumeZscore, double? Momentum5d, double? Momentum20d,
    double? SentimentScore);

public record SymbolSignalDto(
    string Symbol,
    string Signal,          // "ok" | "insufficient_data"
    double? CompositeScore,
    IndicatorData? Indicators,
    string? Reason);

public record SignalResponse(List<SymbolSignalDto> Symbols);
```

**Note:** JSON property names from Python are `snake_case`. Use `JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }` when deserializing. [VERIFIED: auth_service/main.py SymbolSignal model]

### Gemini Prompt Invocation

```csharp
// Source: TradingAgentService.cs BuildKernel() and GetSuggestionsAsync() pattern
private async Task<GeminiRecommendation?> InvokeGeminiAsync(
    string symbol, SymbolSignalDto signal, CancellationToken ct)
{
    var kernel = BuildKernel(); // reuse BuildKernel pattern from TradingAgentService
    var userPrompt = BuildSignalPrompt(symbol, signal);

    var result = await kernel.InvokePromptAsync(userPrompt,
        new KernelArguments(new PromptExecutionSettings { ... }), ct);

    var raw = result?.GetValue<string>() ?? string.Empty;
    if (string.IsNullOrWhiteSpace(raw))
        return null;

    // Strip markdown fences if present
    raw = Regex.Replace(raw, @"```[a-z]*\n?|```", "").Trim();

    return JsonSerializer.Deserialize<GeminiRecommendation>(raw,
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
}
```

### RecommendationRepository — GET Non-Expired

```csharp
// Source: WatchlistRepository.cs pattern + EF Core LINQ
public async Task<IReadOnlyList<TradeRecommendation>> GetActiveAsync(
    int userId, CancellationToken ct = default)
{
    var now = DateTime.UtcNow;
    return await _dbContext.TradeRecommendations
        .Where(r => r.UserId == userId && r.ExpiresAt > now)
        .OrderByDescending(r => r.CompositeScore)
        .ToListAsync(ct);
}
```

### DI Registration for New Services

```csharp
// Source: DependencyInjection.cs pattern
// Add to Stockr.Infrastructure/DependencyInjection.cs AddInfrastructure()
services.AddHttpClient<ISignalServiceClient, SignalServiceClient>();
services.AddScoped<IRecommendationRepository, RecommendationRepository>();
services.AddScoped<IRecommendationService, RecommendationService>();
```

---

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| Delimiter-wrapped JSON `[SUGGESTIONS]...[/SUGGESTIONS]` | Direct JSON response with system prompt | Used in TradingAgentService; this phase should use direct JSON | Simpler parsing, no regex extraction of outer wrapper needed |
| `AddGoogleAIGeminiChatCompletion` via `IChatCompletionService` | Same but via `kernel.InvokePromptAsync` | Existing pattern in `GetSuggestionsAsync` | Either works; `InvokePromptAsync` is simpler for one-shot structured output |

**Deprecated/outdated:**
- `GeminiPromptExecutionSettings.FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()`: Not needed for structured output — this is for tool/function calling. Omit for pure JSON generation.

---

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | `TimeZoneInfo.FindSystemTimeZoneById("America/New_York")` works on Render (Linux) with .NET 10 | Architecture Patterns — Pitfall 3, ExpiresAt calculation | DST conversions would be wrong; expiry times off by 1 hour 2x/year |
| A2 | `TradeRecommendation` table does NOT exist in the production SQLite database (never migrated) | Architecture Patterns — Pitfall 2, Migration | If table exists, `CreateTable` migration will fail on startup |
| A3 | `kernel.InvokePromptAsync` accepts a string prompt (not a template file) in SK 1.79 | Code Examples — Gemini Prompt Invocation | Would need to use `KernelFunction`-based invocation instead |

**Verification for A1:** IANA timezone IDs are supported on .NET 6+ on Linux when `tzdata` is present in the Docker image. The backend Dockerfile uses `mcr.microsoft.com/dotnet/aspnet:10.0` which includes `tzdata`. [ASSUMED — verify `tzdata` is present in the aspnet:10.0 base image before trusting DST conversions in production]

**Verification for A2:** Confirmed via `StockrDbContextModelSnapshot.cs` — no `TradeRecommendations` entity present. Grep of snapshot returns no matches. [VERIFIED: Bash grep of snapshot]

---

## Open Questions

1. **Snake_case deserialization for signal engine response**
   - What we know: Python FastAPI returns `snake_case` JSON (`composite_score`, `macd_histogram`, `bb_upper`, etc.)
   - What's unclear: Whether to use `JsonNamingPolicy.SnakeCaseLower` globally (affects other HTTP responses) or per-call `JsonSerializerOptions`
   - Recommendation: Use per-call `JsonSerializerOptions` with `PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower` in `SignalServiceClient` only — do not change global settings.

2. **Gemini prompt: per-symbol or batch**
   - What we know: Processing each symbol independently (N calls) is slower but simpler to validate; a single batch prompt is faster but harder to map errors back to individual symbols
   - What's unclear: Gemini 2.5 Flash rate limits at the GOOGLE_AI_API_KEY tier level — could N sequential calls hit limits for a 10-symbol watchlist?
   - Recommendation: Sequential per-symbol calls for Phase 3. Rate limiting and batching are Phase 6 / optimization concerns.

3. **Status field value for new recommendations**
   - What we know: Phase 1 created the entity with a `Status` field; the allowed values were never explicitly documented
   - What's unclear: Whether Phase 5 (order execution) expects a specific Status transition workflow
   - Recommendation: Use `"Active"` as the initial Status for Gemini-generated recommendations. Phase 5 can change to `"Approved"` or `"Rejected"`. Document the value in a code comment.

---

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| .NET SDK 10.0 | EF Core migrations, dotnet test | Yes | 10.0.201 | — |
| xunit / dotnet test | Unit tests | Yes | 2.9.3 | — |
| Python auth service (port 8000) | Integration tests (live), `POST /signals/compute` | Not confirmed running | — | Mock `ISignalServiceClient` in tests |
| SQLite (stockr.db) | EF Core migrations | Yes (bundled) | Bundled with EF SQLite 9.0.0 | — |
| GOOGLE_AI_API_KEY | Gemini calls in production | Configured in Render | — | Tests mock at service level; not needed for unit tests |

**Missing dependencies with no fallback:**
- None that block development or testing.

**Missing dependencies with fallback:**
- Python signal service (port 8000): Live integration tests require it running. All unit and integration tests in `Stockr.Tests` mock `ISignalServiceClient` — Python service not required for the test suite.

---

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit 2.9.3 + Moq 4.20.72 |
| Config file | `backend/tests/Stockr.Tests/Stockr.Tests.csproj` |
| Quick run command | `cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests --filter "Category=Phase3" -v q` |
| Full suite command | `cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests -v q` |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| REC-01 | Action is exactly Buy/Hold/Sell; Strength is exactly Strong/Moderate/Weak | unit | `dotnet test --filter "RecommendationValidation"` | Wave 0 |
| REC-02 | Evidence field contains numeric value; retry once if generic | unit | `dotnet test --filter "EvidenceQualityCheck"` | Wave 0 |
| REC-03 | Reasoning field is non-empty single sentence | unit | `dotnet test --filter "RecommendationValidation"` | Wave 0 |
| REC-04 | RiskLevel is exactly Low/Medium/High | unit | `dotnet test --filter "RecommendationValidation"` | Wave 0 |
| REC-05a | ExpiresAt = GeneratedAt + 4h or market close, whichever sooner | unit | `dotnet test --filter "ExpiryCalculation"` | Wave 0 |
| REC-05b | GET /api/recommendations returns only non-expired records | integration (EF InMemory) | `dotnet test --filter "RecommendationRepositoryTests"` | Wave 0 |

### Test Descriptions

**REC-01, REC-03, REC-04 — Enum Validation Unit Tests**
(`backend/tests/Stockr.Tests/Recommendations/RecommendationValidationTests.cs`)

Test the `ValidateRecommendation(GeminiRecommendation rec)` static helper that checks all five fields against their allowed values. Cases:
- Valid recommendation with all allowed enum values → returns true
- Action = "BUY" (wrong case) → validation fails (enum is case-sensitive)
- Strength = "Very Strong" (not in set) → validation fails
- RiskLevel = null → validation fails
- Reasoning contains newline → validation fails

**REC-02 — Evidence Quality Unit Tests**
(`backend/tests/Stockr.Tests/Recommendations/EvidenceQualityTests.cs`)

Test `HasNumericEvidence(string evidence)` and the retry orchestration:
- "RSI at 34.2 suggests oversold conditions" → true (contains numeric)
- "The stock shows bearish signals" → false (no numeric)
- "" → false
- "Volume increased significantly" → false
- Retry path: mock Gemini to return generic evidence on first call, numeric on second; verify second result persisted and first attempt logged

**REC-05a — Expiry Calculation Unit Tests**
(`backend/tests/Stockr.Tests/Recommendations/ExpiryCalculationTests.cs`)

Edge cases for `GetExpiresAt(DateTime generatedAtUtc)`:
- Generated at 10 AM ET Monday → returns today 4 PM ET (before market close, sooner than +4h which would be 2 PM ET — wait, 2 PM IS sooner; use 2 PM)
- Generated at 1 PM ET Monday → +4h = 5 PM ET, market close = 4 PM ET → returns 4 PM ET
- Generated at 4:30 PM ET Monday (after market close) → returns +4h (8:30 PM ET)
- Generated at noon Saturday → no market close, returns +4h
- Generated at 11:59 AM ET Monday (DST transition day) → still correct due to IANA TZ

**REC-05b — Repository Integration Tests**
(`backend/tests/Stockr.Tests/Recommendations/RecommendationRepositoryTests.cs`)

Using `Microsoft.EntityFrameworkCore.InMemory`:
- Insert 3 recommendations: 2 with ExpiresAt in future, 1 expired → `GetActiveAsync` returns 2
- Insert recommendation with ExpiresAt = exactly `DateTime.UtcNow` → not returned (strict `>`)
- `GetActiveAsync` orders by CompositeScore descending

**Full Pipeline Smoke Test (Integration)**
(`backend/tests/Stockr.Tests/Recommendations/RecommendationServiceTests.cs`)

Mock `ISignalServiceClient` to return a fixed `SignalResponse` with one `"ok"` symbol and one `"insufficient_data"` symbol. Mock `IRecommendationRepository`. Instantiate `RecommendationService` with real Gemini call disabled (use mock kernel or mock service). Verify:
- Repository `AddAsync` called once (the "ok" symbol only)
- Persisted record has all five required fields populated
- `insufficient_data` symbol is not passed to Gemini

### Sampling Rate
- **Per task commit:** `cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests -v q`
- **Per wave merge:** Same (single test project, full suite runs in < 15 seconds)
- **Phase gate:** Full suite green before `/gsd-verify-work`

### Wave 0 Gaps
- [ ] `backend/tests/Stockr.Tests/Recommendations/RecommendationValidationTests.cs` — covers REC-01, REC-03, REC-04
- [ ] `backend/tests/Stockr.Tests/Recommendations/EvidenceQualityTests.cs` — covers REC-02
- [ ] `backend/tests/Stockr.Tests/Recommendations/ExpiryCalculationTests.cs` — covers REC-05a
- [ ] `backend/tests/Stockr.Tests/Recommendations/RecommendationRepositoryTests.cs` — covers REC-05b
- [ ] `backend/tests/Stockr.Tests/Recommendations/RecommendationServiceTests.cs` — integration smoke test

No new test packages needed — xUnit, Moq, and EF InMemory are already in `Stockr.Tests.csproj`.

---

## Security Domain

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | yes | JWT Bearer already enforced; `[Authorize]` on both endpoints |
| V3 Session Management | no | Stateless REST; no session state |
| V4 Access Control | yes | UserId from `ICurrentUserService.GetUserId()` — user can only read/trigger their own recommendations |
| V5 Input Validation | yes | Symbol list passed to signal engine: validate uppercase A-Z, 1-10 chars (existing pattern from `WatchlistController`); cap at 50 symbols (Python engine already enforces but .NET should pre-validate) |
| V6 Cryptography | no | No new secrets; re-uses existing `GOOGLE_AI_API_KEY` |

### Known Threat Patterns

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Prompt injection via symbol name | Tampering | Symbol format validated before inclusion in Gemini prompt (`^[A-Z]{1,10}$`); symbols never interpolated as freeform text |
| AI-generated advice used for autonomous trading | Repudiation | Phase 3 only persists — Phase 5 order execution requires explicit user approval; enforced by architecture |
| Cross-user recommendation read | Information Disclosure | All DB queries filter by `UserId` from JWT claim; never accept UserId from request body |
| Signal engine DoS via large symbol list | Denial of Service | Validate `symbols.Count <= 50` before calling signal engine; return 400 if exceeded |

---

## Sources

### Primary (HIGH confidence)
- `backend/src/Stockr.Infrastructure/Agent/TradingAgentService.cs` — Semantic Kernel BuildKernel pattern, pragma suppression, model ID, API key config
- `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs` — entity registration pattern, existing DbSets
- `backend/src/Stockr.Infrastructure/DependencyInjection.cs` — `AddHttpClient<>()` registration pattern
- `backend/src/Stockr.Infrastructure/Persistence/WatchlistRepository.cs` — EF Core LINQ query pattern
- `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodMcpClient.cs` — HttpClient abstraction pattern with config BaseAddress
- `auth_service/main.py` lines 66-99 — Python signal response models (IndicatorData, SymbolSignal, SignalResponse), snake_case field names
- `auth_service/main.py` lines 256-277 — `POST /signals/compute` endpoint contract and validation rules
- `backend/tests/Stockr.Tests/Stockr.Tests.csproj` — xUnit 2.9.3, Moq 4.20.72, EF InMemory 9.0.0
- `backend/tests/Stockr.Tests/Application/WatchlistTests.cs` — Mock<IRepository> test pattern
- `backend/tests/Stockr.Tests/Infrastructure/FinnhubStockPriceServiceTests.cs` — Moq.Protected HttpMessageHandler pattern
- `backend/src/Stockr.Infrastructure/Migrations/20261008232756_AddWatchlistItems.cs` — CreateTable migration pattern
- `backend/src/Stockr.Infrastructure/Migrations/StockrDbContextModelSnapshot.cs` — confirmed no TradeRecommendations table

### Secondary (MEDIUM confidence)
- `backend/src/Stockr.Infrastructure/Stockr.Infrastructure.csproj` — confirmed SK 1.79.0 and 1.79.0-alpha versions
- `.planning/phases/03-recommendation-reasoning/03-CONTEXT.md` — all locked decisions

### Tertiary (LOW confidence / Assumed)
- `TimeZoneInfo.FindSystemTimeZoneById("America/New_York")` works on the `mcr.microsoft.com/dotnet/aspnet:10.0` Docker image (requires `tzdata` in base image) — [ASSUMED; verify before production deployment]
- `kernel.InvokePromptAsync(string prompt, ...)` signature is valid in SK 1.79 — [ASSUMED from SK API patterns; verify against SK 1.79 release notes if issues arise]

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — all packages already in csproj, versions confirmed
- Architecture: HIGH — patterns directly derived from existing codebase files
- Pitfalls: HIGH for items 1, 2, 5, 6 (verified in code); MEDIUM for 3, 4 (assumed from known .NET/Gemini behavior)
- Validation Architecture: HIGH — xUnit/Moq/EF InMemory all confirmed present; test cases directly map to success criteria

**Research date:** 2026-11-23
**Valid until:** 2027-01-23 (stable stack; SK 1.79 may update but breaking changes are unlikely within 60 days given alpha tag already on Google connector)
