using Moq;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Auth.Login;

namespace Stockr.Tests.Application;

public class LoginCommandHandlerTests
{
    private readonly Mock<IUserCredentialValidator> _validatorMock;
    private readonly LoginCommandHandler _handler;

    public LoginCommandHandlerTests()
    {
        _validatorMock = new Mock<IUserCredentialValidator>();
        _handler = new LoginCommandHandler(_validatorMock.Object);
    }

    [Fact]
    public async Task HandleAsync_ValidCredentials_ReturnsAuthenticatedWithToken()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync("jmrles", "123", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _handler.HandleAsync(new LoginCommand("jmrles", "123"));

        Assert.True(result.IsAuthenticated);
        Assert.NotNull(result.Token);
        Assert.Null(result.Message);
    }

    [Fact]
    public async Task HandleAsync_InvalidCredentials_ReturnsNotAuthenticated()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync("wrong", "bad", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _handler.HandleAsync(new LoginCommand("wrong", "bad"));

        Assert.False(result.IsAuthenticated);
        Assert.Null(result.Token);
        Assert.Equal("Invalid credentials.", result.Message);
    }

    [Fact]
    public async Task HandleAsync_TokenIsBase64Encoded()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _handler.HandleAsync(new LoginCommand("testuser", "pass"));

        Assert.NotNull(result.Token);
        var decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(result.Token));
        Assert.StartsWith("testuser:", decoded);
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
        Assert.Throws<ArgumentNullException>(() => new LoginCommandHandler(null!));
    }
}
