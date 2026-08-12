using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Stockr.Api.Contracts.Auth;
using Stockr.Api.Controllers;
using Stockr.Application.Auth.Login;
using Stockr.Application.Common.Cqrs;

namespace Stockr.Tests.Api;

public class AuthControllerTests
{
    private readonly Mock<ICommandDispatcher> _dispatcherMock;
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _dispatcherMock = new Mock<ICommandDispatcher>();
        var loggerMock = new Mock<ILogger<AuthController>>();
        _controller = new AuthController(_dispatcherMock.Object, loggerMock.Object);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsOkWithToken()
    {
        _dispatcherMock
            .Setup(d => d.DispatchAsync<LoginCommand, LoginResult>(
                It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoginResult(true, "abc123", null));

        var result = await _controller.Login(
            new LoginRequest { Username = "user", Password = "pass" },
            CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<LoginResponse>(okResult.Value);
        Assert.True(response.IsAuthenticated);
        Assert.Equal("abc123", response.Token);
    }

    [Fact]
    public async Task Login_InvalidCredentials_ReturnsUnauthorized()
    {
        _dispatcherMock
            .Setup(d => d.DispatchAsync<LoginCommand, LoginResult>(
                It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LoginResult(false, null, "Invalid credentials."));

        var result = await _controller.Login(
            new LoginRequest { Username = "bad", Password = "bad" },
            CancellationToken.None);

        var unauthorizedResult = Assert.IsType<UnauthorizedObjectResult>(result.Result);
        var response = Assert.IsType<LoginResponse>(unauthorizedResult.Value);
        Assert.False(response.IsAuthenticated);
        Assert.Null(response.Token);
    }

    [Fact]
    public async Task Login_NullRequest_ReturnsBadRequest()
    {
        var result = await _controller.Login(null!, CancellationToken.None);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<LoginResponse>(badRequestResult.Value);
        Assert.False(response.IsAuthenticated);
        Assert.Contains("required", response.Message!);
    }

    [Fact]
    public async Task Login_DispatcherThrows_Returns500()
    {
        _dispatcherMock
            .Setup(d => d.DispatchAsync<LoginCommand, LoginResult>(
                It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("DB down"));

        var result = await _controller.Login(
            new LoginRequest { Username = "user", Password = "pass" },
            CancellationToken.None);

        var statusResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusResult.StatusCode);
    }
}
