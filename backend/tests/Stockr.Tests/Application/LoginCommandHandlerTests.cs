using Moq;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Auth.Login;

namespace Stockr.Tests.Application;

public class LoginCommandHandlerTests
{
    private readonly Mock<IUserCredentialValidator> _validatorMock = new();
    private readonly Mock<IJwtTokenService> _jwtMock = new();
    private readonly LoginCommandHandler _handler;

    public LoginCommandHandlerTests()
    {
        _handler = new LoginCommandHandler(_validatorMock.Object, _jwtMock.Object);
    }

    [Fact]
    public async Task HandleAsync_ValidCredentials_ReturnsAuthenticatedWithToken()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync("jmrles", "123", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserValidationResult(1, "jmrles"));
        _jwtMock
            .Setup(j => j.Generate(1, "jmrles"))
            .Returns("fake.jwt.token");

        var result = await _handler.HandleAsync(new LoginCommand("jmrles", "123"));

        Assert.True(result.IsAuthenticated);
        Assert.Equal("fake.jwt.token", result.Token);
        Assert.Null(result.Message);
    }

    [Fact]
    public async Task HandleAsync_InvalidCredentials_ReturnsNotAuthenticated()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync("wrong", "bad", It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserValidationResult?)null);

        var result = await _handler.HandleAsync(new LoginCommand("wrong", "bad"));

        Assert.False(result.IsAuthenticated);
        Assert.Null(result.Token);
        Assert.Equal("Invalid credentials.", result.Message);
    }

    [Fact]
    public async Task HandleAsync_NullCommand_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _handler.HandleAsync(null!));
    }

    [Fact]
    public void Constructor_NullValidator_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => new LoginCommandHandler(null!, _jwtMock.Object));
    }

    [Fact]
    public void Constructor_NullJwtService_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => new LoginCommandHandler(_validatorMock.Object, null!));
    }
}
