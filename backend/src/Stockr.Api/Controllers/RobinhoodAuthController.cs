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
        // Use X-Forwarded-Proto header if behind a reverse proxy (Render, etc.)
        var scheme = Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? Request.Scheme;
        if (scheme == "http" && !Request.Host.Host.Contains("localhost"))
            scheme = "https";
        var callbackUrl = $"{scheme}://{Request.Host}/api/robinhood/auth/callback";
        var authUrl = await _oauthService.GetAuthorizationUrlAsync(callbackUrl, cancellationToken);
        return Ok(new { url = authUrl });
    }

    [HttpGet("callback")]
    public async Task<ActionResult> Callback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error,
        [FromQuery(Name = "error_description")] string? errorDescription,
        CancellationToken cancellationToken)
    {
        Console.WriteLine($"OAuth callback hit — code: {(code is not null ? "present" : "null")}, state: {state}, error: {error}, errorDescription: {errorDescription}");

        if (error is not null)
        {
            Console.WriteLine($"OAuth error from Robinhood: {error} — {errorDescription}");
            return Redirect($"{_frontendConfig.Url}/portfolio?robinhood=failed&error={Uri.EscapeDataString(errorDescription ?? error)}");
        }

        if (code is null || state is null)
        {
            Console.WriteLine("OAuth callback missing code or state");
            return Redirect($"{_frontendConfig.Url}/portfolio?robinhood=failed&error=missing_params");
        }

        var success = await _oauthService.ExchangeCodeAsync(code, state, cancellationToken);
        Console.WriteLine($"OAuth token exchange result: {success}");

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
