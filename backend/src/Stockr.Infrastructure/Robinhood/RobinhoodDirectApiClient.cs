using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Robinhood.Dtos;
using Stockr.Domain.Robinhood;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Robinhood;

/// <summary>
/// Authenticates with Robinhood's internal API (same as robin_stocks).
/// Uses username/password + MFA, gets a bearer token, calls internal endpoints.
/// </summary>
public class RobinhoodDirectApiClient
{
    private readonly HttpClient _httpClient;
    private readonly StockrDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private const string BaseUrl = "https://api.robinhood.com";
    private const string ClientId = "c82SH0WZOsabOXGP2sxqcj34FxkvfnWRZBKlBjFS";

    public RobinhoodDirectApiClient(HttpClient httpClient, StockrDbContext dbContext, ICurrentUserService currentUser)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    /// <summary>
    /// Step 1: Login with username + password. Returns either a token (success) or MFA challenge info.
    /// </summary>
    public async Task<LoginResult> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        // Reuse stored device token if retrying after device approval
        var stored = await _dbContext.RobinhoodAuthStates
            .FirstOrDefaultAsync(s => s.State == $"mfa_{username}" && s.ExpiresAt > DateTime.UtcNow, ct);
        var deviceToken = stored?.CodeVerifier ?? GenerateDeviceToken();

        var payload = new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["username"] = username,
            ["password"] = password,
            ["device_token"] = deviceToken,
            ["grant_type"] = "password",
            ["expires_in"] = "86400",
            ["scope"] = "internal",
            ["try_passkeys"] = "false",
            ["token_request_path"] = "/login",
            ["create_read_only_secondary_token"] = "true"
        };

        var response = await _httpClient.PostAsync($"{BaseUrl}/oauth2/token/",
            new FormUrlEncodedContent(payload), ct);

        var json = await response.Content.ReadAsStringAsync(ct);
        var result = JsonSerializer.Deserialize<JsonElement>(json);

        // Check if we got a token directly (no MFA, or device already approved on retry)
        if (result.TryGetProperty("access_token", out var accessToken))
        {
            await StoreTokenAsync(accessToken.GetString()!,
                result.TryGetProperty("refresh_token", out var rt) ? rt.GetString() ?? "" : "",
                result.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 86400, ct);

            // Clean up MFA state if it exists
            if (stored is not null)
            {
                _dbContext.RobinhoodAuthStates.Remove(stored);
                await _dbContext.SaveChangesAsync(ct);
            }

            return new LoginResult(true, null, null, "Logged in successfully.");
        }

        // Check for MFA challenge
        if (result.TryGetProperty("mfa_required", out var mfaRequired) && mfaRequired.GetBoolean())
        {
            var mfaType = result.TryGetProperty("mfa_type", out var mt) ? mt.GetString() : "sms";
            return new LoginResult(false, "mfa_required", mfaType,
                $"MFA code required. Check your {mfaType}.");
        }

        // Check for verification workflow (device approval / challenge)
        if (result.TryGetProperty("verification_workflow", out var workflow))
        {
            var workflowId = workflow.TryGetProperty("id", out var wfId) ? wfId.GetString() : null;
            // Store device token for MFA step
            await StoreDeviceTokenAsync(deviceToken, username, password, workflowId, ct);
            return new LoginResult(false, "verification_required", "device_approval",
                "Device verification required. Check your Robinhood app or SMS for a code.");
        }

        // Check for error
        var error = result.TryGetProperty("detail", out var detail) ? detail.GetString()
            : result.TryGetProperty("error", out var err) ? err.GetString()
            : "Login failed. Check your credentials.";

        return new LoginResult(false, "error", null, error);
    }

    /// <summary>
    /// Step 2: Submit MFA code to complete login.
    /// </summary>
    public async Task<LoginResult> SubmitMfaAsync(string username, string password, string mfaCode, CancellationToken ct = default)
    {
        // Retrieve stored device token
        var stored = await _dbContext.RobinhoodAuthStates
            .FirstOrDefaultAsync(s => s.State == $"mfa_{username}" && s.ExpiresAt > DateTime.UtcNow, ct);

        var deviceToken = stored?.CodeVerifier ?? GenerateDeviceToken();

        var payload = new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["username"] = username,
            ["password"] = password,
            ["device_token"] = deviceToken,
            ["grant_type"] = "password",
            ["expires_in"] = "86400",
            ["scope"] = "internal",
            ["mfa_code"] = mfaCode,
            ["try_passkeys"] = "false",
            ["token_request_path"] = "/login",
            ["create_read_only_secondary_token"] = "true"
        };

        var response = await _httpClient.PostAsync($"{BaseUrl}/oauth2/token/",
            new FormUrlEncodedContent(payload), ct);

        var json = await response.Content.ReadAsStringAsync(ct);
        var result = JsonSerializer.Deserialize<JsonElement>(json);

        if (result.TryGetProperty("access_token", out var accessToken))
        {
            await StoreTokenAsync(accessToken.GetString()!,
                result.TryGetProperty("refresh_token", out var rt) ? rt.GetString() ?? "" : "",
                result.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 86400, ct);

            // Clean up MFA state
            if (stored is not null)
            {
                _dbContext.RobinhoodAuthStates.Remove(stored);
                await _dbContext.SaveChangesAsync(ct);
            }

            return new LoginResult(true, null, null, "Logged in successfully.");
        }

        var error = result.TryGetProperty("detail", out var detail) ? detail.GetString()
            : "MFA verification failed. Check the code and try again.";

        return new LoginResult(false, "error", null, error);
    }

    /// <summary>
    /// Get portfolio using stored bearer token.
    /// </summary>
    public async Task<RobinhoodPortfolioDto?> GetPortfolioAsync(CancellationToken ct = default)
    {
        var token = await GetValidTokenAsync(ct);
        if (token is null) return null;

        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/portfolios/");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await _httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            var data = JsonSerializer.Deserialize<JsonElement>(json);

            // Portfolios endpoint returns a results array
            var results = data.TryGetProperty("results", out var r) ? r : data;
            var portfolio = results.ValueKind == JsonValueKind.Array && results.GetArrayLength() > 0
                ? results[0] : results;

            var equity = GetDouble(portfolio, "equity") ?? GetDouble(portfolio, "market_value") ?? 0;
            var prevClose = GetDouble(portfolio, "adjusted_equity_previous_close") ?? GetDouble(portfolio, "equity_previous_close") ?? equity;
            var dayChange = equity - prevClose;
            var dayChangePct = prevClose > 0 ? (dayChange / prevClose) * 100 : 0;

            // Get buying power from accounts
            var buyingPower = await GetBuyingPowerAsync(token, ct);

            return new RobinhoodPortfolioDto(equity, buyingPower, dayChange, dayChangePct);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching portfolio: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Get equity positions using stored bearer token.
    /// </summary>
    public async Task<IEnumerable<RobinhoodPositionDto>> GetPositionsAsync(CancellationToken ct = default)
    {
        var token = await GetValidTokenAsync(ct);
        if (token is null) return Enumerable.Empty<RobinhoodPositionDto>();

        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/positions/?nonzero=true");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await _httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            var data = JsonSerializer.Deserialize<JsonElement>(json);

            var positions = new List<RobinhoodPositionDto>();
            var results = data.TryGetProperty("results", out var r) ? r.EnumerateArray() : Enumerable.Empty<JsonElement>();

            foreach (var item in results)
            {
                var quantity = GetDouble(item, "quantity") ?? 0;
                if (quantity <= 0) continue;

                var avgCost = GetDouble(item, "average_buy_price") ?? 0;

                // Get instrument details (symbol) from instrument URL
                var instrumentUrl = item.TryGetProperty("instrument", out var inst) ? inst.GetString() : null;
                var symbol = instrumentUrl is not null ? await GetSymbolFromInstrumentAsync(instrumentUrl, token, ct) : "";

                // Get current price via quote
                var currentPrice = 0.0;
                if (!string.IsNullOrEmpty(symbol))
                {
                    currentPrice = await GetQuotePriceAsync(symbol, token, ct);
                }

                var totalValue = quantity * currentPrice;
                var totalCost = quantity * avgCost;
                var pnl = totalValue - totalCost;
                var pnlPercent = totalCost > 0 ? (pnl / totalCost) * 100 : 0;

                positions.Add(new RobinhoodPositionDto(
                    Symbol: symbol,
                    Quantity: quantity,
                    AverageCost: avgCost,
                    CurrentPrice: currentPrice,
                    TotalValue: totalValue,
                    PnL: pnl,
                    PnLPercent: pnlPercent,
                    DayChange: 0,
                    DayChangePercent: 0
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

    public async Task<bool> IsConnectedAsync(CancellationToken ct = default)
    {
        return await GetValidTokenAsync(ct) is not null;
    }

    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        var tokens = await _dbContext.RobinhoodTokens
            .Where(t => t.UserId == _currentUser.GetUserId())
            .ToListAsync(ct);
        _dbContext.RobinhoodTokens.RemoveRange(tokens);
        await _dbContext.SaveChangesAsync(ct);
    }

    // --- Private helpers ---

    private async Task<string?> GetValidTokenAsync(CancellationToken ct)
    {
        var token = await _dbContext.RobinhoodTokens
            .FirstOrDefaultAsync(t => t.UserId == _currentUser.GetUserId(), ct);

        if (token is null) return null;

        if (token.ExpiresAt <= DateTime.UtcNow)
        {
            // Try refresh
            var refreshed = await RefreshTokenAsync(token, ct);
            if (!refreshed) return null;
            token = await _dbContext.RobinhoodTokens
                .FirstOrDefaultAsync(t => t.UserId == _currentUser.GetUserId(), ct);
        }

        return token?.AccessToken;
    }

    private async Task<bool> RefreshTokenAsync(RobinhoodToken token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token.RefreshToken)) return false;

        var payload = new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = token.RefreshToken,
            ["scope"] = "internal"
        };

        try
        {
            var response = await _httpClient.PostAsync($"{BaseUrl}/oauth2/token/",
                new FormUrlEncodedContent(payload), ct);

            if (!response.IsSuccessStatusCode) return false;

            var json = await response.Content.ReadAsStringAsync(ct);
            var result = JsonSerializer.Deserialize<JsonElement>(json);

            if (!result.TryGetProperty("access_token", out var at)) return false;

            token.AccessToken = at.GetString()!;
            if (result.TryGetProperty("refresh_token", out var rt))
                token.RefreshToken = rt.GetString() ?? token.RefreshToken;
            var expiresIn = result.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 86400;
            token.ExpiresAt = DateTime.UtcNow.AddSeconds(expiresIn);
            token.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(ct);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task StoreTokenAsync(string accessToken, string refreshToken, int expiresIn, CancellationToken ct)
    {
        var existing = await _dbContext.RobinhoodTokens
            .FirstOrDefaultAsync(t => t.UserId == _currentUser.GetUserId(), ct);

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
                UserId = _currentUser.GetUserId(),
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                ExpiresAt = DateTime.UtcNow.AddSeconds(expiresIn),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task StoreDeviceTokenAsync(string deviceToken, string username, string password, string? workflowId, CancellationToken ct)
    {
        var existing = await _dbContext.RobinhoodAuthStates
            .FirstOrDefaultAsync(s => s.State == $"mfa_{username}", ct);

        if (existing is not null)
        {
            existing.CodeVerifier = deviceToken;
            existing.RedirectUri = workflowId ?? "";
            existing.CreatedAt = DateTime.UtcNow;
            existing.ExpiresAt = DateTime.UtcNow.AddMinutes(10);
        }
        else
        {
            _dbContext.RobinhoodAuthStates.Add(new RobinhoodAuthState
            {
                State = $"mfa_{username}",
                CodeVerifier = deviceToken,
                RedirectUri = workflowId ?? "",
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            });
        }

        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task<double> GetBuyingPowerAsync(string token, CancellationToken ct)
    {
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/accounts/");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await _httpClient.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            var data = JsonSerializer.Deserialize<JsonElement>(json);

            if (data.TryGetProperty("results", out var results) && results.GetArrayLength() > 0)
                return GetDouble(results[0], "buying_power") ?? 0;
        }
        catch { }
        return 0;
    }

    private readonly Dictionary<string, string> _instrumentCache = new();

    private async Task<string> GetSymbolFromInstrumentAsync(string instrumentUrl, string token, CancellationToken ct)
    {
        if (_instrumentCache.TryGetValue(instrumentUrl, out var cached)) return cached;

        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, instrumentUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await _httpClient.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            var data = JsonSerializer.Deserialize<JsonElement>(json);
            var symbol = data.TryGetProperty("symbol", out var s) ? s.GetString() ?? "" : "";
            _instrumentCache[instrumentUrl] = symbol;
            return symbol;
        }
        catch
        {
            return "";
        }
    }

    private async Task<double> GetQuotePriceAsync(string symbol, string token, CancellationToken ct)
    {
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/quotes/{symbol}/");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await _httpClient.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            var data = JsonSerializer.Deserialize<JsonElement>(json);
            return GetDouble(data, "last_trade_price") ?? GetDouble(data, "last_extended_hours_trade_price") ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private static string GenerateDeviceToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(16);
        return new Guid(bytes).ToString();
    }

    private static double? GetDouble(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number) return value.GetDouble();
        if (value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), out var parsed))
            return parsed;
        return null;
    }

    public record LoginResult(bool Success, string? ChallengeType, string? MfaType, string? Message);
}
