using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Stockr.Api.Controllers;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Infrastructure.Data;

namespace Stockr.Tests.Api;

[Trait("Category", "Phase6")]
public class SignalsControllerTests
{
    private static SignalsController BuildController(
        Mock<IConfiguration>? configMock = null,
        Mock<IServiceScopeFactory>? scopeFactoryMock = null,
        string? headerSecret = null)
    {
        var config = configMock ?? new Mock<IConfiguration>();
        var scopeFactory = scopeFactoryMock ?? new Mock<IServiceScopeFactory>();
        var logger = new Mock<ILogger<SignalsController>>();

        var controller = new SignalsController(scopeFactory.Object, config.Object, logger.Object);

        var httpContext = new DefaultHttpContext();
        if (headerSecret != null)
        {
            httpContext.Request.Headers["X-Cron-Secret"] = headerSecret;
        }
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        return controller;
    }

    [Fact]
    public void Run_ValidSecret_Returns202Accepted()
    {
        // Arrange
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["CronSecret"]).Returns("test-secret-123");

        var controller = BuildController(configMock: config, headerSecret: "test-secret-123");

        // Act
        var result = controller.Run();

        // Assert
        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(202, objectResult.StatusCode);
        Assert.NotNull(objectResult.Value);
        var runId = objectResult.Value!.GetType().GetProperty("runId")?.GetValue(objectResult.Value);
        Assert.NotNull(runId);
        Assert.IsType<Guid>(runId);
        Assert.NotEqual(Guid.Empty, (Guid)runId);
    }

    [Fact]
    public void Run_MissingSecret_Returns401()
    {
        // Arrange
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["CronSecret"]).Returns("test-secret-123");

        // No X-Cron-Secret header
        var controller = BuildController(configMock: config, headerSecret: null);

        // Act
        var result = controller.Run();

        // Assert
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public void Run_WrongSecret_Returns401()
    {
        // Arrange
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["CronSecret"]).Returns("test-secret-123");

        var controller = BuildController(configMock: config, headerSecret: "wrong-value");

        // Act
        var result = controller.Run();

        // Assert
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public void Run_UnconfiguredSecret_Returns401()
    {
        // Arrange — config returns null, no CRON_SECRET env var
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["CronSecret"]).Returns((string?)null);

        // Ensure env var is not set for this test
        var originalEnv = Environment.GetEnvironmentVariable("CRON_SECRET");
        Environment.SetEnvironmentVariable("CRON_SECRET", null);

        try
        {
            var controller = BuildController(configMock: config, headerSecret: "any-value");

            // Act
            var result = controller.Run();

            // Assert
            Assert.IsType<UnauthorizedResult>(result);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CRON_SECRET", originalEnv);
        }
    }

    [Fact]
    public async Task RunPipeline_PerUserException_ContinuesProcessing()
    {
        // Arrange — set up InMemory StockrDbContext with two users
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        using var db = new StockrDbContext(options);
        db.WatchlistItems.Add(new Stockr.Domain.Watchlist.WatchlistItem { Id = 1, UserId = 1, Symbol = "AAPL" });
        db.WatchlistItems.Add(new Stockr.Domain.Watchlist.WatchlistItem { Id = 2, UserId = 2, Symbol = "TSLA" });
        await db.SaveChangesAsync();

        // Mock IRecommendationService: throws for userId 1, succeeds for userId 2
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.AnalyzeAsync(1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Simulated failure for user 1"));
        mockService
            .Setup(s => s.AnalyzeAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Stockr.Application.Recommendations.Dtos.TradeRecommendation>());

        // Set up scope factory to return scope with db + service
        var mockServiceProvider = new Mock<IServiceProvider>();
        mockServiceProvider
            .Setup(sp => sp.GetService(typeof(StockrDbContext)))
            .Returns(new StockrDbContext(options));
        mockServiceProvider
            .Setup(sp => sp.GetService(typeof(IRecommendationService)))
            .Returns(mockService.Object);

        var mockScope = new Mock<IServiceScope>();
        mockScope.Setup(s => s.ServiceProvider).Returns(mockServiceProvider.Object);

        var mockAsyncScope = new Mock<IAsyncDisposable>();

        var mockScopeFactory = new Mock<IServiceScopeFactory>();
        mockScopeFactory
            .Setup(f => f.CreateScope())
            .Returns(mockScope.Object);

        var config = new Mock<IConfiguration>();
        config.Setup(c => c["CronSecret"]).Returns("test-secret-123");

        var logger = new Mock<ILogger<SignalsController>>();
        var controller = new SignalsController(mockScopeFactory.Object, config.Object, logger.Object);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["X-Cron-Secret"] = "test-secret-123";
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        // Act — run triggers background task
        var result = controller.Run();
        Assert.IsType<ObjectResult>(result); // 202 accepted

        // Wait briefly for background task to run
        await Task.Delay(500);

        // Assert — AnalyzeAsync called for user 2 despite user 1 throwing
        mockService.Verify(s => s.AnalyzeAsync(2, It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }
}
