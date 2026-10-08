using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Auth.Register;

public sealed record RegisterCommand(string Username, string Email, string Password)
    : ICommand<RegisterResult>;
