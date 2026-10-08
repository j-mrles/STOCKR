namespace Stockr.Application.Auth.Register;

public sealed record RegisterResult(bool IsSuccess, string? Token, string? Message);
