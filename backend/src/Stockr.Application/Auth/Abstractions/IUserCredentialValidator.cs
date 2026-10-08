namespace Stockr.Application.Auth.Abstractions;

public interface IUserCredentialValidator
{
    /// <summary>
    /// Validates credentials. Returns user info on success, null on failure.
    /// </summary>
    Task<UserValidationResult?> ValidateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default);
}
