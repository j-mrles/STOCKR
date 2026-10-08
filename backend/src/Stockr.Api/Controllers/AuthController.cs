using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;
using Stockr.Api.Contracts.Auth;
using Stockr.Application.Auth.Login;
using Stockr.Application.Auth.Register;
using Stockr.Application.Common.Cqrs;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly ICommandDispatcher _commandDispatcher;
    private readonly ILogger<AuthController> _logger;

    public AuthController(ICommandDispatcher commandDispatcher, ILogger<AuthController> logger)
    {
        _commandDispatcher = commandDispatcher ?? throw new ArgumentNullException(nameof(commandDispatcher));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Authenticates a user and returns a JWT token
    /// </summary>
    /// <param name="request">Login credentials</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Authentication result with token</returns>
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest(new LoginResponse(false, null, "Request payload is required."));
        }

        try
        {
            var command = new LoginCommand(request.Username, request.Password);

            var result = await _commandDispatcher.DispatchAsync<LoginCommand, LoginResult>(
                command,
                cancellationToken);

            if (!result.IsAuthenticated)
            {
                return Unauthorized(new LoginResponse(false, null, result.Message ?? "Invalid credentials."));
            }

            return Ok(new LoginResponse(true, result.Token, null));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error during login.");
            // Return a safe error message (details are in logs)
            return StatusCode(StatusCodes.Status500InternalServerError,
                new LoginResponse(false, null, "Login service unavailable. Please try again."));
        }
    }

    /// <summary>Registers a new user and returns a JWT token</summary>
    [HttpPost("register")]
    [EnableRateLimiting("login")]
    [ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegisterResponse>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
            return BadRequest(new RegisterResponse(false, null, "Request payload is required."));

        try
        {
            var command = new RegisterCommand(
                request.Username, request.Email, request.Password);

            var result = await _commandDispatcher
                .DispatchAsync<RegisterCommand, RegisterResult>(command, cancellationToken);

            if (!result.IsSuccess)
                return Conflict(new RegisterResponse(false, null, result.Message));

            return Ok(new RegisterResponse(true, result.Token, null));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error during registration.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new RegisterResponse(false, null, "Registration service unavailable. Please try again."));
        }
    }
}

