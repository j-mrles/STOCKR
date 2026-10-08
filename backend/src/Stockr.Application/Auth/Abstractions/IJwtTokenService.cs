namespace Stockr.Application.Auth.Abstractions;

public interface IJwtTokenService
{
    string Generate(int userId, string username);
}
