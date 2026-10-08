namespace Stockr.Application.Auth.Abstractions;

public sealed record UserValidationResult(int UserId, string Username);
