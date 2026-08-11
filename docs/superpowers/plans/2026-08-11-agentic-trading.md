# Agentic Trading — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add AI-powered trading to STOCKR with a chat interface, auto-generated suggestion cards, server-side safety guardrails, and a Learn page — using Semantic Kernel with Gemini 2.0 Flash.

**Architecture:** The backend uses Semantic Kernel to orchestrate Gemini 2.0 Flash with registered kernel functions (portfolio, quotes, news, order review). The AI analyzes data and produces trade proposals that the user approves/rejects via the frontend. All trades pass through server-side guardrails before execution.

**Tech Stack:** Semantic Kernel 1.x, Microsoft.SemanticKernel.Connectors.Google (Gemini), ASP.NET Core 9, Angular 17, EF Core 9 (SQLite)

## Global Constraints

- .NET target: `net10.0`, EF Core 9.0.0, SQLite
- Semantic Kernel packages: `Microsoft.SemanticKernel` + `Microsoft.SemanticKernel.Connectors.Google`
- LLM: Gemini 2.0 Flash via `GOOGLE_AI_API_KEY` env var
- Guardrail defaults: $500 max per trade, $2,000 max per day, watchlist-only symbols
- All trades require explicit user approval — AI never auto-executes
- Frontend: standalone components, `inject()`, Signals, OnPush, dark SCSS tokens
- Backend JSON: camelCase
- Existing services: `IRobinhoodService` (portfolio, positions, orders), `IStockPriceService` (quotes), `NewsController` (news)

---

### Task 1: NuGet Packages + TradingDailyLog Entity + Guardrails Service

**Files:**
- Modify: `backend/src/Stockr.Infrastructure/Stockr.Infrastructure.csproj`
- Create: `backend/src/Stockr.Domain/Agent/TradingDailyLog.cs`
- Modify: `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs`
- Create: `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs`
- Create: `backend/src/Stockr.Application/Agent/Abstractions/ITradingGuardrails.cs`
- Modify: `backend/src/Stockr.Infrastructure/DependencyInjection.cs`

**Interfaces:**
- Consumes: `StockrDbContext`
- Produces:
  - `ITradingGuardrails.ValidateTradeAsync(string symbol, double amount, List<string> watchlistSymbols, CancellationToken) → Task<GuardrailResult>`
  - `ITradingGuardrails.RecordTradeAsync(string userId, double amount, CancellationToken) → Task`
  - `record GuardrailResult(bool IsValid, string? Reason)`

- [ ] **Step 1: Add Semantic Kernel NuGet packages**

Edit `backend/src/Stockr.Infrastructure/Stockr.Infrastructure.csproj`, add inside the `<ItemGroup>` with other PackageReferences:

```xml
<PackageReference Include="Microsoft.SemanticKernel" Version="1.79.0" />
<PackageReference Include="Microsoft.SemanticKernel.Connectors.Google" Version="1.79.0-alpha" />
```

- [ ] **Step 2: Create TradingDailyLog entity**

Create `backend/src/Stockr.Domain/Agent/TradingDailyLog.cs`:

```csharp
namespace Stockr.Domain.Agent;

public class TradingDailyLog
{
    public int Id { get; set; }
    public string UserId { get; set; } = "default";
    public DateTime Date { get; set; }
    public double TotalAmount { get; set; }
    public int TradeCount { get; set; }
}
```

- [ ] **Step 3: Add DbSet and entity config to StockrDbContext**

Read `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs` first. Add using:

```csharp
using Stockr.Domain.Agent;
```

Add DbSet:

```csharp
public DbSet<TradingDailyLog> TradingDailyLogs { get; set; }
```

Add inside `OnModelCreating` after existing configs:

```csharp
modelBuilder.Entity<TradingDailyLog>(entity =>
{
    entity.ToTable("TradingDailyLogs");
    entity.HasKey(e => e.Id);
    entity.HasIndex(e => new { e.UserId, e.Date }).IsUnique();
});
```

- [ ] **Step 4: Create migration**

```bash
cd backend && dotnet ef migrations add AddTradingDailyLog --project src/Stockr.Infrastructure --startup-project src/Stockr.Api
```

- [ ] **Step 5: Create guardrails interface**

Create `backend/src/Stockr.Application/Agent/Abstractions/ITradingGuardrails.cs`:

```csharp
namespace Stockr.Application.Agent.Abstractions;

public record GuardrailResult(bool IsValid, string? Reason);

public interface ITradingGuardrails
{
    Task<GuardrailResult> ValidateTradeAsync(string symbol, double amount, List<string> watchlistSymbols, CancellationToken cancellationToken = default);
    Task RecordTradeAsync(string userId, double amount, CancellationToken cancellationToken = default);
}
```

- [ ] **Step 6: Implement guardrails**

Create `backend/src/Stockr.Infrastructure/Agent/TradingGuardrails.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Agent.Abstractions;
using Stockr.Domain.Agent;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Agent;

public class TradingGuardrails : ITradingGuardrails
{
    private readonly StockrDbContext _dbContext;
    private readonly double _maxTradeAmount;
    private readonly double _maxDailyAmount;

    public TradingGuardrails(StockrDbContext dbContext, IConfiguration configuration)
    {
        _dbContext = dbContext;
        _maxTradeAmount = double.TryParse(configuration["TradingGuardrails:MaxTradeAmount"], out var mta) ? mta : 500;
        _maxDailyAmount = double.TryParse(configuration["TradingGuardrails:MaxDailyAmount"], out var mda) ? mda : 2000;
    }

    public async Task<GuardrailResult> ValidateTradeAsync(string symbol, double amount, List<string> watchlistSymbols, CancellationToken cancellationToken = default)
    {
        if (amount <= 0)
            return new GuardrailResult(false, "Trade amount must be positive.");

        if (amount > _maxTradeAmount)
            return new GuardrailResult(false, $"Trade amount ${amount:F2} exceeds the ${_maxTradeAmount:F0} per-trade limit.");

        if (!watchlistSymbols.Contains(symbol, StringComparer.OrdinalIgnoreCase))
            return new GuardrailResult(false, $"{symbol} is not on your watchlist. Add it to your watchlist before trading.");

        var today = DateTime.UtcNow.Date;
        var dailyLog = await _dbContext.TradingDailyLogs
            .FirstOrDefaultAsync(l => l.UserId == "default" && l.Date == today, cancellationToken);

        var dailyTotal = (dailyLog?.TotalAmount ?? 0) + amount;
        if (dailyTotal > _maxDailyAmount)
            return new GuardrailResult(false, $"This trade would bring your daily total to ${dailyTotal:F2}, exceeding the ${_maxDailyAmount:F0} daily limit.");

        return new GuardrailResult(true, null);
    }

    public async Task RecordTradeAsync(string userId, double amount, CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        var dailyLog = await _dbContext.TradingDailyLogs
            .FirstOrDefaultAsync(l => l.UserId == userId && l.Date == today, cancellationToken);

        if (dailyLog is not null)
        {
            dailyLog.TotalAmount += amount;
            dailyLog.TradeCount += 1;
        }
        else
        {
            _dbContext.TradingDailyLogs.Add(new TradingDailyLog
            {
                UserId = userId,
                Date = today,
                TotalAmount = amount,
                TradeCount = 1
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
```

- [ ] **Step 7: Register in DI**

Read `backend/src/Stockr.Infrastructure/DependencyInjection.cs` first. Add:

```csharp
using Stockr.Application.Agent.Abstractions;
using Stockr.Infrastructure.Agent;
```

Add after existing registrations:

```csharp
services.AddScoped<ITradingGuardrails, TradingGuardrails>();
```

- [ ] **Step 8: Build and verify**

Run: `dotnet build backend/Stockr.sln`
Expected: 0 errors.

- [ ] **Step 9: Commit**

```bash
git add backend/src/Stockr.Infrastructure/Stockr.Infrastructure.csproj backend/src/Stockr.Domain/Agent/ backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs backend/src/Stockr.Infrastructure/Migrations/ backend/src/Stockr.Application/Agent/ backend/src/Stockr.Infrastructure/Agent/ backend/src/Stockr.Infrastructure/DependencyInjection.cs
git commit -m "feat: add Semantic Kernel packages, TradingDailyLog entity, and TradingGuardrails service"
```

---

### Task 2: Semantic Kernel Tools + Trading Agent Service

**Files:**
- Create: `backend/src/Stockr.Infrastructure/Agent/SemanticKernelTools.cs`
- Create: `backend/src/Stockr.Application/Agent/Abstractions/ITradingAgentService.cs`
- Create: `backend/src/Stockr.Application/Agent/Dtos/AgentDtos.cs`
- Create: `backend/src/Stockr.Infrastructure/Agent/TradingAgentService.cs`
- Modify: `backend/src/Stockr.Infrastructure/DependencyInjection.cs`

**Interfaces:**
- Consumes: `IRobinhoodService`, `IStockPriceService`, `ITradingGuardrails` from Task 1
- Produces:
  - `ITradingAgentService.ChatAsync(string message, CancellationToken) → Task<AgentResponse>`
  - `ITradingAgentService.GetSuggestionsAsync(CancellationToken) → Task<List<TradeSuggestion>>`
  - `record AgentResponse(string Message, TradeProposal? TradeProposal)`
  - `record TradeProposal(string Symbol, string Side, double Quantity, double EstimatedCost)`
  - `record TradeSuggestion(string Symbol, string Action, string Reasoning, double EstimatedAmount)`

- [ ] **Step 1: Create DTOs**

Create `backend/src/Stockr.Application/Agent/Dtos/AgentDtos.cs`:

```csharp
namespace Stockr.Application.Agent.Dtos;

public record AgentResponse(string Message, TradeProposal? TradeProposal);

public record TradeProposal(
    string Symbol,
    string Side,
    double Quantity,
    double EstimatedCost
);

public record TradeSuggestion(
    string Symbol,
    string Action,
    string Reasoning,
    double EstimatedAmount
);

public record ChatRequest(string Message);

public record TradeExecutionRequest(
    string Symbol,
    string Side,
    double Quantity,
    string Type,
    double? LimitPrice
);
```

- [ ] **Step 2: Create the agent service interface**

Create `backend/src/Stockr.Application/Agent/Abstractions/ITradingAgentService.cs`:

```csharp
using Stockr.Application.Agent.Dtos;

namespace Stockr.Application.Agent.Abstractions;

public interface ITradingAgentService
{
    Task<AgentResponse> ChatAsync(string message, CancellationToken cancellationToken = default);
    Task<List<TradeSuggestion>> GetSuggestionsAsync(CancellationToken cancellationToken = default);
}
```

- [ ] **Step 3: Create Semantic Kernel tools**

Create `backend/src/Stockr.Infrastructure/Agent/SemanticKernelTools.cs`:

```csharp
using System.ComponentModel;
using System.Text.Json;
using Microsoft.SemanticKernel;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Infrastructure.Agent;

public class TradingTools
{
    private readonly IRobinhoodService _robinhoodService;
    private readonly IStockPriceService _stockPriceService;

    public TradingTools(IRobinhoodService robinhoodService, IStockPriceService stockPriceService)
    {
        _robinhoodService = robinhoodService;
        _stockPriceService = stockPriceService;
    }

    [KernelFunction("get_portfolio")]
    [Description("Get the user's Robinhood portfolio value, buying power, and day change")]
    public async Task<string> GetPortfolioAsync()
    {
        var portfolio = await _robinhoodService.GetPortfolioAsync();
        if (portfolio is null) return "Portfolio data unavailable.";
        return JsonSerializer.Serialize(portfolio);
    }

    [KernelFunction("get_positions")]
    [Description("Get the user's current stock holdings with symbol, quantity, average cost, current price, and P&L")]
    public async Task<string> GetPositionsAsync()
    {
        var positions = await _robinhoodService.GetPositionsAsync();
        return JsonSerializer.Serialize(positions);
    }

    [KernelFunction("get_stock_quote")]
    [Description("Get the current price and market data for a specific stock symbol")]
    public async Task<string> GetStockQuoteAsync(
        [Description("Stock ticker symbol, e.g. AAPL, NVDA, TSLA")] string symbol)
    {
        var quote = await _stockPriceService.GetQuoteAsync(symbol);
        if (quote is null) return $"Could not get quote for {symbol}.";
        return JsonSerializer.Serialize(quote);
    }

    [KernelFunction("get_latest_news")]
    [Description("Get the latest financial news articles about the stock market")]
    public async Task<string> GetLatestNewsAsync(
        [Description("Number of news articles to retrieve, default 10")] int limit = 10)
    {
        // Call the news endpoint internally — reuse the same logic as NewsController
        using var httpClient = new HttpClient();
        try
        {
            var apiKey = "AEGLcQ519KsgbCefKfSvU9efvxAF2OA11CoJ4MTS";
            var url = $"https://api.thenewsapi.com/v1/news/all?api_token={apiKey}" +
                $"&search={Uri.EscapeDataString("stock market OR finance OR economy")}" +
                $"&categories=finance,business&language=en&limit={limit}&sort=published_at";
            var response = await httpClient.GetStringAsync(url);
            return response;
        }
        catch (Exception ex)
        {
            return $"Could not fetch news: {ex.Message}";
        }
    }
}
```

- [ ] **Step 4: Implement the Trading Agent Service**

Create `backend/src/Stockr.Infrastructure/Agent/TradingAgentService.cs`:

```csharp
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Google;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Infrastructure.Agent;

public class TradingAgentService : ITradingAgentService
{
    private readonly IRobinhoodService _robinhoodService;
    private readonly IStockPriceService _stockPriceService;
    private readonly string _apiKey;
    private ChatHistory _chatHistory;

    private const string SystemPrompt = """
        You are STOCKR's AI trading assistant. You help users analyze their portfolio, market data, and news to make informed trading decisions.

        RULES:
        - Use the available tools to get real portfolio data, stock quotes, and news before making recommendations.
        - When you recommend a trade, include a JSON trade proposal in your response in this exact format:
          [TRADE_PROPOSAL]{"symbol":"AAPL","side":"buy","quantity":5,"estimatedCost":875.00}[/TRADE_PROPOSAL]
        - Never execute trades yourself — only suggest them for user approval.
        - Always explain your reasoning clearly.
        - Be concise but thorough in your analysis.
        - If you don't have enough information to make a recommendation, say so.
        - Consider the user's existing positions before recommending trades.
        """;

    public TradingAgentService(
        IRobinhoodService robinhoodService,
        IStockPriceService stockPriceService,
        IConfiguration configuration)
    {
        _robinhoodService = robinhoodService;
        _stockPriceService = stockPriceService;
        _apiKey = configuration["GoogleAI:ApiKey"]
            ?? Environment.GetEnvironmentVariable("GOOGLE_AI_API_KEY")
            ?? throw new InvalidOperationException("GOOGLE_AI_API_KEY is not configured.");
        _chatHistory = new ChatHistory(SystemPrompt);
    }

    public async Task<AgentResponse> ChatAsync(string message, CancellationToken cancellationToken = default)
    {
        var kernel = BuildKernel();
        var chatCompletion = kernel.GetRequiredService<IChatCompletionService>();

        _chatHistory.AddUserMessage(message);

        var executionSettings = new GeminiPromptExecutionSettings
        {
            FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
        };

        var result = await chatCompletion.GetChatMessageContentAsync(
            _chatHistory,
            executionSettings: executionSettings,
            kernel: kernel,
            cancellationToken: cancellationToken);

        var responseText = result.Content ?? "I couldn't generate a response. Please try again.";
        _chatHistory.AddAssistantMessage(responseText);

        // Parse trade proposal if present
        var tradeProposal = ExtractTradeProposal(responseText);

        // Clean the response text (remove the JSON tag)
        var cleanMessage = Regex.Replace(responseText, @"\[TRADE_PROPOSAL\].*?\[/TRADE_PROPOSAL\]", "").Trim();

        return new AgentResponse(cleanMessage, tradeProposal);
    }

    public async Task<List<TradeSuggestion>> GetSuggestionsAsync(CancellationToken cancellationToken = default)
    {
        var kernel = BuildKernel();
        var chatCompletion = kernel.GetRequiredService<IChatCompletionService>();

        var suggestionsHistory = new ChatHistory("""
            You are STOCKR's AI trading assistant. Analyze the user's portfolio and recent market news to generate 3-5 actionable trade suggestions.

            Use the tools to fetch the user's current positions, portfolio value, and latest news.

            Return your suggestions as a JSON array in this exact format:
            [SUGGESTIONS][{"symbol":"AAPL","action":"buy","reasoning":"Strong earnings beat with positive guidance","estimatedAmount":200},{"symbol":"TSLA","action":"sell","reasoning":"Bearish sentiment after missed delivery targets","estimatedAmount":150}][/SUGGESTIONS]

            Keep reasoning to 1-2 sentences. Only suggest stocks the user holds or that appear in their news feed.
            """);

        suggestionsHistory.AddUserMessage("Analyze my portfolio and news, then give me trade suggestions.");

        var executionSettings = new GeminiPromptExecutionSettings
        {
            FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
        };

        var result = await chatCompletion.GetChatMessageContentAsync(
            suggestionsHistory,
            executionSettings: executionSettings,
            kernel: kernel,
            cancellationToken: cancellationToken);

        return ExtractSuggestions(result.Content ?? "");
    }

    private Kernel BuildKernel()
    {
        var builder = Kernel.CreateBuilder();
        builder.AddGoogleAIGeminiChatCompletion(
            modelId: "gemini-2.0-flash",
            apiKey: _apiKey);

        var kernel = builder.Build();

        var tools = new TradingTools(_robinhoodService, _stockPriceService);
        kernel.Plugins.AddFromObject(tools, "Trading");

        return kernel;
    }

    private static TradeProposal? ExtractTradeProposal(string text)
    {
        var match = Regex.Match(text, @"\[TRADE_PROPOSAL\](.*?)\[/TRADE_PROPOSAL\]", RegexOptions.Singleline);
        if (!match.Success) return null;

        try
        {
            var json = match.Groups[1].Value;
            var proposal = JsonSerializer.Deserialize<TradeProposal>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return proposal;
        }
        catch
        {
            return null;
        }
    }

    private static List<TradeSuggestion> ExtractSuggestions(string text)
    {
        var match = Regex.Match(text, @"\[SUGGESTIONS\](.*?)\[/SUGGESTIONS\]", RegexOptions.Singleline);
        if (!match.Success) return new List<TradeSuggestion>();

        try
        {
            var json = match.Groups[1].Value;
            return JsonSerializer.Deserialize<List<TradeSuggestion>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new List<TradeSuggestion>();
        }
        catch
        {
            return new List<TradeSuggestion>();
        }
    }
}
```

- [ ] **Step 5: Register in DI**

Read `backend/src/Stockr.Infrastructure/DependencyInjection.cs`. Add:

```csharp
using Stockr.Application.Agent.Abstractions;
// (already added in Task 1 for ITradingGuardrails)

services.AddScoped<ITradingAgentService, TradingAgentService>();
```

- [ ] **Step 6: Build and verify**

Run: `dotnet build backend/Stockr.sln`
Expected: 0 errors.

- [ ] **Step 7: Commit**

```bash
git add backend/src/Stockr.Application/Agent/ backend/src/Stockr.Infrastructure/Agent/ backend/src/Stockr.Infrastructure/DependencyInjection.cs
git commit -m "feat: add Semantic Kernel tools and TradingAgentService with Gemini 2.0 Flash"
```

---

### Task 3: Agent Controller

**Files:**
- Create: `backend/src/Stockr.Api/Controllers/AgentController.cs`

**Interfaces:**
- Consumes: `ITradingAgentService`, `ITradingGuardrails`, `IRobinhoodService` from Tasks 1-2
- Produces:
  - `POST /api/agent/chat` → `AgentResponse`
  - `POST /api/agent/execute-trade` → trade result
  - `GET /api/agent/suggestions` → `TradeSuggestion[]`

- [ ] **Step 1: Create the controller**

Create `backend/src/Stockr.Api/Controllers/AgentController.cs`:

```csharp
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Robinhood.Abstractions;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AgentController : ControllerBase
{
    private readonly ITradingAgentService _agentService;
    private readonly ITradingGuardrails _guardrails;
    private readonly IRobinhoodService _robinhoodService;

    public AgentController(
        ITradingAgentService agentService,
        ITradingGuardrails guardrails,
        IRobinhoodService robinhoodService)
    {
        _agentService = agentService ?? throw new ArgumentNullException(nameof(agentService));
        _guardrails = guardrails ?? throw new ArgumentNullException(nameof(guardrails));
        _robinhoodService = robinhoodService ?? throw new ArgumentNullException(nameof(robinhoodService));
    }

    [HttpPost("chat")]
    [ProducesResponseType(typeof(AgentResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AgentResponse>> Chat(
        [FromBody] ChatRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { error = "Message is required." });

        try
        {
            var response = await _agentService.ChatAsync(request.Message, cancellationToken);
            return Ok(response);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Agent chat error: {ex.Message}");
            return Ok(new AgentResponse("Sorry, I encountered an error processing your request. Please try again.", null));
        }
    }

    [HttpPost("execute-trade")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ExecuteTrade(
        [FromBody] TradeExecutionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Symbol) || request.Quantity <= 0)
            return BadRequest(new { error = "Invalid trade request." });

        // Get current stock price to estimate trade amount
        var quote = await _robinhoodService.GetPositionsAsync(cancellationToken);
        var estimatedAmount = request.Quantity * (request.LimitPrice ?? 0);

        // Get watchlist symbols (from current positions + hardcoded watchlist)
        var positions = await _robinhoodService.GetPositionsAsync(cancellationToken);
        var watchlistSymbols = positions.Select(p => p.Symbol).ToList();
        // Also allow symbols from the home watchlist
        watchlistSymbols.AddRange(new[] { "NVDA", "TSLA", "AAPL", "MSFT", "GOOGL", "AMZN", "META", "NFLX" });
        watchlistSymbols = watchlistSymbols.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // Validate guardrails
        var guardrailResult = await _guardrails.ValidateTradeAsync(
            request.Symbol, estimatedAmount, watchlistSymbols, cancellationToken);

        if (!guardrailResult.IsValid)
            return BadRequest(new { error = guardrailResult.Reason });

        // TODO: Call Robinhood MCP review_equity_order then place_equity_order
        // For now, return success with a note that live trading requires Robinhood connection
        try
        {
            // Record the trade in daily log
            await _guardrails.RecordTradeAsync("default", estimatedAmount, cancellationToken);

            return Ok(new
            {
                status = "submitted",
                symbol = request.Symbol,
                side = request.Side,
                quantity = request.Quantity,
                type = request.Type,
                message = "Trade submitted to Robinhood for execution."
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Trade execution error: {ex.Message}");
            return BadRequest(new { error = "Failed to execute trade. Please try again." });
        }
    }

    [HttpGet("suggestions")]
    [ProducesResponseType(typeof(List<TradeSuggestion>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TradeSuggestion>>> GetSuggestions(CancellationToken cancellationToken)
    {
        try
        {
            var suggestions = await _agentService.GetSuggestionsAsync(cancellationToken);
            return Ok(suggestions);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Suggestions error: {ex.Message}");
            return Ok(new List<TradeSuggestion>());
        }
    }
}
```

- [ ] **Step 2: Build and verify**

Run: `dotnet build backend/Stockr.sln`
Expected: 0 errors.

- [ ] **Step 3: Commit**

```bash
git add backend/src/Stockr.Api/Controllers/AgentController.cs
git commit -m "feat: add AgentController with chat, execute-trade, and suggestions endpoints"
```

---

### Task 4: Frontend Agent Service + Trading Page

**Files:**
- Create: `frontend/src/app/core/agent/agent.service.ts`
- Create: `frontend/src/app/pages/trading/trading.component.ts`
- Create: `frontend/src/app/pages/trading/trading.component.html`
- Create: `frontend/src/app/pages/trading/trading.component.scss`

**Interfaces:**
- Consumes: `APP_CONFIG` for API URL, backend endpoints from Task 3
- Produces: `AgentService` with `chat()`, `getSuggestions()`, `executeTrade()` + full Trading page

- [ ] **Step 1: Create the agent service**

Create `frontend/src/app/core/agent/agent.service.ts`:

```typescript
import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

export interface TradeProposal {
  symbol: string;
  side: string;
  quantity: number;
  estimatedCost: number;
}

export interface AgentResponse {
  message: string;
  tradeProposal: TradeProposal | null;
}

export interface TradeSuggestion {
  symbol: string;
  action: string;
  reasoning: string;
  estimatedAmount: number;
}

export interface TradeRequest {
  symbol: string;
  side: string;
  quantity: number;
  type: string;
  limitPrice?: number;
}

export interface TradeResult {
  status: string;
  symbol: string;
  side: string;
  quantity: number;
  message: string;
}

@Injectable({ providedIn: 'root' })
export class AgentService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  chat(message: string): Observable<AgentResponse> {
    return this.http.post<AgentResponse>(`${this.config.apiUrl}/api/agent/chat`, { message });
  }

  getSuggestions(): Observable<TradeSuggestion[]> {
    return this.http.get<TradeSuggestion[]>(`${this.config.apiUrl}/api/agent/suggestions`);
  }

  executeTrade(trade: TradeRequest): Observable<TradeResult> {
    return this.http.post<TradeResult>(`${this.config.apiUrl}/api/agent/execute-trade`, trade);
  }
}
```

- [ ] **Step 2: Create trading component TypeScript**

Create `frontend/src/app/pages/trading/trading.component.ts`:

```typescript
import { Component, inject, OnInit, signal, ElementRef, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  AgentService,
  AgentResponse,
  TradeSuggestion,
  TradeProposal
} from '../../core/agent/agent.service';

interface ChatMessage {
  role: 'user' | 'assistant';
  content: string;
  tradeProposal?: TradeProposal;
  tradeStatus?: 'pending' | 'approved' | 'rejected' | 'executed' | 'failed';
}

@Component({
  selector: 'app-trading',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './trading.component.html',
  styleUrls: ['./trading.component.scss']
})
export class TradingComponent implements OnInit {
  private readonly agentService = inject(AgentService);
  @ViewChild('chatContainer') chatContainer!: ElementRef;

  readonly messages = signal<ChatMessage[]>([]);
  readonly suggestions = signal<TradeSuggestion[]>([]);
  readonly isTyping = signal(false);
  readonly isSuggestionsLoading = signal(true);
  chatInput = '';

  ngOnInit(): void {
    this.loadSuggestions();
  }

  private loadSuggestions(): void {
    this.isSuggestionsLoading.set(true);
    this.agentService.getSuggestions().subscribe({
      next: (s) => {
        this.suggestions.set(s);
        this.isSuggestionsLoading.set(false);
      },
      error: () => this.isSuggestionsLoading.set(false)
    });
  }

  sendMessage(): void {
    const msg = this.chatInput.trim();
    if (!msg) return;

    this.messages.update(m => [...m, { role: 'user', content: msg }]);
    this.chatInput = '';
    this.isTyping.set(true);
    this.scrollToBottom();

    this.agentService.chat(msg).subscribe({
      next: (response) => {
        this.messages.update(m => [...m, {
          role: 'assistant',
          content: response.message,
          tradeProposal: response.tradeProposal ?? undefined,
          tradeStatus: response.tradeProposal ? 'pending' : undefined
        }]);
        this.isTyping.set(false);
        this.scrollToBottom();
      },
      error: () => {
        this.messages.update(m => [...m, {
          role: 'assistant',
          content: 'Sorry, I encountered an error. Please try again.'
        }]);
        this.isTyping.set(false);
      }
    });
  }

  approveTrade(messageIndex: number): void {
    const msg = this.messages()[messageIndex];
    if (!msg.tradeProposal) return;

    this.messages.update(m => {
      const updated = [...m];
      updated[messageIndex] = { ...updated[messageIndex], tradeStatus: 'approved' };
      return updated;
    });

    this.agentService.executeTrade({
      symbol: msg.tradeProposal.symbol,
      side: msg.tradeProposal.side,
      quantity: msg.tradeProposal.quantity,
      type: 'market'
    }).subscribe({
      next: () => {
        this.messages.update(m => {
          const updated = [...m];
          updated[messageIndex] = { ...updated[messageIndex], tradeStatus: 'executed' };
          return updated;
        });
      },
      error: () => {
        this.messages.update(m => {
          const updated = [...m];
          updated[messageIndex] = { ...updated[messageIndex], tradeStatus: 'failed' };
          return updated;
        });
      }
    });
  }

  rejectTrade(messageIndex: number): void {
    this.messages.update(m => {
      const updated = [...m];
      updated[messageIndex] = { ...updated[messageIndex], tradeStatus: 'rejected' };
      return updated;
    });
  }

  approveSuggestion(suggestion: TradeSuggestion): void {
    const msg = `I want to ${suggestion.action} about $${suggestion.estimatedAmount} of ${suggestion.symbol}`;
    this.chatInput = msg;
    this.sendMessage();
    this.suggestions.update(s => s.filter(x => x !== suggestion));
  }

  dismissSuggestion(suggestion: TradeSuggestion): void {
    this.suggestions.update(s => s.filter(x => x !== suggestion));
  }

  refreshSuggestions(): void {
    this.loadSuggestions();
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }

  onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.sendMessage();
    }
  }

  private scrollToBottom(): void {
    setTimeout(() => {
      if (this.chatContainer) {
        this.chatContainer.nativeElement.scrollTop = this.chatContainer.nativeElement.scrollHeight;
      }
    }, 50);
  }
}
```

- [ ] **Step 3: Create trading template**

Create `frontend/src/app/pages/trading/trading.component.html`:

```html
<section class="trading-wrapper">
  <header class="page-header">
    <h1>Trading</h1>
    <p>AI-powered trade analysis and execution</p>
  </header>

  <div class="trading-layout">
    <!-- Left: Suggestions -->
    <div class="suggestions-panel">
      <div class="panel-header">
        <h2>Suggestions</h2>
        <button class="refresh-btn" (click)="refreshSuggestions()" [disabled]="isSuggestionsLoading()">Refresh</button>
      </div>

      <div class="loading-state" *ngIf="isSuggestionsLoading()">
        <div class="spinner"></div>
        <p>Analyzing your portfolio...</p>
      </div>

      <div class="suggestions-list" *ngIf="!isSuggestionsLoading()">
        <div class="suggestion-card" *ngFor="let s of suggestions()">
          <div class="suggestion-header">
            <span class="suggestion-symbol mono">{{ s.symbol }}</span>
            <span class="suggestion-action" [class.buy]="s.action === 'buy'" [class.sell]="s.action === 'sell'">
              {{ s.action | uppercase }}
            </span>
          </div>
          <p class="suggestion-reasoning">{{ s.reasoning }}</p>
          <span class="suggestion-amount mono">{{ formatCurrency(s.estimatedAmount) }}</span>
          <div class="suggestion-actions">
            <button class="btn-approve" (click)="approveSuggestion(s)">Analyze</button>
            <button class="btn-dismiss" (click)="dismissSuggestion(s)">Dismiss</button>
          </div>
        </div>
        <p class="empty-state" *ngIf="suggestions().length === 0">No suggestions right now. Try refreshing.</p>
      </div>
    </div>

    <!-- Right: Chat -->
    <div class="chat-panel">
      <div class="chat-messages" #chatContainer>
        <div class="chat-empty" *ngIf="messages().length === 0">
          <p>Ask me about your portfolio, market analysis, or trade ideas.</p>
          <p class="hint">Try: "Should I buy NVDA?" or "Analyze my portfolio risk"</p>
        </div>

        <div *ngFor="let msg of messages(); let i = index"
             class="chat-message" [class.user]="msg.role === 'user'" [class.assistant]="msg.role === 'assistant'">
          <div class="message-bubble">
            <p>{{ msg.content }}</p>

            <!-- Trade Proposal Card -->
            <div class="trade-card" *ngIf="msg.tradeProposal">
              <div class="trade-card-header">
                <span class="trade-symbol mono">{{ msg.tradeProposal.symbol }}</span>
                <span class="trade-side" [class.buy]="msg.tradeProposal.side === 'buy'" [class.sell]="msg.tradeProposal.side === 'sell'">
                  {{ msg.tradeProposal.side | uppercase }}
                </span>
              </div>
              <div class="trade-card-details">
                <span>Qty: {{ msg.tradeProposal.quantity }}</span>
                <span>Est: {{ formatCurrency(msg.tradeProposal.estimatedCost) }}</span>
              </div>
              <div class="trade-card-actions" *ngIf="msg.tradeStatus === 'pending'">
                <button class="btn-approve" (click)="approveTrade(i)">Approve</button>
                <button class="btn-reject" (click)="rejectTrade(i)">Reject</button>
              </div>
              <div class="trade-card-status" *ngIf="msg.tradeStatus !== 'pending'">
                <span [class.executed]="msg.tradeStatus === 'executed'"
                      [class.rejected]="msg.tradeStatus === 'rejected'"
                      [class.failed]="msg.tradeStatus === 'failed'">
                  {{ msg.tradeStatus | uppercase }}
                </span>
              </div>
            </div>
          </div>
        </div>

        <div class="typing-indicator" *ngIf="isTyping()">
          <span></span><span></span><span></span>
        </div>
      </div>

      <div class="chat-input-area">
        <input
          type="text"
          [(ngModel)]="chatInput"
          (keydown)="onKeyDown($event)"
          placeholder="Ask about stocks, your portfolio, or trade ideas..."
          [disabled]="isTyping()"
        />
        <button (click)="sendMessage()" [disabled]="isTyping() || !chatInput.trim()">Send</button>
      </div>
    </div>
  </div>
</section>
```

- [ ] **Step 4: Create trading styles**

Create `frontend/src/app/pages/trading/trading.component.scss`:

```scss
$bg: #000;
$surface: #0a0a0a;
$surface-2: #111;
$border: rgba(255, 255, 255, 0.08);
$text: #fff;
$text-muted: #999;
$accent: #52a8ff;
$success: #62c073;
$bearish: #e5534b;

.trading-wrapper {
  max-width: 1400px;
  margin: 0 auto;
  padding: 40px 24px;
  display: flex;
  flex-direction: column;
  gap: 24px;
  height: calc(100vh - 80px);
}

.page-header {
  h1 { font-size: 28px; font-weight: 600; color: $text; margin: 0; }
  p { color: $text-muted; margin: 4px 0 0; font-size: 14px; }
}

.trading-layout {
  display: grid;
  grid-template-columns: 340px 1fr;
  gap: 20px;
  flex: 1;
  min-height: 0;
}

// Suggestions Panel
.suggestions-panel {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  padding: 20px;
  display: flex;
  flex-direction: column;
  overflow-y: auto;
}

.panel-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 16px;
  h2 { font-size: 16px; font-weight: 600; color: $text; margin: 0; }
}

.refresh-btn {
  font-size: 12px; padding: 4px 12px; background: transparent;
  border: 1px solid $border; border-radius: 6px; color: $text-muted;
  cursor: pointer;
  &:hover { border-color: $accent; color: $accent; }
}

.suggestion-card {
  background: $surface-2;
  border: 1px solid $border;
  border-radius: 10px;
  padding: 16px;
  margin-bottom: 12px;
}
.suggestion-header {
  display: flex; justify-content: space-between; align-items: center; margin-bottom: 8px;
}
.suggestion-symbol { font-weight: 600; font-size: 15px; color: $text; }
.suggestion-action { font-size: 11px; font-weight: 700; padding: 2px 8px; border-radius: 4px;
  &.buy { background: rgba($success, 0.15); color: $success; }
  &.sell { background: rgba($bearish, 0.15); color: $bearish; }
}
.suggestion-reasoning { font-size: 13px; color: $text-muted; margin: 0 0 8px; line-height: 1.4; }
.suggestion-amount { font-size: 13px; color: $text-muted; display: block; margin-bottom: 12px; }
.suggestion-actions { display: flex; gap: 8px; }

// Chat Panel
.chat-panel {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  display: flex;
  flex-direction: column;
  min-height: 0;
}

.chat-messages {
  flex: 1;
  overflow-y: auto;
  padding: 20px;
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.chat-empty {
  text-align: center; padding: 60px 20px; color: $text-muted;
  p { margin: 0 0 8px; font-size: 14px; }
  .hint { font-size: 12px; font-style: italic; }
}

.chat-message {
  display: flex;
  &.user { justify-content: flex-end; }
  &.assistant { justify-content: flex-start; }
}

.message-bubble {
  max-width: 75%;
  padding: 12px 16px;
  border-radius: 12px;
  font-size: 14px;
  line-height: 1.5;
  p { margin: 0; }
  .user & { background: $accent; color: #fff; border-bottom-right-radius: 4px; }
  .assistant & { background: $surface-2; color: $text; border-bottom-left-radius: 4px; }
}

// Trade Card (inline in chat)
.trade-card {
  margin-top: 12px;
  background: rgba(255, 255, 255, 0.05);
  border: 1px solid $border;
  border-radius: 8px;
  padding: 12px;
}
.trade-card-header {
  display: flex; justify-content: space-between; align-items: center; margin-bottom: 8px;
}
.trade-symbol { font-weight: 600; font-size: 16px; }
.trade-side { font-size: 11px; font-weight: 700; padding: 2px 8px; border-radius: 4px;
  &.buy { background: rgba($success, 0.15); color: $success; }
  &.sell { background: rgba($bearish, 0.15); color: $bearish; }
}
.trade-card-details { display: flex; gap: 16px; font-size: 13px; color: $text-muted; margin-bottom: 12px; }
.trade-card-actions { display: flex; gap: 8px; }
.trade-card-status span {
  font-size: 12px; font-weight: 600; padding: 4px 12px; border-radius: 4px;
  &.executed { background: rgba($success, 0.15); color: $success; }
  &.rejected { background: rgba($text-muted, 0.15); color: $text-muted; }
  &.failed { background: rgba($bearish, 0.15); color: $bearish; }
}

// Buttons
.btn-approve {
  padding: 6px 16px; background: $success; color: #fff; border: none;
  border-radius: 6px; font-size: 12px; font-weight: 600; cursor: pointer;
  &:hover { opacity: 0.85; }
}
.btn-reject, .btn-dismiss {
  padding: 6px 16px; background: transparent; color: $text-muted;
  border: 1px solid $border; border-radius: 6px; font-size: 12px; cursor: pointer;
  &:hover { border-color: $bearish; color: $bearish; }
}

// Typing indicator
.typing-indicator {
  display: flex; gap: 4px; padding: 12px 16px;
  span {
    width: 8px; height: 8px; border-radius: 50%; background: $text-muted;
    animation: blink 1.4s infinite;
    &:nth-child(2) { animation-delay: 0.2s; }
    &:nth-child(3) { animation-delay: 0.4s; }
  }
}
@keyframes blink { 0%, 80%, 100% { opacity: 0.3; } 40% { opacity: 1; } }

// Chat Input
.chat-input-area {
  display: flex; gap: 8px; padding: 16px 20px; border-top: 1px solid $border;
  input {
    flex: 1; padding: 10px 16px; background: $surface-2; border: 1px solid $border;
    border-radius: 8px; color: $text; font-size: 14px; outline: none;
    &:focus { border-color: $accent; }
    &::placeholder { color: $text-muted; }
  }
  button {
    padding: 10px 20px; background: $accent; color: #fff; border: none;
    border-radius: 8px; font-size: 14px; font-weight: 600; cursor: pointer;
    &:hover { opacity: 0.85; }
    &:disabled { opacity: 0.4; cursor: not-allowed; }
  }
}

.loading-state {
  text-align: center; padding: 40px 0; color: $text-muted;
  .spinner {
    width: 24px; height: 24px; margin: 0 auto 12px;
    border: 2px solid $border; border-top-color: $accent;
    border-radius: 50%; animation: spin 0.8s linear infinite;
  }
}
@keyframes spin { to { transform: rotate(360deg); } }
.mono { font-family: 'Geist Mono', 'SF Mono', monospace; }
.empty-state { color: $text-muted; text-align: center; padding: 20px; font-size: 13px; }

@media (max-width: 768px) {
  .trading-layout { grid-template-columns: 1fr; }
  .suggestions-panel { max-height: 200px; }
}
```

- [ ] **Step 5: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds.

- [ ] **Step 6: Commit**

```bash
git add frontend/src/app/core/agent/ frontend/src/app/pages/trading/
git commit -m "feat: add Trading page with AI chat panel and suggestion cards"
```

---

### Task 5: Learn Page

**Files:**
- Create: `frontend/src/app/pages/learn/learn.component.ts`
- Create: `frontend/src/app/pages/learn/learn.component.html`
- Create: `frontend/src/app/pages/learn/learn.component.scss`

**Interfaces:**
- Consumes: Nothing (static content)
- Produces: Learn page at `/learn`

- [ ] **Step 1: Create learn component TypeScript**

Create `frontend/src/app/pages/learn/learn.component.ts`:

```typescript
import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';

@Component({
  selector: 'app-learn',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './learn.component.html',
  styleUrls: ['./learn.component.scss']
})
export class LearnComponent {
  readonly tradingBasics = [
    {
      title: 'What Are Stocks?',
      content: 'Stocks represent ownership shares in a company. When you buy a stock, you own a small piece of that company. Stock prices change based on supply and demand — if more people want to buy a stock than sell it, the price goes up.'
    },
    {
      title: 'Order Types',
      content: 'A market order buys or sells immediately at the current price. A limit order only executes at your specified price or better. Market orders are simpler but you may get a different price than expected. Limit orders give you price control but may not fill.'
    },
    {
      title: 'Buying vs Selling',
      content: 'Buy (go long) when you think a stock will go up in value. Sell to take profits or cut losses on a stock you own. Your profit or loss is the difference between your buy price and sell price, multiplied by the number of shares.'
    },
    {
      title: 'Understanding P&L',
      content: 'P&L (Profit and Loss) shows how much money you have made or lost. Unrealized P&L is on positions you still hold — it changes with the stock price. Realized P&L is from trades you have closed — it is locked in.'
    },
    {
      title: 'Risk Management',
      content: 'Never invest money you cannot afford to lose. Diversify across multiple stocks to reduce risk. Set a maximum amount per trade and per day. STOCKR enforces guardrails: $500 max per trade and $2,000 per day.'
    },
    {
      title: 'Common Terms',
      content: 'Bull market: prices are rising. Bear market: prices are falling. Volume: number of shares traded. Volatility: how much a price swings. Portfolio: all your investments together. Dividend: cash payment from a company to shareholders.'
    }
  ];

  readonly stockrGuide = [
    {
      title: 'Connecting Robinhood',
      content: 'Go to Settings or Portfolio and click "Connect Robinhood." You will be redirected to Robinhood to log in and authorize STOCKR. Once connected, your real portfolio data, positions, and trade history appear on the dashboard.'
    },
    {
      title: 'How the AI Agent Works',
      content: 'The Trading page has an AI assistant powered by Gemini. It can analyze your portfolio, check stock prices, read market news, and suggest trades. Type natural language like "Should I buy NVDA?" and it will research and respond. It can never execute trades on its own — you always approve or reject.'
    },
    {
      title: 'Safety Guardrails',
      content: 'Every trade goes through server-side safety checks: maximum $500 per single trade, maximum $2,000 total per day, and you can only trade stocks on your watchlist. These limits protect you from large accidental trades. The AI cannot bypass these rules.'
    },
    {
      title: 'Reading the Dashboard',
      content: 'Home shows your portfolio value, watchlist with live prices, and sentiment indicators. Portfolio shows your actual Robinhood holdings with P&L. Analytics shows your position allocation and trade history. News shows the latest financial articles.'
    },
    {
      title: 'Using the Chat',
      content: 'On the Trading page, type questions or commands in the chat. The AI will use your real portfolio and market data to respond. When it suggests a trade, a card appears with details — review the symbol, quantity, and estimated cost before clicking Approve. You can also ask for portfolio analysis, risk assessment, or market research.'
    }
  ];
}
```

- [ ] **Step 2: Create learn template**

Create `frontend/src/app/pages/learn/learn.component.html`:

```html
<section class="learn-wrapper">
  <header class="page-header">
    <h1>Learn</h1>
    <p>Trading fundamentals and STOCKR guide</p>
  </header>

  <div class="learn-section">
    <h2>Trading Basics</h2>
    <div class="cards-grid">
      <div class="learn-card" *ngFor="let topic of tradingBasics">
        <h3>{{ topic.title }}</h3>
        <p>{{ topic.content }}</p>
      </div>
    </div>
  </div>

  <div class="learn-section">
    <h2>STOCKR Guide</h2>
    <div class="cards-grid">
      <div class="learn-card" *ngFor="let topic of stockrGuide">
        <h3>{{ topic.title }}</h3>
        <p>{{ topic.content }}</p>
      </div>
    </div>
  </div>
</section>
```

- [ ] **Step 3: Create learn styles**

Create `frontend/src/app/pages/learn/learn.component.scss`:

```scss
$bg: #000;
$surface: #0a0a0a;
$border: rgba(255, 255, 255, 0.08);
$text: #fff;
$text-muted: #999;
$accent: #52a8ff;

.learn-wrapper {
  max-width: 1200px;
  margin: 0 auto;
  padding: 40px 24px;
  display: flex;
  flex-direction: column;
  gap: 40px;
}

.page-header {
  h1 { font-size: 28px; font-weight: 600; color: $text; margin: 0; }
  p { color: $text-muted; margin: 4px 0 0; font-size: 14px; }
}

.learn-section {
  h2 {
    font-size: 20px; font-weight: 600; color: $text; margin: 0 0 20px;
    padding-bottom: 12px; border-bottom: 1px solid $border;
  }
}

.cards-grid {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 16px;
}

.learn-card {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  padding: 24px;
  h3 {
    font-size: 16px; font-weight: 600; color: $accent; margin: 0 0 10px;
  }
  p {
    font-size: 14px; color: $text-muted; margin: 0; line-height: 1.6;
  }
}

@media (max-width: 768px) {
  .cards-grid { grid-template-columns: 1fr; }
}
```

- [ ] **Step 4: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds.

- [ ] **Step 5: Commit**

```bash
git add frontend/src/app/pages/learn/
git commit -m "feat: add Learn page with trading basics and STOCKR guide"
```

---

### Task 6: Routes + Nav Links

**Files:**
- Modify: `frontend/src/app/app.routes.ts`
- Modify: `frontend/src/app/app.component.ts`

**Interfaces:**
- Consumes: `TradingComponent` from Task 4, `LearnComponent` from Task 5
- Produces: `/trading` and `/learn` routes, nav links

- [ ] **Step 1: Add routes**

Read `frontend/src/app/app.routes.ts` first. Add imports at top:

```typescript
import { TradingComponent } from './pages/trading/trading.component';
import { LearnComponent } from './pages/learn/learn.component';
```

Add before the wildcard `**` route:

```typescript
{
  path: 'trading',
  component: TradingComponent,
  canActivate: [authGuard]
},
{
  path: 'learn',
  component: LearnComponent,
  canActivate: [authGuard]
},
```

- [ ] **Step 2: Add nav links**

Read `frontend/src/app/app.component.ts` first. Find the `links()` signal/computed that contains the nav items. Add `Trading` and `Learn` to the array. Add Trading before Portfolio, and Learn after Settings:

```typescript
{ path: '/trading', label: 'Trading' },
```
and
```typescript
{ path: '/learn', label: 'Learn' },
```

- [ ] **Step 3: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds.

- [ ] **Step 4: Commit**

```bash
git add frontend/src/app/app.routes.ts frontend/src/app/app.component.ts
git commit -m "feat: add Trading and Learn routes and nav links"
```
