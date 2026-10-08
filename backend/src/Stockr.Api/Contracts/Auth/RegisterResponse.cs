namespace Stockr.Api.Contracts.Auth;

public sealed record RegisterResponse(bool IsSuccess, string? Token, string? Message);
