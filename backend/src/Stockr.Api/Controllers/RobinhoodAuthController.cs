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
