using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Auth.Login;

public sealed class LoginCommandHandler : ICommandHandler<LoginCommand, LoginResult>
{
    private readonly IUserCredentialValidator _credentialValidator;
    private readonly IJwtTokenService _jwtTokenService;

    public LoginCommandHandler(
        IUserCredentialValidator credentialValidator,
        IJwtTokenService jwtTokenService)
    {
        ArgumentNullException.ThrowIfNull(credentialValidator);
        ArgumentNullException.ThrowIfNull(jwtTokenService);
        _credentialValidator = credentialValidator;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<LoginResult> HandleAsync(
        LoginCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await _credentialValidator.ValidateAsync(
            command.Username,
            command.Password,
            cancellationToken);

        if (user is null)
            return new LoginResult(false, null, "Invalid credentials.");

        var token = _jwtTokenService.Generate(user.UserId, user.Username);
        return new LoginResult(true, token, null);
    }
}
