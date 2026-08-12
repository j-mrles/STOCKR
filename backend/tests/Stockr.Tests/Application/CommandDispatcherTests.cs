using Moq;
using Stockr.Application.Auth.Login;
using Stockr.Application.Common.Cqrs;

namespace Stockr.Tests.Application;

public class CommandDispatcherTests
{
    [Fact]
    public async Task DispatchAsync_RegisteredHandler_CallsHandler()
    {
        var expectedResult = new LoginResult(true, "token123", null);
        var handlerMock = new Mock<ICommandHandler<LoginCommand, LoginResult>>();
        handlerMock
            .Setup(h => h.HandleAsync(It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        var serviceProviderMock = new Mock<IServiceProvider>();
        serviceProviderMock
            .Setup(sp => sp.GetService(typeof(ICommandHandler<LoginCommand, LoginResult>)))
            .Returns(handlerMock.Object);

        var dispatcher = new CommandDispatcher(serviceProviderMock.Object);
        var result = await dispatcher.DispatchAsync<LoginCommand, LoginResult>(
            new LoginCommand("user", "pass"));

        Assert.True(result.IsAuthenticated);
        Assert.Equal("token123", result.Token);
    }

    [Fact]
    public async Task DispatchAsync_NoHandler_ThrowsInvalidOperationException()
    {
        var serviceProviderMock = new Mock<IServiceProvider>();
        serviceProviderMock
            .Setup(sp => sp.GetService(It.IsAny<Type>()))
            .Returns(null!);

        var dispatcher = new CommandDispatcher(serviceProviderMock.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dispatcher.DispatchAsync<LoginCommand, LoginResult>(
                new LoginCommand("user", "pass")));
    }

    [Fact]
    public async Task DispatchAsync_NullCommand_ThrowsArgumentNullException()
    {
        var serviceProviderMock = new Mock<IServiceProvider>();
        var dispatcher = new CommandDispatcher(serviceProviderMock.Object);

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => dispatcher.DispatchAsync<LoginCommand, LoginResult>(null!));
    }

    [Fact]
    public void Constructor_NullServiceProvider_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new CommandDispatcher(null!));
    }
}
