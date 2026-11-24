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
        var acceptedResult = Assert.IsType<AcceptedResult>(result);
        Assert.NotNull(acceptedResult.Value);
        var runId = acceptedResult.Value!.GetType().GetProperty("runId")?.GetValue(acceptedResult.Value);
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
        // Arrange — build a real ServiceProvider with InMemory DB and mocked IRecommendationService.
        // This avoids mocking IServiceScopeFactory / CreateAsyncScope() (an extension method that
        // cannot be set up with Moq), which caused the previous mock-only approach to silently
        // never invoke AnalyzeAsync.
        var dbName = Guid.NewGuid().ToString();

        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.AnalyzeAsync(1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Simulated failure for user 1"));
        mockService
            .Setup(s => s.AnalyzeAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Stockr.Domain.Trading.TradeRecommendation>)new List<Stockr.Domain.Trading.TradeRecommendation>());

        var services = new ServiceCollection();
        services.AddDbContext<StockrDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddSingleton<IRecommendationService>(mockService.Object);
        var sp = services.BuildServiceProvider();

        // Seed data via the real provider so it is visible inside scopes created from it
        await using (var seedScope = sp.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<StockrDbContext>();
            db.WatchlistItems.Add(new Stockr.Domain.Watchlist.WatchlistItem { Id = 1, UserId = 1, Symbol = "AAPL" });
            db.WatchlistItems.Add(new Stockr.Domain.Watchlist.WatchlistItem { Id = 2, UserId = 2, Symbol = "TSLA" });
            await db.SaveChangesAsync();
        }

        var scopeFactory = sp.GetRequiredService<IServiceScopeFactory>();

        var config = new Mock<IConfiguration>();
        config.Setup(c => c["CronSecret"]).Returns("test-secret-123");

        var logger = new Mock<ILogger<SignalsController>>();
        var controller = new SignalsController(scopeFactory, config.Object, logger.Object);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["X-Cron-Secret"] = "test-secret-123";
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        // Act — run triggers background task; use a TaskCompletionSource to synchronise instead
        // of a fixed delay so the test is not flaky on loaded CI runners (addresses WR-02).
        var pipelineDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        mockService
            .Setup(s => s.AnalyzeAsync(2, It.IsAny<CancellationToken>()))
            .Callback(() => pipelineDone.TrySetResult())
            .ReturnsAsync((IReadOnlyList<Stockr.Domain.Trading.TradeRecommendation>)new List<Stockr.Domain.Trading.TradeRecommendation>());

        var result = controller.Run();
        Assert.IsType<AcceptedResult>(result); // 202 accepted

        // Wait for the background task to reach user 2 (or time out after 5 s)
        await pipelineDone.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert — AnalyzeAsync called for user 2 despite user 1 throwing
        mockService.Verify(s => s.AnalyzeAsync(2, It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }
}
