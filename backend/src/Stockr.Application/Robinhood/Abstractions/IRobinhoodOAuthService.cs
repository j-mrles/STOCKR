namespace Stockr.Application.Robinhood.Abstractions;

public interface IRobinhoodOAuthService
{
    Task<string> GetAuthorizationUrlAsync(string redirectUri, CancellationToken cancellationToken = default);
    Task<bool> ExchangeCodeAsync(string code, string state, CancellationToken cancellationToken = default);
    Task<bool> RefreshTokenAsync(CancellationToken cancellationToken = default);
    Task<string?> GetValidTokenAsync(CancellationToken cancellationToken = default);
    Task<bool> IsConnectedAsync(CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
}
