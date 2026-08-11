# Robinhood OAuth 2.1 — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add OAuth 2.1 authentication so STOCKR's production deployment can connect to Robinhood's MCP server without manual token management.

**Architecture:** The backend acts as an OAuth 2.1 public client with PKCE. It discovers Robinhood's auth server via RFC 9728/8414, redirects the user to Robinhood login, exchanges the auth code for tokens, stores them in SQLite, and uses them for MCP requests. The frontend provides "Connect Robinhood" UI on the Portfolio page and a Settings page for managing the connection.

**Tech Stack:** ASP.NET Core 9 (C#), EF Core 9 with SQLite, Angular 17, OAuth 2.1 with PKCE (S256), RFC 9728, RFC 8414, RFC 7591, RFC 8707

## Global Constraints

- Target framework: `net10.0`, EF Core 9.0.0, SQLite
- Domain entities: POCO classes in `Stockr.Domain`, namespace `Stockr.Domain.[Aggregate]`
- DbContext: `Stockr.Infrastructure.Data.StockrDbContext`, config in `OnModelCreating()`
- Migrations auto-apply on startup via `DatabaseSeeder.SeedAsync()` → `context.Database.MigrateAsync()`
- DI: services registered in `Stockr.Infrastructure.DependencyInjection.AddInfrastructure()`
- Backend JSON: camelCase (configured in Program.cs)
- Frontend: standalone components, `inject()` pattern, `APP_CONFIG` for API URL, Signals, OnPush
- SCSS tokens: `$bg: #000`, `$surface: #0a0a0a`, `$accent: #52a8ff`, `$success: #62c073`, `$bearish: #e5534b`, `$text-muted: #999`
- Frontend URL env var: `FRONTEND_URL`, defaults to `http://localhost:4200`
- Robinhood MCP endpoint: `https://agent.robinhood.com/mcp/trading`
- Fallback: if no DB token exists, `RobinhoodMcpClient` falls back to `ROBINHOOD_TOKEN` env var

---

### Task 1: Domain Entities + DbContext + Migration

**Files:**
- Create: `backend/src/Stockr.Domain/Robinhood/RobinhoodToken.cs`
- Create: `backend/src/Stockr.Domain/Robinhood/RobinhoodAuthState.cs`
- Create: `backend/src/Stockr.Domain/Robinhood/RobinhoodClientRegistration.cs`
- Modify: `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs`

**Interfaces:**
- Consumes: Nothing (foundation task)
- Produces: Three new DbSets on `StockrDbContext`: `RobinhoodTokens`, `RobinhoodAuthStates`, `RobinhoodClientRegistrations`

- [ ] **Step 1: Create RobinhoodToken entity**

Create `backend/src/Stockr.Domain/Robinhood/RobinhoodToken.cs`:

```csharp
namespace Stockr.Domain.Robinhood;

public class RobinhoodToken
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
```

- [ ] **Step 2: Create RobinhoodAuthState entity**

Create `backend/src/Stockr.Domain/Robinhood/RobinhoodAuthState.cs`:

```csharp
namespace Stockr.Domain.Robinhood;

public class RobinhoodAuthState
{
    public int Id { get; set; }
    public string State { get; set; } = string.Empty;
    public string CodeVerifier { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
}
```

- [ ] **Step 3: Create RobinhoodClientRegistration entity**

Create `backend/src/Stockr.Domain/Robinhood/RobinhoodClientRegistration.cs`:

```csharp
namespace Stockr.Domain.Robinhood;

public class RobinhoodClientRegistration
{
    public int Id { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string? ClientSecret { get; set; }
    public string AuthorizationServerUrl { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
```

- [ ] **Step 4: Add DbSets and entity config to StockrDbContext**

Read `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs` first. Add the using and three DbSets after the existing `Users` DbSet. Add entity configurations inside `OnModelCreating` after the existing User config.

Add using at top:
```csharp
using Stockr.Domain.Robinhood;
```

Add DbSets:
```csharp
public DbSet<RobinhoodToken> RobinhoodTokens { get; set; }
public DbSet<RobinhoodAuthState> RobinhoodAuthStates { get; set; }
public DbSet<RobinhoodClientRegistration> RobinhoodClientRegistrations { get; set; }
```

Add entity configuration inside `OnModelCreating`, after the User config block:
```csharp
modelBuilder.Entity<RobinhoodToken>(entity =>
{
    entity.ToTable("RobinhoodTokens");
    entity.HasKey(e => e.Id);
    entity.HasIndex(e => e.UserId);
    entity.Property(e => e.AccessToken).IsRequired();
    entity.Property(e => e.RefreshToken).IsRequired();
});

modelBuilder.Entity<RobinhoodAuthState>(entity =>
{
    entity.ToTable("RobinhoodAuthStates");
    entity.HasKey(e => e.Id);
    entity.HasIndex(e => e.State).IsUnique();
    entity.Property(e => e.State).IsRequired().HasMaxLength(128);
    entity.Property(e => e.CodeVerifier).IsRequired().HasMaxLength(128);
});

modelBuilder.Entity<RobinhoodClientRegistration>(entity =>
{
    entity.ToTable("RobinhoodClientRegistrations");
    entity.HasKey(e => e.Id);
    entity.Property(e => e.ClientId).IsRequired();
    entity.Property(e => e.AuthorizationServerUrl).IsRequired();
});
```

- [ ] **Step 5: Create the EF Core migration**

Run from the repo root:
```bash
cd backend && dotnet ef migrations add AddRobinhoodOAuth --project src/Stockr.Infrastructure --startup-project src/Stockr.Api
```

If `dotnet ef` is not installed:
```bash
dotnet tool install --global dotnet-ef
```

Expected: Migration files created in `backend/src/Stockr.Infrastructure/Migrations/`.

- [ ] **Step 6: Build and verify**

Run: `dotnet build backend/Stockr.sln`
Expected: Build succeeded with 0 errors.

- [ ] **Step 7: Commit**

```bash
git add backend/src/Stockr.Domain/Robinhood/ backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs backend/src/Stockr.Infrastructure/Migrations/
git commit -m "feat: add Robinhood OAuth entities and migration (Token, AuthState, ClientRegistration)"
```

---

### Task 2: OAuth Service (Discovery, PKCE, Token Exchange, Refresh)

**Files:**
- Create: `backend/src/Stockr.Application/Robinhood/Abstractions/IRobinhoodOAuthService.cs`
- Create: `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs`
- Modify: `backend/src/Stockr.Infrastructure/DependencyInjection.cs`

**Interfaces:**
- Consumes: `StockrDbContext` with `RobinhoodTokens`, `RobinhoodAuthStates`, `RobinhoodClientRegistrations` from Task 1
- Produces:
  - `IRobinhoodOAuthService.GetAuthorizationUrlAsync(string redirectUri, CancellationToken) → Task<string>`
  - `IRobinhoodOAuthService.ExchangeCodeAsync(string code, string state, CancellationToken) → Task<bool>`
  - `IRobinhoodOAuthService.RefreshTokenAsync(CancellationToken) → Task<bool>`
  - `IRobinhoodOAuthService.GetValidTokenAsync(CancellationToken) → Task<string?>`
  - `IRobinhoodOAuthService.IsConnectedAsync(CancellationToken) → Task<bool>`
  - `IRobinhoodOAuthService.DisconnectAsync(CancellationToken) → Task`

- [ ] **Step 1: Create the service interface**

Create `backend/src/Stockr.Application/Robinhood/Abstractions/IRobinhoodOAuthService.cs`:

```csharp
namespace Stockr.Application.Robinhood.Abstractions;

public interface IRobinhoodOAuthService
{
    Task<string> GetAuthorizationUrlAsync(string redirectUri, CancellationToken cancellationToken = default);
    Task<bool> ExchangeCodeAsync(string code, string state, CancellationToken cancellationToken = default);
    Task<bool> RefreshTokenAsync(CancellationToken cancellationToken = default);
    Task<string?> GetValidTokenAsync(CancellationToken cancellationToken = default);
    Task<bool> IsConnectedAsync(CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
}
```

- [ ] **Step 2: Implement the OAuth service**

Create `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs`:

```csharp
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Domain.Robinhood;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Robinhood;

public class RobinhoodOAuthService : IRobinhoodOAuthService
{
    private readonly HttpClient _httpClient;
    private readonly StockrDbContext _dbContext;
    private readonly string _mcpUrl;
    private const string DefaultUserId = "default";

    public RobinhoodOAuthService(HttpClient httpClient, StockrDbContext dbContext)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _mcpUrl = "https://agent.robinhood.com/mcp/trading";
    }

    public async Task<string> GetAuthorizationUrlAsync(string redirectUri, CancellationToken cancellationToken = default)
    {
        // Step 1: Discover authorization server
        var authServerMeta = await DiscoverAuthServerAsync(cancellationToken);

        // Step 2: Ensure we have a client registration
        var clientId = await EnsureClientRegistrationAsync(authServerMeta, redirectUri, cancellationToken);

        // Step 3: Generate PKCE parameters
        var codeVerifier = GenerateCodeVerifier();
        var codeChallenge = GenerateCodeChallenge(codeVerifier);
        var state = GenerateState();

        // Step 4: Store state + verifier for callback validation
        var authState = new RobinhoodAuthState
        {
            State = state,
            CodeVerifier = codeVerifier,
            RedirectUri = redirectUri,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(10)
        };
        _dbContext.RobinhoodAuthStates.Add(authState);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Step 5: Build authorization URL
        var authEndpoint = authServerMeta.GetProperty("authorization_endpoint").GetString()!;
        var url = $"{authEndpoint}" +
            $"?response_type=code" +
            $"&client_id={Uri.EscapeDataString(clientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
            $"&code_challenge={Uri.EscapeDataString(codeChallenge)}" +
            $"&code_challenge_method=S256" +
            $"&state={Uri.EscapeDataString(state)}" +
            $"&resource={Uri.EscapeDataString(_mcpUrl)}";

        return url;
    }

    public async Task<bool> ExchangeCodeAsync(string code, string state, CancellationToken cancellationToken = default)
    {
        // Validate state and get code_verifier
        var authState = await _dbContext.RobinhoodAuthStates
            .FirstOrDefaultAsync(s => s.State == state && s.ExpiresAt > DateTime.UtcNow, cancellationToken);

        if (authState is null)
            return false;

        var authServerMeta = await DiscoverAuthServerAsync(cancellationToken);
        var tokenEndpoint = authServerMeta.GetProperty("token_endpoint").GetString()!;
        var registration = await _dbContext.RobinhoodClientRegistrations.FirstAsync(cancellationToken);

        // Exchange code for tokens
        var tokenRequest = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = authState.RedirectUri,
            ["code_verifier"] = authState.CodeVerifier,
            ["client_id"] = registration.ClientId,
            ["resource"] = _mcpUrl
        };

        var response = await _httpClient.PostAsync(tokenEndpoint,
            new FormUrlEncodedContent(tokenRequest), cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"Token exchange failed: {response.StatusCode} — {await response.Content.ReadAsStringAsync(cancellationToken)}");
            return false;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var tokenResponse = JsonSerializer.Deserialize<JsonElement>(json);

        var accessToken = tokenResponse.GetProperty("access_token").GetString()!;
        var refreshToken = tokenResponse.TryGetProperty("refresh_token", out var rt) ? rt.GetString() ?? "" : "";
        var expiresIn = tokenResponse.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 3600;

        // Store tokens (upsert for the default user)
        var existing = await _dbContext.RobinhoodTokens
            .FirstOrDefaultAsync(t => t.UserId == DefaultUserId, cancellationToken);

        if (existing is not null)
        {
            existing.AccessToken = accessToken;
            existing.RefreshToken = refreshToken;
            existing.ExpiresAt = DateTime.UtcNow.AddSeconds(expiresIn);
            existing.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            _dbContext.RobinhoodTokens.Add(new RobinhoodToken
            {
                UserId = DefaultUserId,
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                ExpiresAt = DateTime.UtcNow.AddSeconds(expiresIn),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        // Clean up used auth state
        _dbContext.RobinhoodAuthStates.Remove(authState);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> RefreshTokenAsync(CancellationToken cancellationToken = default)
    {
        var token = await _dbContext.RobinhoodTokens
            .FirstOrDefaultAsync(t => t.UserId == DefaultUserId, cancellationToken);

        if (token is null || string.IsNullOrEmpty(token.RefreshToken))
            return false;

        var authServerMeta = await DiscoverAuthServerAsync(cancellationToken);
        var tokenEndpoint = authServerMeta.GetProperty("token_endpoint").GetString()!;
        var registration = await _dbContext.RobinhoodClientRegistrations.FirstOrDefaultAsync(cancellationToken);

        if (registration is null)
            return false;

        var refreshRequest = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = token.RefreshToken,
            ["client_id"] = registration.ClientId,
            ["resource"] = _mcpUrl
        };

        var response = await _httpClient.PostAsync(tokenEndpoint,
            new FormUrlEncodedContent(refreshRequest), cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"Token refresh failed: {response.StatusCode}");
            return false;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var tokenResponse = JsonSerializer.Deserialize<JsonElement>(json);

        token.AccessToken = tokenResponse.GetProperty("access_token").GetString()!;
        if (tokenResponse.TryGetProperty("refresh_token", out var newRt))
            token.RefreshToken = newRt.GetString() ?? token.RefreshToken;
        var expiresIn = tokenResponse.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 3600;
        token.ExpiresAt = DateTime.UtcNow.AddSeconds(expiresIn);
        token.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<string?> GetValidTokenAsync(CancellationToken cancellationToken = default)
    {
        var token = await _dbContext.RobinhoodTokens
            .FirstOrDefaultAsync(t => t.UserId == DefaultUserId, cancellationToken);

        if (token is null)
            return null;

        // If expired, try to refresh
        if (token.ExpiresAt <= DateTime.UtcNow)
        {
            var refreshed = await RefreshTokenAsync(cancellationToken);
            if (!refreshed) return null;
            // Re-read after refresh
            token = await _dbContext.RobinhoodTokens
                .FirstOrDefaultAsync(t => t.UserId == DefaultUserId, cancellationToken);
        }

        return token?.AccessToken;
    }

    public async Task<bool> IsConnectedAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.RobinhoodTokens
            .AnyAsync(t => t.UserId == DefaultUserId, cancellationToken);
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        var tokens = await _dbContext.RobinhoodTokens
            .Where(t => t.UserId == DefaultUserId)
            .ToListAsync(cancellationToken);
        _dbContext.RobinhoodTokens.RemoveRange(tokens);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    // --- Private helpers ---

    private async Task<JsonElement> DiscoverAuthServerAsync(CancellationToken cancellationToken)
    {
        // Step 1: Try RFC 9728 — Protected Resource Metadata
        try
        {
            var resourceMetaUrl = new Uri(new Uri(_mcpUrl), "/.well-known/oauth-protected-resource");
            var resourceMeta = await FetchJsonAsync(resourceMetaUrl.ToString(), cancellationToken);
            if (resourceMeta.TryGetProperty("authorization_servers", out var servers) && servers.GetArrayLength() > 0)
            {
                var authServerUrl = servers[0].GetString()!;
                var wellKnownUrl = $"{authServerUrl.TrimEnd('/')}/.well-known/oauth-authorization-server";
                return await FetchJsonAsync(wellKnownUrl, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"RFC 9728 discovery failed, trying fallback: {ex.Message}");
        }

        // Step 2: Try sending an unauthenticated request and parsing WWW-Authenticate
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Post, _mcpUrl)
            {
                Content = new StringContent("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{}}", Encoding.UTF8, "application/json")
            };
            var response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized &&
                response.Headers.WwwAuthenticate.Any())
            {
                var wwwAuth = response.Headers.WwwAuthenticate.ToString();
                // Parse resource_metadata URL from WWW-Authenticate
                var resourceMetaMatch = System.Text.RegularExpressions.Regex.Match(wwwAuth, @"resource_metadata=""([^""]+)""");
                if (resourceMetaMatch.Success)
                {
                    var resourceMeta = await FetchJsonAsync(resourceMetaMatch.Groups[1].Value, cancellationToken);
                    if (resourceMeta.TryGetProperty("authorization_servers", out var servers2) && servers2.GetArrayLength() > 0)
                    {
                        var authServerUrl = servers2[0].GetString()!;
                        var wellKnownUrl = $"{authServerUrl.TrimEnd('/')}/.well-known/oauth-authorization-server";
                        return await FetchJsonAsync(wellKnownUrl, cancellationToken);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"WWW-Authenticate discovery failed: {ex.Message}");
        }

        // Step 3: Fallback — try well-known on the MCP host directly
        var fallbackUrl = "https://agent.robinhood.com/.well-known/oauth-authorization-server";
        return await FetchJsonAsync(fallbackUrl, cancellationToken);
    }

    private async Task<string> EnsureClientRegistrationAsync(JsonElement authServerMeta, string redirectUri, CancellationToken cancellationToken)
    {
        // Check for existing registration
        var existing = await _dbContext.RobinhoodClientRegistrations.FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
            return existing.ClientId;

        // Try dynamic client registration (RFC 7591)
        if (authServerMeta.TryGetProperty("registration_endpoint", out var regEndpointEl))
        {
            var regEndpoint = regEndpointEl.GetString()!;
            var regRequest = new
            {
                client_name = "STOCKR",
                redirect_uris = new[] { redirectUri },
                grant_types = new[] { "authorization_code", "refresh_token" },
                response_types = new[] { "code" },
                token_endpoint_auth_method = "none"
            };

            var content = new StringContent(JsonSerializer.Serialize(regRequest), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(regEndpoint, content, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                var regResponse = JsonSerializer.Deserialize<JsonElement>(json);

                var clientId = regResponse.GetProperty("client_id").GetString()!;
                var clientSecret = regResponse.TryGetProperty("client_secret", out var cs) ? cs.GetString() : null;

                var registration = new RobinhoodClientRegistration
                {
                    ClientId = clientId,
                    ClientSecret = clientSecret,
                    AuthorizationServerUrl = authServerMeta.TryGetProperty("issuer", out var issuer)
                        ? issuer.GetString() ?? "" : "",
                    CreatedAt = DateTime.UtcNow
                };

                _dbContext.RobinhoodClientRegistrations.Add(registration);
                await _dbContext.SaveChangesAsync(cancellationToken);

                return clientId;
            }
        }

        throw new InvalidOperationException(
            "Could not register STOCKR as an OAuth client with Robinhood. " +
            "Dynamic client registration failed or is not supported. " +
            "You may need to register manually and set a ROBINHOOD_CLIENT_ID environment variable.");
    }

    private async Task<JsonElement> FetchJsonAsync(string url, CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<JsonElement>(json);
    }

    private static string GenerateCodeVerifier()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string GenerateCodeChallenge(string codeVerifier)
    {
        var bytes = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string GenerateState()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    }
}
```

- [ ] **Step 3: Register in DI**

Read `backend/src/Stockr.Infrastructure/DependencyInjection.cs` first. Add after the existing `AddHttpClient<IRobinhoodService, RobinhoodMcpClient>()` line:

```csharp
using Stockr.Application.Robinhood.Abstractions;
// (IRobinhoodService using is already present from Phase 1)

services.AddHttpClient<IRobinhoodOAuthService, RobinhoodOAuthService>();
```

- [ ] **Step 4: Build and verify**

Run: `dotnet build backend/Stockr.sln`
Expected: Build succeeded with 0 errors.

- [ ] **Step 5: Commit**

```bash
git add backend/src/Stockr.Application/Robinhood/Abstractions/IRobinhoodOAuthService.cs backend/src/Stockr.Infrastructure/Robinhood/RobinhoodOAuthService.cs backend/src/Stockr.Infrastructure/DependencyInjection.cs
git commit -m "feat: add RobinhoodOAuthService with discovery, PKCE, token exchange, and refresh"
```

---

### Task 3: Auth Controller + MCP Client Token Integration

**Files:**
- Create: `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs`
- Modify: `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodMcpClient.cs`
- Modify: `backend/src/Stockr.Api/Program.cs`

**Interfaces:**
- Consumes: `IRobinhoodOAuthService` from Task 2, `StockrDbContext` from Task 1
- Produces:
  - `GET /api/robinhood/auth/login` → `{ url: string }`
  - `GET /api/robinhood/auth/callback?code=X&state=Y` → redirects to frontend
  - `GET /api/robinhood/auth/status` → `{ connected: bool }`
  - `DELETE /api/robinhood/auth/disconnect` → 204

- [ ] **Step 1: Add FRONTEND_URL config to Program.cs**

Read `backend/src/Stockr.Api/Program.cs` first. Add after the `connectionString` variable declaration (around line 36):

```csharp
var frontendUrl = builder.Configuration["FrontendUrl"]
    ?? Environment.GetEnvironmentVariable("FRONTEND_URL")
    ?? "http://localhost:4200";
builder.Services.AddSingleton(new FrontendConfig(frontendUrl));
```

Add the record at the bottom of the file (or in a separate file if preferred — but keeping it simple here):

Add before `app.Run()`:
```csharp
public record FrontendConfig(string Url);
```

Actually, since `Program.cs` uses top-level statements, put the record in a new file. Create `backend/src/Stockr.Api/FrontendConfig.cs`:

```csharp
namespace Stockr.Api;

public record FrontendConfig(string Url);
```

And in Program.cs, add the registration:
```csharp
var frontendUrl = builder.Configuration["FrontendUrl"]
    ?? Environment.GetEnvironmentVariable("FRONTEND_URL")
    ?? "http://localhost:4200";
builder.Services.AddSingleton(new FrontendConfig(frontendUrl));
```

- [ ] **Step 2: Create RobinhoodAuthController**

Create `backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs`:

```csharp
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Robinhood.Abstractions;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/robinhood/auth")]
public class RobinhoodAuthController : ControllerBase
{
    private readonly IRobinhoodOAuthService _oauthService;
    private readonly FrontendConfig _frontendConfig;

    public RobinhoodAuthController(IRobinhoodOAuthService oauthService, FrontendConfig frontendConfig)
    {
        _oauthService = oauthService ?? throw new ArgumentNullException(nameof(oauthService));
        _frontendConfig = frontendConfig ?? throw new ArgumentNullException(nameof(frontendConfig));
    }

    [HttpGet("login")]
    public async Task<ActionResult> Login(CancellationToken cancellationToken)
    {
        var callbackUrl = $"{Request.Scheme}://{Request.Host}/api/robinhood/auth/callback";
        var authUrl = await _oauthService.GetAuthorizationUrlAsync(callbackUrl, cancellationToken);
        return Ok(new { url = authUrl });
    }

    [HttpGet("callback")]
    public async Task<ActionResult> Callback(
        [FromQuery] string code,
        [FromQuery] string state,
        CancellationToken cancellationToken)
    {
        var success = await _oauthService.ExchangeCodeAsync(code, state, cancellationToken);
        var redirectUrl = success
            ? $"{_frontendConfig.Url}/portfolio?robinhood=connected"
            : $"{_frontendConfig.Url}/portfolio?robinhood=failed";
        return Redirect(redirectUrl);
    }

    [HttpGet("status")]
    public async Task<ActionResult> Status(CancellationToken cancellationToken)
    {
        var connected = await _oauthService.IsConnectedAsync(cancellationToken);
        return Ok(new { connected });
    }

    [HttpDelete("disconnect")]
    public async Task<ActionResult> Disconnect(CancellationToken cancellationToken)
    {
        await _oauthService.DisconnectAsync(cancellationToken);
        return NoContent();
    }
}
```

- [ ] **Step 3: Update RobinhoodMcpClient to use DB tokens with env var fallback**

Read `backend/src/Stockr.Infrastructure/Robinhood/RobinhoodMcpClient.cs` first. Replace the constructor and token handling to use `IRobinhoodOAuthService` for token retrieval, falling back to the env var.

Replace the constructor and `_token` field:

Old:
```csharp
private readonly string _token;

public RobinhoodMcpClient(HttpClient httpClient, IConfiguration configuration)
{
    _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    _mcpUrl = "https://agent.robinhood.com/mcp/trading";
    _token = configuration["Robinhood:Token"]
        ?? Environment.GetEnvironmentVariable("ROBINHOOD_TOKEN")
        ?? throw new InvalidOperationException("ROBINHOOD_TOKEN is not configured.");
}
```

New:
```csharp
private readonly IRobinhoodOAuthService _oauthService;
private readonly string? _fallbackToken;

public RobinhoodMcpClient(HttpClient httpClient, IRobinhoodOAuthService oauthService, IConfiguration configuration)
{
    _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    _oauthService = oauthService ?? throw new ArgumentNullException(nameof(oauthService));
    _mcpUrl = "https://agent.robinhood.com/mcp/trading";
    _fallbackToken = configuration["Robinhood:Token"]
        ?? Environment.GetEnvironmentVariable("ROBINHOOD_TOKEN");
}
```

Add a private method to resolve the token:

```csharp
private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
{
    var dbToken = await _oauthService.GetValidTokenAsync(cancellationToken);
    if (dbToken is not null) return dbToken;
    if (_fallbackToken is not null) return _fallbackToken;
    throw new InvalidOperationException("No Robinhood token available. Connect via OAuth or set ROBINHOOD_TOKEN.");
}
```

In `SendRawAsync`, change the line:
```csharp
request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
```
to accept a token parameter. Update `SendRawAsync` signature to:
```csharp
private async Task<HttpResponseMessage> SendRawAsync(object payload, string? sessionId, string token, CancellationToken cancellationToken)
```
And use `token` instead of `_token`:
```csharp
request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
```

In `EnsureSessionAsync`, get the token and pass it:
```csharp
private async Task EnsureSessionAsync(CancellationToken cancellationToken)
{
    if (_sessionId is not null) return;

    var token = await GetTokenAsync(cancellationToken);
    // ... existing init request code ...
    var response = await SendRawAsync(initRequest, sessionId: null, token, cancellationToken);
    // ... rest stays the same
}
```

In `CallToolAsync`, get the token and pass it:
```csharp
var token = await GetTokenAsync(cancellationToken);
var response = await SendRawAsync(request, _sessionId, token, cancellationToken);
```

Add the using at top of the file:
```csharp
using Stockr.Application.Robinhood.Abstractions;
```

- [ ] **Step 4: Build and verify**

Run: `dotnet build backend/Stockr.sln`
Expected: Build succeeded with 0 errors.

- [ ] **Step 5: Commit**

```bash
git add backend/src/Stockr.Api/Controllers/RobinhoodAuthController.cs backend/src/Stockr.Api/FrontendConfig.cs backend/src/Stockr.Api/Program.cs backend/src/Stockr.Infrastructure/Robinhood/RobinhoodMcpClient.cs
git commit -m "feat: add OAuth auth controller and integrate DB tokens into MCP client"
```

---

### Task 4: Frontend Auth Service Methods + Settings Page

**Files:**
- Modify: `frontend/src/app/core/robinhood/robinhood.service.ts`
- Create: `frontend/src/app/pages/settings/settings.component.ts`
- Create: `frontend/src/app/pages/settings/settings.component.html`
- Create: `frontend/src/app/pages/settings/settings.component.scss`
- Modify: `frontend/src/app/app.routes.ts`
- Modify: `frontend/src/app/app.component.html`

**Interfaces:**
- Consumes: Backend endpoints from Task 3
- Produces: `RobinhoodService.getAuthStatus()`, `RobinhoodService.getLoginUrl()`, `RobinhoodService.disconnect()`, Settings page at `/settings`

- [ ] **Step 1: Add auth methods to RobinhoodService**

Read `frontend/src/app/core/robinhood/robinhood.service.ts` first. Add these 3 methods to the `RobinhoodService` class:

```typescript
getAuthStatus(): Observable<{ connected: boolean }> {
  return this.http.get<{ connected: boolean }>(`${this.config.apiUrl}/api/robinhood/auth/status`);
}

getLoginUrl(): Observable<{ url: string }> {
  return this.http.get<{ url: string }>(`${this.config.apiUrl}/api/robinhood/auth/login`);
}

disconnect(): Observable<void> {
  return this.http.delete<void>(`${this.config.apiUrl}/api/robinhood/auth/disconnect`);
}
```

- [ ] **Step 2: Create settings component TypeScript**

Create `frontend/src/app/pages/settings/settings.component.ts`:

```typescript
import { Component, inject, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RobinhoodService } from '../../core/robinhood/robinhood.service';

@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './settings.component.html',
  styleUrls: ['./settings.component.scss']
})
export class SettingsComponent implements OnInit {
  private readonly robinhoodService = inject(RobinhoodService);

  readonly isConnected = signal(false);
  readonly isLoading = signal(true);

  ngOnInit(): void {
    this.checkStatus();
  }

  private checkStatus(): void {
    this.robinhoodService.getAuthStatus().subscribe({
      next: (status) => {
        this.isConnected.set(status.connected);
        this.isLoading.set(false);
      },
      error: () => this.isLoading.set(false)
    });
  }

  connectRobinhood(): void {
    this.robinhoodService.getLoginUrl().subscribe({
      next: (response) => {
        window.location.href = response.url;
      },
      error: (err) => console.error('Failed to get login URL:', err)
    });
  }

  disconnectRobinhood(): void {
    this.robinhoodService.disconnect().subscribe({
      next: () => this.isConnected.set(false),
      error: (err) => console.error('Failed to disconnect:', err)
    });
  }
}
```

- [ ] **Step 3: Create settings template**

Create `frontend/src/app/pages/settings/settings.component.html`:

```html
<section class="settings-wrapper">
  <header class="page-header">
    <h1>Settings</h1>
    <p>Manage your account connections</p>
  </header>

  <div class="loading-state" *ngIf="isLoading()">
    <div class="spinner"></div>
    <p>Loading...</p>
  </div>

  <div class="settings-card" *ngIf="!isLoading()">
    <div class="card-header">
      <h2>Robinhood</h2>
      <span class="status-badge" [class.connected]="isConnected()" [class.disconnected]="!isConnected()">
        {{ isConnected() ? 'Connected' : 'Not Connected' }}
      </span>
    </div>
    <p class="card-desc">Connect your Robinhood account to view portfolio data, positions, and trade history in STOCKR.</p>
    <button
      class="action-btn"
      [class.connect]="!isConnected()"
      [class.disconnect]="isConnected()"
      (click)="isConnected() ? disconnectRobinhood() : connectRobinhood()"
    >
      {{ isConnected() ? 'Disconnect' : 'Connect Robinhood' }}
    </button>
  </div>
</section>
```

- [ ] **Step 4: Create settings styles**

Create `frontend/src/app/pages/settings/settings.component.scss`:

```scss
$bg: #000;
$surface: #0a0a0a;
$border: rgba(255, 255, 255, 0.08);
$text: #fff;
$text-muted: #999;
$accent: #52a8ff;
$success: #62c073;
$bearish: #e5534b;

.settings-wrapper {
  max-width: 800px;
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

.settings-card {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  padding: 24px;
}

.card-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 12px;
  h2 { font-size: 18px; font-weight: 600; color: $text; margin: 0; }
}

.status-badge {
  font-size: 12px;
  font-weight: 600;
  padding: 4px 12px;
  border-radius: 20px;
  text-transform: uppercase;
  letter-spacing: 0.05em;
  &.connected { background: rgba($success, 0.15); color: $success; }
  &.disconnected { background: rgba($text-muted, 0.15); color: $text-muted; }
}

.card-desc { font-size: 14px; color: $text-muted; margin: 0 0 20px; line-height: 1.5; }

.action-btn {
  padding: 10px 24px;
  border-radius: 8px;
  font-size: 14px;
  font-weight: 600;
  cursor: pointer;
  border: none;
  transition: opacity 0.2s;
  &:hover { opacity: 0.85; }
  &.connect { background: $accent; color: #fff; }
  &.disconnect { background: rgba($bearish, 0.15); color: $bearish; }
}
```

- [ ] **Step 5: Add settings route**

Read `frontend/src/app/app.routes.ts` first. Add the import and route. Add the import at top:

```typescript
import { SettingsComponent } from './pages/settings/settings.component';
```

Add the route before the wildcard `**` route:
```typescript
{
  path: 'settings',
  component: SettingsComponent,
  canActivate: [authGuard]
},
```

- [ ] **Step 6: Add Settings nav link**

Read `frontend/src/app/app.component.html` first. Find the nav links (Home, Analytics, News, Portfolio) and add a Settings link after Portfolio:

```html
<a routerLink="/settings" routerLinkActive="active">Settings</a>
```

- [ ] **Step 7: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds.

- [ ] **Step 8: Commit**

```bash
git add frontend/src/app/core/robinhood/robinhood.service.ts frontend/src/app/pages/settings/ frontend/src/app/app.routes.ts frontend/src/app/app.component.html
git commit -m "feat: add Settings page with Robinhood connect/disconnect and auth service methods"
```

---

### Task 5: Portfolio Page Connection Banner + Callback Handling

**Files:**
- Modify: `frontend/src/app/pages/portfolio/portfolio.component.ts`
- Modify: `frontend/src/app/pages/portfolio/portfolio.component.html`
- Modify: `frontend/src/app/pages/portfolio/portfolio.component.scss`

**Interfaces:**
- Consumes: `RobinhoodService.getAuthStatus()`, `RobinhoodService.getLoginUrl()` from Task 4
- Produces: Connection banner on portfolio page when not connected, callback query param handling

- [ ] **Step 1: Add auth check and callback handling to portfolio component**

Read `frontend/src/app/pages/portfolio/portfolio.component.ts` first. Add these changes:

Add import for `ActivatedRoute`:
```typescript
import { ActivatedRoute } from '@angular/router';
```

Add to class fields:
```typescript
private readonly route = inject(ActivatedRoute);
readonly isRobinhoodConnected = signal(false);
readonly connectionMessage = signal<string | null>(null);
```

Replace the `ngOnInit` method to check auth status first:
```typescript
ngOnInit(): void {
  // Check for OAuth callback result
  this.route.queryParams.subscribe(params => {
    if (params['robinhood'] === 'connected') {
      this.connectionMessage.set('Robinhood connected successfully!');
      setTimeout(() => this.connectionMessage.set(null), 5000);
    } else if (params['robinhood'] === 'failed') {
      this.connectionMessage.set('Failed to connect Robinhood. Please try again.');
      setTimeout(() => this.connectionMessage.set(null), 5000);
    }
  });

  // Check connection status, then load data
  this.robinhoodService.getAuthStatus().subscribe({
    next: (status) => {
      this.isRobinhoodConnected.set(status.connected);
      if (status.connected) {
        this.loadData();
        this.refreshSub = interval(30000).subscribe(() => this.loadData());
      } else {
        this.isLoading.set(false);
      }
    },
    error: () => {
      // If status check fails, try loading data anyway (env var token may be set)
      this.loadData();
      this.refreshSub = interval(30000).subscribe(() => this.loadData());
    }
  });
}
```

Add a connect method:
```typescript
connectRobinhood(): void {
  this.robinhoodService.getLoginUrl().subscribe({
    next: (response) => { window.location.href = response.url; },
    error: (err) => console.error('Failed to get login URL:', err)
  });
}
```

- [ ] **Step 2: Add connection banner to portfolio template**

Read `frontend/src/app/pages/portfolio/portfolio.component.html` first. Add after the `<header>` block and before the loading state:

```html
<!-- Connection Message -->
<div class="connection-message" *ngIf="connectionMessage() as msg"
     [class.success]="msg.includes('successfully')"
     [class.error]="msg.includes('Failed')">
  {{ msg }}
</div>

<!-- Not Connected Banner -->
<div class="connect-banner" *ngIf="!isLoading() && !isRobinhoodConnected()">
  <div class="banner-content">
    <h2>Connect Your Robinhood Account</h2>
    <p>Link your Robinhood account to see your real portfolio, positions, and trade history.</p>
    <button class="connect-btn" (click)="connectRobinhood()">Connect Robinhood</button>
  </div>
</div>
```

- [ ] **Step 3: Add banner styles to portfolio SCSS**

Read `frontend/src/app/pages/portfolio/portfolio.component.scss` first. Add at the end:

```scss
.connection-message {
  padding: 12px 20px;
  border-radius: 8px;
  font-size: 14px;
  font-weight: 500;
  &.success { background: rgba($success, 0.15); color: $success; }
  &.error { background: rgba($bearish, 0.15); color: $bearish; }
}

.connect-banner {
  background: $surface;
  border: 1px solid $border;
  border-radius: 12px;
  padding: 40px;
  text-align: center;
}

.banner-content {
  max-width: 400px;
  margin: 0 auto;
  h2 { font-size: 20px; font-weight: 600; color: $text; margin: 0 0 8px; }
  p { font-size: 14px; color: $text-muted; margin: 0 0 24px; line-height: 1.5; }
}

.connect-btn {
  padding: 12px 32px;
  background: $accent;
  color: #fff;
  border: none;
  border-radius: 8px;
  font-size: 14px;
  font-weight: 600;
  cursor: pointer;
  transition: opacity 0.2s;
  &:hover { opacity: 0.85; }
}
```

- [ ] **Step 4: Verify frontend compiles**

Run: `cd frontend && npx ng build --configuration production 2>&1 | tail -5`
Expected: Build succeeds.

- [ ] **Step 5: Commit**

```bash
git add frontend/src/app/pages/portfolio/
git commit -m "feat: add Robinhood connection banner and OAuth callback handling to portfolio page"
```
