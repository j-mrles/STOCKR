# Robinhood Portfolio Dashboard — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Wire STOCKR's empty Portfolio, Analytics, and Home pages to real Robinhood data by making the C# backend an MCP client.

**Architecture:** The backend sends JSON-RPC requests over HTTP to Robinhood's MCP server (`https://agent.robinhood.com/mcp/trading`). It initializes an MCP session, caches the session ID, and calls tools like `get_portfolio` and `get_equity_positions`. The frontend consumes new REST endpoints and replaces placeholder pages with real data.

**Tech Stack:** ASP.NET Core 9 (C#), Angular 17 (TypeScript), Robinhood MCP (HTTP/JSON-RPC), Signals, SCSS

## Global Constraints

- .NET 9, Angular 17, standalone components, OnPush change detection
- Backend JSON uses camelCase (configured in Program.cs)
- Frontend services use `inject()` pattern with `APP_CONFIG` for API URL
- All async backend methods take `CancellationToken`
- SCSS uses dark theme tokens: `$bg: #000`, `$surface: #0a0a0a`, `$accent: #52a8ff`, `$success: #62c073`, `$bearish: #e5534b`, `$text-muted: #999`
- Robinhood auth token stored in env var `ROBINHOOD_TOKEN`

---

### Task 1: MCP Client Service (Backend)

**Files:**
- Create: `backend/src/Stockr.Application/Robinhood/Abstractions/IRobinhoodService.cs`
- Create: `backend/src/Stockr.Application/Robinhood/Dtos/RobinhoodDtos.cs`
- Create: `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodMcpClient.cs`
- Modify: `backend/src/Stockr.Infrastructure/DependencyInjection.cs`
- Modify: `backend/src/Stockr.Api/Program.cs` (add env var config)

**Interfaces:**
- Consumes: Nothing (foundation task)
- Produces:
  - `IRobinhoodService.GetPortfolioAsync(CancellationToken) → Task<RobinhoodPortfolioDto?>`
  - `IRobinhoodService.GetPositionsAsync(CancellationToken) → Task<IEnumerable<RobinhoodPositionDto>>`
  - `IRobinhoodService.GetOrdersAsync(CancellationToken) → Task<IEnumerable<RobinhoodOrderDto>>`
  - `IRobinhoodService.GetTradeHistoryAsync(CancellationToken) → Task<IEnumerable<RobinhoodTradeDto>>`

- [ ] **Step 1: Create the DTOs**

Create `backend/src/Stockr.Application/Robinhood/Dtos/RobinhoodDtos.cs`:

```csharp
namespace Stockr.Application.Robinhood.Dtos;

public record RobinhoodPortfolioDto(
    double TotalValue,
    double BuyingPower,
    double DayChange,
    double DayChangePercent
);

public record RobinhoodPositionDto(
    string Symbol,
    double Quantity,
    double AverageCost,
    double CurrentPrice,
    double TotalValue,
    double PnL,
    double PnLPercent,
    double DayChange,
    double DayChangePercent
);

public record RobinhoodOrderDto(
    string Id,
    string Symbol,
    string Side,
    double Quantity,
    string Type,
    double? Price,
    string Status,
    string CreatedAt
);

public record RobinhoodTradeDto(
    string Symbol,
    string Side,
    double Quantity,
    double Price,
    double Total,
    string Date
);
```

- [ ] **Step 2: Create the service interface**

Create `backend/src/Stockr.Application/Robinhood/Abstractions/IRobinhoodService.cs`:

```csharp
using Stockr.Application.Robinhood.Dtos;

namespace Stockr.Application.Robinhood.Abstractions;

public interface IRobinhoodService
{
    Task<RobinhoodPortfolioDto?> GetPortfolioAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<RobinhoodPositionDto>> GetPositionsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<RobinhoodOrderDto>> GetOrdersAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<RobinhoodTradeDto>> GetTradeHistoryAsync(CancellationToken cancellationToken = default);
}
```

- [ ] **Step 3: Implement the MCP client**

Create `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodMcpClient.cs`:

```csharp
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;

namespace Stockr.Infrastructure.Robinhood;

public class RobinhoodMcpClient : IRobinhoodService
{
    private readonly HttpClient _httpClient;
    private readonly string _mcpUrl;
    private readonly string _token;
    private string? _sessionId;
    private int _requestId;

    public RobinhoodMcpClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _mcpUrl = "https://agent.robinhood.com/mcp/trading";
        _token = configuration["Robinhood:Token"]
            ?? Environment.GetEnvironmentVariable("ROBINHOOD_TOKEN")
            ?? throw new InvalidOperationException("ROBINHOOD_TOKEN is not configured.");
    }

    private async Task EnsureSessionAsync(CancellationToken cancellationToken)
    {
        if (_sessionId is not null) return;

        var initRequest = new
        {
            jsonrpc = "2.0",
            id = Interlocked.Increment(ref _requestId),
            method = "initialize",
            @params = new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { },
                clientInfo = new { name = "STOCKR", version = "1.0.0" }
            }
        };

        var response = await SendRawAsync(initRequest, sessionId: null, cancellationToken);
        _sessionId = response.Headers.TryGetValues("Mcp-Session-Id", out var values)
            ? values.FirstOrDefault()
            : null;
    }

    private async Task<JsonElement?> CallToolAsync(string toolName, object? arguments, CancellationToken cancellationToken)
    {
        await EnsureSessionAsync(cancellationToken);

        var request = new
        {
            jsonrpc = "2.0",
            id = Interlocked.Increment(ref _requestId),
            method = "tools/call",
            @params = new
            {
                name = toolName,
                arguments = arguments ?? new { }
            }
        };

        var response = await SendRawAsync(request, _sessionId, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        // Handle SSE responses
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
        {
            var lines = body.Split('\n');
            foreach (var line in lines)
            {
                if (line.StartsWith("data: "))
                {
                    body = line[6..];
                    break;
                }
            }
        }

        var json = JsonSerializer.Deserialize<JsonElement>(body);

        // Check for session expiry (HTTP 404 means re-init needed)
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _sessionId = null;
            return await CallToolAsync(toolName, arguments, cancellationToken);
        }

        // Navigate: result.content[0].text → parse as JSON
        if (json.TryGetProperty("result", out var result) &&
            result.TryGetProperty("content", out var content) &&
            content.GetArrayLength() > 0)
        {
            var text = content[0].GetProperty("text").GetString();
            if (text is not null)
                return JsonSerializer.Deserialize<JsonElement>(text);
        }

        return null;
    }

    private async Task<HttpResponseMessage> SendRawAsync(object payload, string? sessionId, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(payload);
        var request = new HttpRequestMessage(HttpMethod.Post, _mcpUrl)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (sessionId is not null)
            request.Headers.Add("Mcp-Session-Id", sessionId);

        var response = await _httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
            response.EnsureSuccessStatusCode();

        return response;
    }

    public async Task<RobinhoodPortfolioDto?> GetPortfolioAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await CallToolAsync("get_portfolio", null, cancellationToken);
            if (data is null) return null;

            var json = data.Value;
            return new RobinhoodPortfolioDto(
                TotalValue: GetDouble(json, "equity") ?? GetDouble(json, "total_equity") ?? 0,
                BuyingPower: GetDouble(json, "buying_power") ?? 0,
                DayChange: GetDouble(json, "equity_change") ?? 0,
                DayChangePercent: GetDouble(json, "equity_change_pct") ?? 0
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching portfolio: {ex.Message}");
            return null;
        }
    }

    public async Task<IEnumerable<RobinhoodPositionDto>> GetPositionsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await CallToolAsync("get_equity_positions", null, cancellationToken);
            if (data is null) return Enumerable.Empty<RobinhoodPositionDto>();

            var positions = new List<RobinhoodPositionDto>();
            var json = data.Value;

            // The response may be an array or an object with a results array
            var items = json.ValueKind == JsonValueKind.Array
                ? json.EnumerateArray()
                : json.TryGetProperty("results", out var results)
                    ? results.EnumerateArray()
                    : Enumerable.Empty<JsonElement>();

            foreach (var item in items)
            {
                var quantity = GetDouble(item, "quantity") ?? 0;
                if (quantity <= 0) continue;

                var avgCost = GetDouble(item, "average_buy_price") ?? GetDouble(item, "average_cost") ?? 0;
                var currentPrice = GetDouble(item, "current_price") ?? GetDouble(item, "last_trade_price") ?? 0;
                var totalValue = quantity * currentPrice;
                var totalCost = quantity * avgCost;
                var pnl = totalValue - totalCost;
                var pnlPercent = totalCost > 0 ? (pnl / totalCost) * 100 : 0;

                positions.Add(new RobinhoodPositionDto(
                    Symbol: item.TryGetProperty("symbol", out var sym) ? sym.GetString() ?? "" : "",
                    Quantity: quantity,
                    AverageCost: avgCost,
                    CurrentPrice: currentPrice,
                    TotalValue: totalValue,
                    PnL: pnl,
                    PnLPercent: pnlPercent,
                    DayChange: GetDouble(item, "intraday_pl") ?? 0,
                    DayChangePercent: GetDouble(item, "intraday_plpct") ?? 0
                ));
            }

            return positions;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching positions: {ex.Message}");
            return Enumerable.Empty<RobinhoodPositionDto>();
        }
    }

    public async Task<IEnumerable<RobinhoodOrderDto>> GetOrdersAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await CallToolAsync("get_equity_orders", null, cancellationToken);
            if (data is null) return Enumerable.Empty<RobinhoodOrderDto>();

            var orders = new List<RobinhoodOrderDto>();
            var json = data.Value;

            var items = json.ValueKind == JsonValueKind.Array
                ? json.EnumerateArray()
                : json.TryGetProperty("results", out var results)
                    ? results.EnumerateArray()
                    : Enumerable.Empty<JsonElement>();

            foreach (var item in items)
            {
                orders.Add(new RobinhoodOrderDto(
                    Id: item.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                    Symbol: item.TryGetProperty("symbol", out var sym) ? sym.GetString() ?? "" : "",
                    Side: item.TryGetProperty("side", out var side) ? side.GetString() ?? "" : "",
                    Quantity: GetDouble(item, "quantity") ?? 0,
                    Type: item.TryGetProperty("type", out var type) ? type.GetString() ?? "" : "",
                    Price: GetDouble(item, "price") ?? GetDouble(item, "average_price"),
                    Status: item.TryGetProperty("state", out var state) ? state.GetString() ?? "" : "",
                    CreatedAt: item.TryGetProperty("created_at", out var created) ? created.GetString() ?? "" : ""
                ));
            }

            return orders;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching orders: {ex.Message}");
            return Enumerable.Empty<RobinhoodOrderDto>();
        }
    }

    public async Task<IEnumerable<RobinhoodTradeDto>> GetTradeHistoryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var data = await CallToolAsync("get_pnl_trade_history", null, cancellationToken);
            if (data is null) return Enumerable.Empty<RobinhoodTradeDto>();

            var trades = new List<RobinhoodTradeDto>();
            var json = data.Value;

            var items = json.ValueKind == JsonValueKind.Array
                ? json.EnumerateArray()
                : json.TryGetProperty("results", out var results)
                    ? results.EnumerateArray()
                    : Enumerable.Empty<JsonElement>();

            foreach (var item in items)
            {
                var quantity = GetDouble(item, "quantity") ?? 0;
                var price = GetDouble(item, "price") ?? GetDouble(item, "average_price") ?? 0;

                trades.Add(new RobinhoodTradeDto(
                    Symbol: item.TryGetProperty("symbol", out var sym) ? sym.GetString() ?? "" : "",
                    Side: item.TryGetProperty("side", out var side) ? side.GetString() ?? "" : "",
                    Quantity: quantity,
                    Price: price,
                    Total: quantity * price,
                    Date: item.TryGetProperty("updated_at", out var date)
                        ? date.GetString() ?? ""
                        : item.TryGetProperty("created_at", out var created)
                            ? created.GetString() ?? ""
                            : ""
                ));
            }

            return trades;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching trade history: {ex.Message}");
            return Enumerable.Empty<RobinhoodTradeDto>();
        }
    }

    private static double? GetDouble(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number) return value.GetDouble();
        if (value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), out var parsed))
            return parsed;
        return null;
    }
}
```

- [ ] **Step 4: Register in DI**

Modify `backend/src/Stockr.Infrastructure/DependencyInjection.cs` — add inside `AddInfrastructure()`:

```csharp
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Infrastructure.Robinhood;

// Add after existing registrations:
services.AddHttpClient<IRobinhoodService, RobinhoodMcpClient>();
```

Add `using Microsoft.Extensions.Configuration;` to `RobinhoodMcpClient.cs` and ensure `IConfiguration` is available. Since `AddHttpClient<TInterface, TImpl>()` resolves constructor params from DI, and `IConfiguration` is already registered by default in ASP.NET Core, this works automatically.

- [ ] **Step 5: Build and verify compilation**

Run: `dotnet build backend/Stockr.sln`
Expected: Build succeeded with 0 errors.

- [ ] **Step 6: Commit**

```bash
git add backend/src/Stockr.Application/Robinhood/ backend/src/Stockr.Infrastructure/Robinhood/ backend/src/Stockr.Infrastructure/DependencyInjection.cs
git commit -m "feat: add RobinhoodMcpClient for MCP protocol communication"
```

---

### Task 2: Robinhood API Controller (Backend)

**Files:**
- Create: `backend/src/Stockr.Api/Controllers/RobinhoodController.cs`

**Interfaces:**
- Consumes: `IRobinhoodService` from Task 1
- Produces:
  - `GET /api/robinhood/portfolio` → `RobinhoodPortfolioDto`
  - `GET /api/robinhood/positions` → `RobinhoodPositionDto[]`
  - `GET /api/robinhood/orders` → `RobinhoodOrderDto[]`
  - `GET /api/robinhood/history` → `RobinhoodTradeDto[]`

- [ ] **Step 1: Create the controller**

Create `backend/src/Stockr.Api/Controllers/RobinhoodController.cs`:

```csharp
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RobinhoodController : ControllerBase
{
    private readonly IRobinhoodService _robinhoodService;

    public RobinhoodController(IRobinhoodService robinhoodService)
    {
        _robinhoodService = robinhoodService ?? throw new ArgumentNullException(nameof(robinhoodService));
    }

    [HttpGet("portfolio")]
    [ProducesResponseType(typeof(RobinhoodPortfolioDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RobinhoodPortfolioDto>> GetPortfolio(CancellationToken cancellationToken)
    {
        var portfolio = await _robinhoodService.GetPortfolioAsync(cancellationToken);
        if (portfolio is null)
            return Ok(new RobinhoodPortfolioDto(0, 0, 0, 0));
        return Ok(portfolio);
    }

    [HttpGet("positions")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodPositionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodPositionDto>>> GetPositions(CancellationToken cancellationToken)
    {
        var positions = await _robinhoodService.GetPositionsAsync(cancellationToken);
        return Ok(positions);
    }

    [HttpGet("orders")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodOrderDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodOrderDto>>> GetOrders(CancellationToken cancellationToken)
    {
        var orders = await _robinhoodService.GetOrdersAsync(cancellationToken);
        return Ok(orders);
    }

    [HttpGet("history")]
    [ProducesResponseType(typeof(IEnumerable<RobinhoodTradeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<RobinhoodTradeDto>>> GetTradeHistory(CancellationToken cancellationToken)
    {
        var history = await _robinhoodService.GetTradeHistoryAsync(cancellationToken);
        return Ok(history);
    }
}
```

- [ ] **Step 2: Build and verify**

Run: `dotnet build backend/Stockr.sln`
Expected: Build succeeded with 0 errors.

- [ ] **Step 3: Commit**

```bash
git add backend/src/Stockr.Api/Controllers/RobinhoodController.cs
git commit -m "feat: add RobinhoodController with portfolio, positions, orders, history endpoints"
```

---

### Task 3: Frontend Robinhood Service

**Files:**
- Create: `frontend/src/app/core/robinhood/robinhood.service.ts`

**Interfaces:**
- Consumes: `APP_CONFIG` for API URL
- Produces:
  - `RobinhoodService.getPortfolio() → Observable<RobinhoodPortfolio>`
  - `RobinhoodService.getPositions() → Observable<RobinhoodPosition[]>`
  - `RobinhoodService.getOrders() → Observable<RobinhoodOrder[]>`
  - `RobinhoodService.getTradeHistory() → Observable<RobinhoodTrade[]>`

- [ ] **Step 1: Create the service**

Create `frontend/src/app/core/robinhood/robinhood.service.ts`:

```typescript
import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

export interface RobinhoodPortfolio {
  totalValue: number;
  buyingPower: number;
  dayChange: number;
  dayChangePercent: number;
}

export interface RobinhoodPosition {
  symbol: string;
  quantity: number;
  averageCost: number;
  currentPrice: number;
  totalValue: number;
  pnL: number;
  pnLPercent: number;
  dayChange: number;
  dayChangePercent: number;
}

export interface RobinhoodOrder {
  id: string;
  symbol: string;
  side: string;
  quantity: number;
  type: string;
  price: number | null;
  status: string;
  createdAt: string;
}

export interface RobinhoodTrade {
  symbol: string;
  side: string;
  quantity: number;
  price: number;
  total: number;
  date: string;
}

@Injectable({ providedIn: 'root' })
export class RobinhoodService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  getPortfolio(): Observable<RobinhoodPortfolio> {
    return this.http.get<RobinhoodPortfolio>(`${this.config.apiUrl}/api/robinhood/portfolio`);
  }

  getPositions(): Observable<RobinhoodPosition[]> {
    return this.http.get<RobinhoodPosition[]>(`${this.config.apiUrl}/api/robinhood/positions`);
  }

  getOrders(): Observable<RobinhoodOrder[]> {
    return this.http.get<RobinhoodOrder[]>(`${this.config.apiUrl}/api/robinhood/orders`);
  }

  getTradeHistory(): Observable<RobinhoodTrade[]> {
    return this.http.get<RobinhoodTrade[]>(`${this.config.apiUrl}/api/robinhood/history`);
  }
}
```

- [ ] **Step 2: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds (service is tree-shakeable, won't fail even unused).

- [ ] **Step 3: Commit**

```bash
git add frontend/src/app/core/robinhood/robinhood.service.ts
git commit -m "feat: add RobinhoodService for frontend API calls"
```

---

### Task 4: Portfolio Page (Frontend)

**Files:**
- Modify: `frontend/src/app/pages/portfolio/portfolio.component.ts`
- Modify: `frontend/src/app/pages/portfolio/portfolio.component.html`
- Modify: `frontend/src/app/pages/portfolio/portfolio.component.scss`

**Interfaces:**
- Consumes: `RobinhoodService.getPortfolio()`, `RobinhoodService.getPositions()`, `RobinhoodService.getOrders()` from Task 3
- Produces: Working portfolio page with account summary, holdings table, and active orders

- [ ] **Step 1: Rewrite the portfolio component TypeScript**

Replace contents of `frontend/src/app/pages/portfolio/portfolio.component.ts`:

```typescript
import { Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { interval, Subscription } from 'rxjs';
import {
  RobinhoodService,
  RobinhoodPortfolio,
  RobinhoodPosition,
  RobinhoodOrder
} from '../../core/robinhood/robinhood.service';

@Component({
  selector: 'app-portfolio',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './portfolio.component.html',
  styleUrls: ['./portfolio.component.scss']
})
export class PortfolioComponent implements OnInit, OnDestroy {
  private readonly robinhoodService = inject(RobinhoodService);
  private refreshSub?: Subscription;

  readonly portfolio = signal<RobinhoodPortfolio | null>(null);
  readonly positions = signal<RobinhoodPosition[]>([]);
  readonly orders = signal<RobinhoodOrder[]>([]);
  readonly isLoading = signal(true);
  readonly error = signal<string | null>(null);
  readonly sortField = signal<string>('totalValue');
  readonly sortDir = signal<'asc' | 'desc'>('desc');

  ngOnInit(): void {
    this.loadData();
    this.refreshSub = interval(30000).subscribe(() => this.loadData());
  }

  ngOnDestroy(): void {
    this.refreshSub?.unsubscribe();
  }

  private loadData(): void {
    this.robinhoodService.getPortfolio().subscribe({
      next: (p) => this.portfolio.set(p),
      error: (err) => console.error('Portfolio error:', err)
    });

    this.robinhoodService.getPositions().subscribe({
      next: (pos) => {
        this.positions.set(pos);
        this.isLoading.set(false);
      },
      error: (err) => {
        this.error.set('Failed to load positions');
        this.isLoading.set(false);
      }
    });

    this.robinhoodService.getOrders().subscribe({
      next: (o) => this.orders.set(o.filter(order =>
        order.status === 'queued' || order.status === 'confirmed' || order.status === 'partially_filled'
      )),
      error: (err) => console.error('Orders error:', err)
    });
  }

  sortBy(field: string): void {
    if (this.sortField() === field) {
      this.sortDir.set(this.sortDir() === 'asc' ? 'desc' : 'asc');
    } else {
      this.sortField.set(field);
      this.sortDir.set('desc');
    }
  }

  sortedPositions(): RobinhoodPosition[] {
    const field = this.sortField() as keyof RobinhoodPosition;
    const dir = this.sortDir();
    return [...this.positions()].sort((a, b) => {
      const aVal = a[field] as number;
      const bVal = b[field] as number;
      return dir === 'asc' ? aVal - bVal : bVal - aVal;
    });
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }

  formatPercent(value: number): string {
    return (value >= 0 ? '+' : '') + value.toFixed(2) + '%';
  }
}
```

- [ ] **Step 2: Rewrite the portfolio template**

Replace contents of `frontend/src/app/pages/portfolio/portfolio.component.html`:

```html
<section class="portfolio-wrapper">
  <header class="page-header">
    <h1>Portfolio</h1>
    <p>Your Robinhood holdings and activity</p>
  </header>

  <!-- Loading -->
  <div class="loading-state" *ngIf="isLoading()">
    <div class="spinner"></div>
    <p>Loading portfolio...</p>
  </div>

  <!-- Error -->
  <div class="error-state" *ngIf="error() && !isLoading()">
    <p>{{ error() }}</p>
  </div>

  <ng-container *ngIf="!isLoading() && !error()">
    <!-- Account Summary -->
    <div class="account-summary" *ngIf="portfolio() as p">
      <div class="summary-card">
        <span class="summary-label">Total Value</span>
        <span class="summary-value">{{ formatCurrency(p.totalValue) }}</span>
      </div>
      <div class="summary-card">
        <span class="summary-label">Buying Power</span>
        <span class="summary-value">{{ formatCurrency(p.buyingPower) }}</span>
      </div>
      <div class="summary-card">
        <span class="summary-label">Day Change</span>
        <span class="summary-value" [class.positive]="p.dayChange >= 0" [class.negative]="p.dayChange < 0">
          {{ formatCurrency(p.dayChange) }} ({{ formatPercent(p.dayChangePercent) }})
        </span>
      </div>
    </div>

    <!-- Holdings Table -->
    <div class="holdings-section">
      <h2>Holdings</h2>
      <div class="holdings-table" *ngIf="positions().length > 0">
        <div class="table-head">
          <span class="col-symbol" (click)="sortBy('symbol')">Symbol</span>
          <span class="col-num" (click)="sortBy('quantity')">Shares</span>
          <span class="col-num" (click)="sortBy('averageCost')">Avg Cost</span>
          <span class="col-num" (click)="sortBy('currentPrice')">Price</span>
          <span class="col-num" (click)="sortBy('totalValue')">Value</span>
          <span class="col-num" (click)="sortBy('pnL')">P&L</span>
          <span class="col-num" (click)="sortBy('pnLPercent')">P&L %</span>
        </div>
        <div class="table-row" *ngFor="let pos of sortedPositions()">
          <span class="col-symbol mono">{{ pos.symbol }}</span>
          <span class="col-num mono">{{ pos.quantity }}</span>
          <span class="col-num mono">{{ formatCurrency(pos.averageCost) }}</span>
          <span class="col-num mono">{{ formatCurrency(pos.currentPrice) }}</span>
          <span class="col-num mono">{{ formatCurrency(pos.totalValue) }}</span>
          <span class="col-num mono" [class.positive]="pos.pnL >= 0" [class.negative]="pos.pnL < 0">
            {{ formatCurrency(pos.pnL) }}
          </span>
          <span class="col-num mono" [class.positive]="pos.pnLPercent >= 0" [class.negative]="pos.pnLPercent < 0">
            {{ formatPercent(pos.pnLPercent) }}
          </span>
        </div>
      </div>
      <p class="empty-state" *ngIf="positions().length === 0">No positions found.</p>
    </div>

    <!-- Active Orders -->
    <div class="orders-section" *ngIf="orders().length > 0">
      <h2>Active Orders</h2>
      <div class="orders-table">
        <div class="table-head">
          <span class="col-symbol">Symbol</span>
          <span class="col-side">Side</span>
          <span class="col-num">Qty</span>
          <span class="col-num">Type</span>
          <span class="col-num">Status</span>
        </div>
        <div class="table-row" *ngFor="let order of orders()">
          <span class="col-symbol mono">{{ order.symbol }}</span>
          <span class="col-side" [class.buy]="order.side === 'buy'" [class.sell]="order.side === 'sell'">
            {{ order.side | uppercase }}
          </span>
          <span class="col-num mono">{{ order.quantity }}</span>
          <span class="col-num">{{ order.type }}</span>
          <span class="col-num">{{ order.status }}</span>
        </div>
      </div>
    </div>
  </ng-container>
</section>
```

- [ ] **Step 3: Rewrite the portfolio styles**

Replace contents of `frontend/src/app/pages/portfolio/portfolio.component.scss`:

```scss
$bg: #000;
$surface: #0a0a0a;
$border: rgba(255, 255, 255, 0.08);
$text: #fff;
$text-muted: #999;
$accent: #52a8ff;
$success: #62c073;
$bearish: #e5534b;

.portfolio-wrapper {
  max-width: 1200px;
  margin: 0 auto;
  padding: 40px 24px;
  display: flex;
  flex-direction: column;
  gap: 32px;
}

.page-header {
  h1 { font-size: 28px; font-weight: 600; color: $text; margin: 0; }
  p { color: $text-muted; margin: 4px 0 0; font-size: 14px; }
}

.loading-state, .error-state {
  text-align: center;
  padding: 60px 0;
  color: $text-muted;
  .spinner {
    width: 32px; height: 32px; margin: 0 auto 16px;
    border: 2px solid $border; border-top-color: $accent;
    border-radius: 50%; animation: spin 0.8s linear infinite;
  }
}
@keyframes spin { to { transform: rotate(360deg); } }

.account-summary {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 16px;
}

.summary-card {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  padding: 20px;
  display: flex;
  flex-direction: column;
  gap: 8px;
}
.summary-label { font-size: 13px; color: $text-muted; }
.summary-value { font-size: 22px; font-weight: 600; color: $text; font-family: 'Geist Mono', monospace; }

.positive { color: $success !important; }
.negative { color: $bearish !important; }

.holdings-section, .orders-section {
  h2 { font-size: 18px; font-weight: 600; color: $text; margin: 0 0 16px; }
}

.holdings-table, .orders-table {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  overflow: hidden;
}

.table-head {
  display: grid;
  padding: 12px 20px;
  font-size: 12px;
  color: $text-muted;
  text-transform: uppercase;
  letter-spacing: 0.05em;
  border-bottom: 1px solid $border;
  cursor: pointer;
  user-select: none;
}

.holdings-table .table-head,
.holdings-table .table-row {
  grid-template-columns: 1.2fr repeat(6, 1fr);
}

.orders-table .table-head,
.orders-table .table-row {
  grid-template-columns: 1.2fr 0.8fr repeat(3, 1fr);
}

.table-row {
  display: grid;
  padding: 14px 20px;
  font-size: 14px;
  color: $text;
  border-bottom: 1px solid $border;
  align-items: center;
  &:last-child { border-bottom: none; }
  &:hover { background: rgba(255, 255, 255, 0.02); }
}

.col-symbol { font-weight: 600; }
.col-num { text-align: right; }
.col-side { text-align: center; font-weight: 600; font-size: 12px; }
.buy { color: $success; }
.sell { color: $bearish; }
.mono { font-family: 'Geist Mono', 'SF Mono', monospace; }

.empty-state { color: $text-muted; text-align: center; padding: 40px; }

@media (max-width: 768px) {
  .account-summary { grid-template-columns: 1fr; }
  .holdings-table .table-head,
  .holdings-table .table-row {
    grid-template-columns: 1fr 1fr 1fr;
  }
  .col-num:nth-child(3),
  .col-num:nth-child(4) { display: none; }
}
```

- [ ] **Step 4: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds.

- [ ] **Step 5: Commit**

```bash
git add frontend/src/app/pages/portfolio/
git commit -m "feat: portfolio page with real Robinhood holdings, account summary, and active orders"
```

---

### Task 5: Analytics Page (Frontend)

**Files:**
- Modify: `frontend/src/app/pages/analytics/analytics.component.ts`
- Modify: `frontend/src/app/pages/analytics/analytics.component.html`
- Modify: `frontend/src/app/pages/analytics/analytics.component.scss`

**Interfaces:**
- Consumes: `RobinhoodService.getTradeHistory()`, `RobinhoodService.getPositions()` from Task 3
- Produces: Working analytics page with trade history table and position allocation breakdown

- [ ] **Step 1: Rewrite analytics component TypeScript**

Replace contents of `frontend/src/app/pages/analytics/analytics.component.ts`:

```typescript
import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  RobinhoodService,
  RobinhoodTrade,
  RobinhoodPosition
} from '../../core/robinhood/robinhood.service';

@Component({
  selector: 'app-analytics',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './analytics.component.html',
  styleUrls: ['./analytics.component.scss']
})
export class AnalyticsComponent implements OnInit {
  private readonly robinhoodService = inject(RobinhoodService);

  readonly trades = signal<RobinhoodTrade[]>([]);
  readonly positions = signal<RobinhoodPosition[]>([]);
  readonly isLoading = signal(true);

  ngOnInit(): void {
    this.robinhoodService.getTradeHistory().subscribe({
      next: (t) => {
        this.trades.set(t);
        this.isLoading.set(false);
      },
      error: () => this.isLoading.set(false)
    });

    this.robinhoodService.getPositions().subscribe({
      next: (p) => this.positions.set(p),
      error: () => {}
    });
  }

  totalPortfolioValue(): number {
    return this.positions().reduce((sum, p) => sum + p.totalValue, 0);
  }

  allocationPercent(position: RobinhoodPosition): number {
    const total = this.totalPortfolioValue();
    return total > 0 ? (position.totalValue / total) * 100 : 0;
  }

  sortedByAllocation(): RobinhoodPosition[] {
    return [...this.positions()].sort((a, b) => b.totalValue - a.totalValue);
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }

  formatDate(date: string): string {
    if (!date) return '';
    try {
      return new Date(date).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
    } catch { return date; }
  }
}
```

- [ ] **Step 2: Rewrite analytics template**

Replace contents of `frontend/src/app/pages/analytics/analytics.component.html`:

```html
<section class="analytics-wrapper">
  <header class="page-header">
    <h1>Analytics</h1>
    <p>Trade history and portfolio allocation</p>
  </header>

  <div class="loading-state" *ngIf="isLoading()">
    <div class="spinner"></div>
    <p>Loading analytics...</p>
  </div>

  <ng-container *ngIf="!isLoading()">
    <!-- Allocation Breakdown -->
    <div class="allocation-section" *ngIf="positions().length > 0">
      <h2>Portfolio Allocation</h2>
      <div class="allocation-list">
        <div class="alloc-row" *ngFor="let pos of sortedByAllocation()">
          <div class="alloc-info">
            <span class="alloc-symbol mono">{{ pos.symbol }}</span>
            <span class="alloc-value">{{ formatCurrency(pos.totalValue) }}</span>
          </div>
          <div class="alloc-bar-track">
            <div class="alloc-bar-fill" [style.width.%]="allocationPercent(pos)"></div>
          </div>
          <span class="alloc-pct mono">{{ allocationPercent(pos) | number:'1.1-1' }}%</span>
        </div>
      </div>
    </div>

    <!-- Trade History -->
    <div class="trades-section">
      <h2>Trade History</h2>
      <div class="trades-table" *ngIf="trades().length > 0">
        <div class="table-head">
          <span class="col-date">Date</span>
          <span class="col-symbol">Symbol</span>
          <span class="col-side">Side</span>
          <span class="col-num">Qty</span>
          <span class="col-num">Price</span>
          <span class="col-num">Total</span>
        </div>
        <div class="table-row" *ngFor="let trade of trades()">
          <span class="col-date">{{ formatDate(trade.date) }}</span>
          <span class="col-symbol mono">{{ trade.symbol }}</span>
          <span class="col-side" [class.buy]="trade.side === 'buy'" [class.sell]="trade.side === 'sell'">
            {{ trade.side | uppercase }}
          </span>
          <span class="col-num mono">{{ trade.quantity }}</span>
          <span class="col-num mono">{{ formatCurrency(trade.price) }}</span>
          <span class="col-num mono">{{ formatCurrency(trade.total) }}</span>
        </div>
      </div>
      <p class="empty-state" *ngIf="trades().length === 0">No trade history found.</p>
    </div>
  </ng-container>
</section>
```

- [ ] **Step 3: Rewrite analytics styles**

Replace contents of `frontend/src/app/pages/analytics/analytics.component.scss`:

```scss
$bg: #000;
$surface: #0a0a0a;
$border: rgba(255, 255, 255, 0.08);
$text: #fff;
$text-muted: #999;
$accent: #52a8ff;
$success: #62c073;
$bearish: #e5534b;

.analytics-wrapper {
  max-width: 1200px;
  margin: 0 auto;
  padding: 40px 24px;
  display: flex;
  flex-direction: column;
  gap: 32px;
}

.page-header {
  h1 { font-size: 28px; font-weight: 600; color: $text; margin: 0; }
  p { color: $text-muted; margin: 4px 0 0; font-size: 14px; }
}

.loading-state {
  text-align: center; padding: 60px 0; color: $text-muted;
  .spinner {
    width: 32px; height: 32px; margin: 0 auto 16px;
    border: 2px solid $border; border-top-color: $accent;
    border-radius: 50%; animation: spin 0.8s linear infinite;
  }
}
@keyframes spin { to { transform: rotate(360deg); } }

.allocation-section, .trades-section {
  h2 { font-size: 18px; font-weight: 600; color: $text; margin: 0 0 16px; }
}

.allocation-list {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  padding: 16px 20px;
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.alloc-row {
  display: grid;
  grid-template-columns: 160px 1fr 60px;
  align-items: center;
  gap: 16px;
}

.alloc-info {
  display: flex;
  flex-direction: column;
  gap: 2px;
}
.alloc-symbol { font-weight: 600; font-size: 14px; color: $text; }
.alloc-value { font-size: 12px; color: $text-muted; }

.alloc-bar-track {
  height: 8px;
  background: rgba(255, 255, 255, 0.05);
  border-radius: 4px;
  overflow: hidden;
}
.alloc-bar-fill {
  height: 100%;
  background: $accent;
  border-radius: 4px;
  transition: width 0.3s ease;
}

.alloc-pct { text-align: right; font-size: 13px; color: $text-muted; }

.trades-table {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  overflow: hidden;
}

.table-head {
  display: grid;
  grid-template-columns: 1.2fr 1fr 0.7fr repeat(3, 1fr);
  padding: 12px 20px;
  font-size: 12px;
  color: $text-muted;
  text-transform: uppercase;
  letter-spacing: 0.05em;
  border-bottom: 1px solid $border;
}

.table-row {
  display: grid;
  grid-template-columns: 1.2fr 1fr 0.7fr repeat(3, 1fr);
  padding: 14px 20px;
  font-size: 14px;
  color: $text;
  border-bottom: 1px solid $border;
  &:last-child { border-bottom: none; }
  &:hover { background: rgba(255, 255, 255, 0.02); }
}

.col-symbol { font-weight: 600; }
.col-num { text-align: right; }
.col-side { text-align: center; font-weight: 600; font-size: 12px; }
.col-date { font-size: 13px; color: $text-muted; }
.buy { color: $success; }
.sell { color: $bearish; }
.mono { font-family: 'Geist Mono', 'SF Mono', monospace; }
.empty-state { color: $text-muted; text-align: center; padding: 40px; }

@media (max-width: 768px) {
  .alloc-row { grid-template-columns: 120px 1fr 50px; }
  .table-head, .table-row { grid-template-columns: 1fr 1fr 0.6fr 1fr; }
  .col-num:nth-child(5) { display: none; }
  .col-date { display: none; }
}
```

- [ ] **Step 4: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds.

- [ ] **Step 5: Commit**

```bash
git add frontend/src/app/pages/analytics/
git commit -m "feat: analytics page with portfolio allocation and trade history"
```

---

### Task 6: Home Page Account Card

**Files:**
- Modify: `frontend/src/app/pages/home/home.component.ts`
- Modify: `frontend/src/app/pages/home/home.component.html`
- Modify: `frontend/src/app/pages/home/home.component.scss`

**Interfaces:**
- Consumes: `RobinhoodService.getPortfolio()` from Task 3
- Produces: Account value card at top of the home dashboard

- [ ] **Step 1: Add portfolio data to home component**

In `frontend/src/app/pages/home/home.component.ts`, add the import and signal. Add after existing imports:

```typescript
import { RobinhoodService, RobinhoodPortfolio } from '../../core/robinhood/robinhood.service';
```

Add to class fields (after `private readonly stockService`):

```typescript
private readonly robinhoodService = inject(RobinhoodService);
readonly accountData = signal<RobinhoodPortfolio | null>(null);
```

Add to `ngOnInit()` (after existing `this.loadStockPrices()`):

```typescript
this.robinhoodService.getPortfolio().subscribe({
  next: (p) => this.accountData.set(p),
  error: (err) => console.error('Account data error:', err)
});
```

Add helper methods to the class:

```typescript
formatCurrency(value: number): string {
  return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
}

formatPercent(value: number): string {
  return (value >= 0 ? '+' : '') + value.toFixed(2) + '%';
}
```

- [ ] **Step 2: Add account card to home template**

In `frontend/src/app/pages/home/home.component.html`, add right after `<header class="dash-header">...</header>` and before the metrics strip:

```html
<!-- Account Overview -->
<div class="account-strip" *ngIf="accountData() as acct">
  <div class="acct-card">
    <span class="acct-label">Portfolio Value</span>
    <span class="acct-value mono">{{ formatCurrency(acct.totalValue) }}</span>
  </div>
  <div class="acct-card">
    <span class="acct-label">Buying Power</span>
    <span class="acct-value mono">{{ formatCurrency(acct.buyingPower) }}</span>
  </div>
  <div class="acct-card">
    <span class="acct-label">Today</span>
    <span class="acct-value mono" [class.positive]="acct.dayChange >= 0" [class.negative]="acct.dayChange < 0">
      {{ formatCurrency(acct.dayChange) }} ({{ formatPercent(acct.dayChangePercent) }})
    </span>
  </div>
</div>
```

- [ ] **Step 3: Add account card styles**

In `frontend/src/app/pages/home/home.component.scss`, add:

```scss
.account-strip {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
  gap: 16px;
}

.acct-card {
  background: $surface;
  border: 1px solid $ring;
  border-radius: 12px;
  padding: 18px 20px;
  display: flex;
  flex-direction: column;
  gap: 6px;
}
.acct-label { font-size: 12px; color: $text-muted; text-transform: uppercase; letter-spacing: 0.05em; }
.acct-value { font-size: 20px; font-weight: 600; color: $text; }
.positive { color: $success; }
.negative { color: $bearish; }

@media (max-width: 768px) {
  .account-strip { grid-template-columns: 1fr; }
}
```

- [ ] **Step 4: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds.

- [ ] **Step 5: Commit**

```bash
git add frontend/src/app/pages/home/
git commit -m "feat: add Robinhood account value card to home dashboard"
```

---

Plan complete and saved to `docs/superpowers/plans/2026-08-10-robinhood-portfolio-dashboard.md`. Two execution options:

**1. Subagent-Driven (recommended)** - I dispatch a fresh subagent per task, review between tasks, fast iteration

**2. Inline Execution** - Execute tasks in this session using executing-plans, batch execution with checkpoints

Which approach?