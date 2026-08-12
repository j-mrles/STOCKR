using Microsoft.AspNetCore.Mvc;
using Stockr.Infrastructure.Robinhood;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/robinhood/auth")]
public class RobinhoodAuthController : ControllerBase
{
    private readonly RobinhoodDirectApiClient _directClient;

    public RobinhoodAuthController(RobinhoodDirectApiClient directClient)
    {
        _directClient = directClient ?? throw new ArgumentNullException(nameof(directClient));
    }

    /// <summary>
    /// Login with Robinhood username and password.
    /// Returns success or MFA challenge requiring a code.
    /// </summary>
    [HttpPost("login")]
    public async Task<ActionResult> Login([FromBody] RobinhoodLoginRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { error = "Username and password are required." });

        var result = await _directClient.LoginAsync(request.Username, request.Password, ct);

        return Ok(new
        {
            success = result.Success,
            challengeType = result.ChallengeType,
            mfaType = result.MfaType,
            message = result.Message
        });
    }

    /// <summary>
    /// Submit MFA code to complete login.
    /// </summary>
    [HttpPost("mfa")]
    public async Task<ActionResult> SubmitMfa([FromBody] RobinhoodMfaRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password) || string.IsNullOrWhiteSpace(request.MfaCode))
            return BadRequest(new { error = "Username, password, and MFA code are required." });

        var result = await _directClient.SubmitMfaAsync(request.Username, request.Password, request.MfaCode, ct);

        return Ok(new
        {
            success = result.Success,
            message = result.Message
        });
    }

    [HttpGet("status")]
    public async Task<ActionResult> Status(CancellationToken ct)
    {
        var connected = await _directClient.IsConnectedAsync(ct);
        return Ok(new { connected });
    }

    [HttpDelete("disconnect")]
    public async Task<ActionResult> Disconnect(CancellationToken ct)
    {
        await _directClient.DisconnectAsync(ct);
        return NoContent();
    }

    public record RobinhoodLoginRequest(string Username, string Password);
    public record RobinhoodMfaRequest(string Username, string Password, string MfaCode);
}
