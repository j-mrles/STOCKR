using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Stockr.Application.Auth.Abstractions;
using Stockr.Domain.Robinhood;
using Stockr.Infrastructure.Data;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/robinhood/auth")]
[Authorize]
public class RobinhoodAuthController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly StockrDbContext _dbContext;
    private readonly ICurrentUserService _currentUser;
    private readonly string _authServiceUrl;
    private readonly ILogger<RobinhoodAuthController> _logger;

    public RobinhoodAuthController(IHttpClientFactory httpClientFactory, StockrDbContext dbContext, ICurrentUserService currentUser, IConfiguration configuration, ILogger<RobinhoodAuthController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _dbContext = dbContext;
        _currentUser = currentUser;
        _authServiceUrl = configuration["RobinhoodAuthService:Url"]
            ?? Environment.GetEnvironmentVariable("ROBINHOOD_AUTH_SERVICE_URL")
            ?? "http://localhost:8000";
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult> Login([FromBody] RobinhoodLoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { error = "Username and password are required." });

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromMinutes(3); // robin_stocks may take time for device approval
            var payload = new { username = request.Username, password = request.Password, mfa_code = (string?)null };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await client.PostAsync($"{_authServiceUrl}/auth/login", content, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            var result = JsonSerializer.Deserialize<JsonElement>(json);

            var success = result.TryGetProperty("success", out var s) && s.GetBoolean();

            if (success)
            {
                var accessToken = result.TryGetProperty("access_token", out var at) ? at.GetString() ?? "" : "";
                var refreshToken = result.TryGetProperty("refresh_token", out var rt) ? rt.GetString() ?? "" : "";
                var expiresIn = result.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 86400;

                if (string.IsNullOrEmpty(accessToken))
                {
                    success = false;
                }
                else
                {
                    await StoreTokenAsync(accessToken, refreshToken, expiresIn, ct);
                }
            }

            return Ok(new
            {
                success,
                mfaRequired = result.TryGetProperty("mfa_required", out var mfa) && mfa.GetBoolean(),
                mfaType = result.TryGetProperty("mfa_type", out var mt) ? mt.GetString() : null,
                message = result.TryGetProperty("message", out var msg) ? msg.GetString() : null
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Robinhood auth service login error");
            return Ok(new { success = false, message = "Auth service unavailable. Make sure the auth service is running." });
        }
    }

    [HttpPost("mfa")]
    [AllowAnonymous]
    public async Task<ActionResult> SubmitMfa([FromBody] RobinhoodMfaRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password) || string.IsNullOrWhiteSpace(request.MfaCode))
            return BadRequest(new { error = "Username, password, and MFA code are required." });

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromMinutes(3);
            var payload = new { username = request.Username, password = request.Password, mfa_code = request.MfaCode };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await client.PostAsync($"{_authServiceUrl}/auth/login", content, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            var result = JsonSerializer.Deserialize<JsonElement>(json);

            var success = result.TryGetProperty("success", out var s) && s.GetBoolean();

            if (success)
            {
                var accessToken = result.TryGetProperty("access_token", out var at) ? at.GetString() ?? "" : "";
                var refreshToken = result.TryGetProperty("refresh_token", out var rt) ? rt.GetString() ?? "" : "";
                var expiresIn = result.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 86400;

                if (string.IsNullOrEmpty(accessToken))
                {
                    success = false;
                }
                else
                {
                    await StoreTokenAsync(accessToken, refreshToken, expiresIn, ct);
                }
            }

            return Ok(new
            {
                success,
                message = result.TryGetProperty("message", out var msg) ? msg.GetString() : null
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Robinhood auth service MFA submission error");
            return Ok(new { success = false, message = "Auth service unavailable." });
        }
    }

    [HttpGet("status")]
    public async Task<ActionResult> Status(CancellationToken ct)
    {
        var userId = _currentUser.GetUserId();
        var connected = await _dbContext.RobinhoodTokens
            .AnyAsync(t => t.UserId == userId && t.ExpiresAt > DateTime.UtcNow, ct);
        return Ok(new { connected });
    }

    [HttpDelete("disconnect")]
    public async Task<ActionResult> Disconnect(CancellationToken ct)
    {
        var userId = _currentUser.GetUserId();
        var tokens = await _dbContext.RobinhoodTokens.Where(t => t.UserId == userId).ToListAsync(ct);
        _dbContext.RobinhoodTokens.RemoveRange(tokens);
        await _dbContext.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task StoreTokenAsync(string accessToken, string refreshToken, int expiresIn, CancellationToken ct)
    {
        var userId = _currentUser.GetUserId();
        var existing = await _dbContext.RobinhoodTokens.FirstOrDefaultAsync(t => t.UserId == userId, ct);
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
        await _dbContext.SaveChangesAsync(ct);
    }

    public record RobinhoodLoginRequest(string Username, string Password);
    public record RobinhoodMfaRequest(string Username, string Password, string MfaCode);
}
