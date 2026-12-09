using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Domain.Robinhood;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Robinhood;

public class RobinhoodOAuthService : IRobinhoodOAuthService
{
    private readonly HttpClient _httpClient;
    private readonly StockrDbContext _dbContext;
    private readonly string _mcpUrl;
    private readonly ICurrentUserService _currentUser;

    public RobinhoodOAuthService(HttpClient httpClient, StockrDbContext dbContext, ICurrentUserService currentUser)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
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
            $"&resource={Uri.EscapeDataString(_mcpUrl)}" +
            $"&scope=internal";

        return url;
    }

    public async Task<bool> ExchangeCodeAsync(string code, string state, CancellationToken cancellationToken = default)
    {
        // Validate state and get code_verifier
        var authState = await _dbContext.RobinhoodAuthStates
            .FirstOrDefaultAsync(s => s.State == state && s.ExpiresAt > DateTime.UtcNow, cancellationToken);

        if (authState is null)
            return false;

        var userId = ResolveUserId();
        if (userId is null)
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

        // Store tokens (upsert for the signed-in user)
        var existing = await _dbContext.RobinhoodTokens
            .FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken);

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
                UserId = userId,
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
        var userId = ResolveUserId();
        if (userId is null)
            return false;

        var token = await _dbContext.RobinhoodTokens
            .FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken);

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
        var userId = ResolveUserId();
        if (userId is null)
            return null;

        var token = await _dbContext.RobinhoodTokens
            .FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken);

        if (token is null)
            return null;

        // If expired, try to refresh
        if (token.ExpiresAt <= DateTime.UtcNow)
        {
            var refreshed = await RefreshTokenAsync(cancellationToken);
            if (!refreshed) return null;
            // Re-read after refresh
            token = await _dbContext.RobinhoodTokens
                .FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken);
        }

        return token?.AccessToken;
    }

    public async Task<bool> IsConnectedAsync(CancellationToken cancellationToken = default)
    {
        var userId = ResolveUserId();
        if (userId is null)
            return false;

        return await _dbContext.RobinhoodTokens
            .AnyAsync(t => t.UserId == userId, cancellationToken);
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        var userId = ResolveUserId();
        if (userId is null)
            return;

        var tokens = await _dbContext.RobinhoodTokens
            .Where(t => t.UserId == userId)
            .ToListAsync(cancellationToken);
        _dbContext.RobinhoodTokens.RemoveRange(tokens);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    // --- Private helpers ---

    /// <summary>
    /// Tokens are keyed by the signed-in user's numeric id (same format as RobinhoodToken rows
    /// written by the robin_stocks login flow). Returns null for anonymous callers so no
    /// request can read or overwrite another user's token.
    /// </summary>
    private string? ResolveUserId()
    {
        var id = _currentUser.GetUserId();
        return int.TryParse(id, out var n) && n > 0 ? id : null;
    }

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
