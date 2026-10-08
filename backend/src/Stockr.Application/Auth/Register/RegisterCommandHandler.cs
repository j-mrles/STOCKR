using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Auth.Register;

public sealed class RegisterCommandHandler : ICommandHandler<RegisterCommand, RegisterResult>
{
    private readonly IUserRepository _userRepository;
    private readonly IJwtTokenService _jwtTokenService;

    public RegisterCommandHandler(IUserRepository userRepository, IJwtTokenService jwtTokenService)
    {
        ArgumentNullException.ThrowIfNull(userRepository);
        ArgumentNullException.ThrowIfNull(jwtTokenService);
        _userRepository = userRepository;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<RegisterResult> HandleAsync(
        RegisterCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await _userRepository.UsernameExistsAsync(command.Username, cancellationToken))
            return new RegisterResult(false, null, "Username is already taken.");

        if (await _userRepository.EmailExistsAsync(command.Email, cancellationToken))
            return new RegisterResult(false, null, "Email is already registered.");

        var user = await _userRepository.CreateAsync(
            command.Username, command.Email, command.Password, cancellationToken);

        var token = _jwtTokenService.Generate(user.Id, user.Username);
        return new RegisterResult(true, token, null);
    }
}
