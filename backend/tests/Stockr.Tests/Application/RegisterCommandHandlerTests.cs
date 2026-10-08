using Moq;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Auth.Register;
using Stockr.Domain.Users;

namespace Stockr.Tests.Application;

public class RegisterCommandHandlerTests
{
    private readonly Mock<IUserRepository> _repoMock = new();
    private readonly Mock<IJwtTokenService> _jwtMock = new();
    private readonly RegisterCommandHandler _handler;

    public RegisterCommandHandlerTests()
    {
        _handler = new RegisterCommandHandler(_repoMock.Object, _jwtMock.Object);
    }

    [Fact]
    public async Task HandleAsync_NewUser_ReturnsSuccessWithToken()
    {
        _repoMock.Setup(r => r.UsernameExistsAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repoMock.Setup(r => r.EmailExistsAsync("alice@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repoMock.Setup(r => r.CreateAsync("alice", "alice@example.com", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = 42, Username = "alice", Email = "alice@example.com", PasswordHash = "hash" });
        _jwtMock.Setup(j => j.Generate(42, "alice")).Returns("new.jwt.token");

        var result = await _handler.HandleAsync(new RegisterCommand("alice", "alice@example.com", "password123"));

        Assert.True(result.IsSuccess);
        Assert.Equal("new.jwt.token", result.Token);
        Assert.Null(result.Message);
    }

    [Fact]
    public async Task HandleAsync_DuplicateUsername_ReturnsFailure()
    {
        _repoMock.Setup(r => r.UsernameExistsAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _handler.HandleAsync(new RegisterCommand("alice", "alice@example.com", "password123"));

        Assert.False(result.IsSuccess);
        Assert.Null(result.Token);
        Assert.Equal("Username is already taken.", result.Message);
    }

    [Fact]
    public async Task HandleAsync_DuplicateEmail_ReturnsFailure()
    {
        _repoMock.Setup(r => r.UsernameExistsAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repoMock.Setup(r => r.EmailExistsAsync("alice@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _handler.HandleAsync(new RegisterCommand("alice", "alice@example.com", "password123"));

        Assert.False(result.IsSuccess);
        Assert.Null(result.Token);
        Assert.Equal("Email is already registered.", result.Message);
    }

    [Fact]
    public async Task HandleAsync_NullCommand_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _handler.HandleAsync(null!));
    }
}
