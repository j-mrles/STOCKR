using Stockr.Domain.Users;

namespace Stockr.Application.Auth.Abstractions;

public interface IUserRepository
{
    Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);
    /// <summary>Accepts plain-text password. Hashing is the repository's responsibility.</summary>
    Task<User> CreateAsync(string username, string email, string password, CancellationToken ct = default);
}
