using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Stockr.Api.Controllers;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Signals;
using Stockr.Domain.Signals;
using Stockr.Domain.Trading;
using Stockr.Domain.Watchlist;
using Stockr.Infrastructure.Data;
using Stockr.Infrastructure.Signals;

namespace Stockr.Tests.Api;

[Trait("Category", "Phase6")]
public class SignalsControllerTests
{
    private const string Secret = "test-secret-123";

    private static readonly IReadOnlyList<TradeRecommendation> NoRecs = new List<TradeRecommendation>();

    /// <summary>Real DI container: InMemory DB + mocked IRecommendationService + real pipeline services.</summary>
    private sealed class Harness : IAsyncDisposable
    {
        public ServiceProvider Provider { get; }
        public Mock<IRecommendationService> Recommendations { get; } = new();
        public SignalPipelineRunService Runs => Provider.GetRequiredService<SignalPipelineRunService>();
        public SignalPipelineProcessor Processor => Provider.GetRequiredService<SignalPipelineProcessor>();
        public SignalPipelineWorker Worker => Provider.GetRequiredService<SignalPipelineWorker>();

        public Harness(int maxConcurrency = 2)
        {
            Recommendations
                .Setup(s => s.AnalyzeAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(NoRecs);

            var dbName = Guid.NewGuid().ToString();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<StockrDbContext>(o => o.UseInMemoryDatabase(dbName));
            services.AddScoped(_ => Recommendations.Object);
            services.AddSingleton(Options.Create(new SignalPipelineOptions { MaxConcurrency = maxConcurrency }));
            services.AddSingleton<SignalPipelineRunService>();
            services.AddSingleton<ISignalPipelineRunService>(sp => sp.GetRequiredService<SignalPipelineRunService>());
            services.AddSingleton<SignalPipelineProcessor>();
            services.AddSingleton<SignalPipelineWorker>();
            Provider = services.BuildServiceProvider();
        }

        public async Task SeedAsync(Action<StockrDbContext> seed)
        {
            await using var scope = Provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<StockrDbContext>();
            seed(db);
            await db.SaveChangesAsync();
        }

        public async Task<T> QueryAsync<T>(Func<StockrDbContext, Task<T>> query)
        {
            await using var scope = Provider.CreateAsyncScope();
            return await query(scope.ServiceProvider.GetRequiredService<StockrDbContext>());
        }

        public static void AddWatchlistUsers(StockrDbContext db, params int[] userIds)
        {
            foreach (var id in userIds)
                db.WatchlistItems.Add(new WatchlistItem { UserId = id, Symbol = "AAPL" });
        }

        public ValueTask DisposeAsync() => Provider.DisposeAsync();
    }

    private static SignalsController BuildController(
        ISignalPipelineRunService runs,
        string? configuredSecret = Secret,
        string? headerSecret = Secret)
    {
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["CronSecret"]).Returns(configuredSecret);

        var controller = new SignalsController(runs, config.Object, NullLogger<SignalsController>.Instance);

        var httpContext = new DefaultHttpContext();
        if (headerSecret != null)
            httpContext.Request.Headers["X-Cron-Secret"] = headerSecret;
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        return controller;
    }

    private static Guid RunIdOf(IActionResult result)
    {
        var accepted = Assert.IsType<AcceptedResult>(result);
        var runId = accepted.Value!.GetType().GetProperty("runId")?.GetValue(accepted.Value);
        return Assert.IsType<Guid>(runId);
    }

    // ---------- Auth ----------

    [Fact]
    public async Task Run_MissingSecret_Returns401()
    {
        var runs = new Mock<ISignalPipelineRunService>(MockBehavior.Strict);
        var result = await BuildController(runs.Object, headerSecret: null).Run();
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Run_WrongSecret_Returns401()
    {
        var runs = new Mock<ISignalPipelineRunService>(MockBehavior.Strict);
        var result = await BuildController(runs.Object, headerSecret: "wrong-value").Run();
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Run_UnconfiguredSecret_Returns401()
    {
        var originalEnv = Environment.GetEnvironmentVariable("CRON_SECRET");
        Environment.SetEnvironmentVariable("CRON_SECRET", null);
        try
        {
            var runs = new Mock<ISignalPipelineRunService>(MockBehavior.Strict);
            var result = await BuildController(runs.Object, configuredSecret: null, headerSecret: "any-value").Run();
            Assert.IsType<UnauthorizedResult>(result);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CRON_SECRET", originalEnv);
        }
    }

    [Fact]
    public async Task GetRun_WrongSecret_Returns401()
    {
        var runs = new Mock<ISignalPipelineRunService>(MockBehavior.Strict);
        var result = await BuildController(runs.Object, headerSecret: "wrong-value").GetRun(Guid.NewGuid());
        Assert.IsType<UnauthorizedResult>(result);
    }

    // ---------- Enqueue ----------

    [Fact]
    public async Task Run_ValidSecret_Returns202AndPersistsQueuedRun()
    {
        await using var h = new Harness();

        var result = await BuildController(h.Runs).Run();

        var runId = RunIdOf(result);
        Assert.NotEqual(Guid.Empty, runId);
        Assert.Equal($"/api/signals/runs/{runId}", ((AcceptedResult)result).Location);

        var row = await h.QueryAsync(db => db.PipelineRuns.SingleAsync());
        Assert.Equal(runId, row.Id);
        Assert.Equal(PipelineRunStatus.Queued, row.Status);
        Assert.Null(row.CompletedAt);

        // Handed to the worker's channel.
        Assert.True(h.Runs.Reader.TryRead(out var queued));
        Assert.Equal(runId, queued);
    }

    [Fact]
    public async Task Run_WhileRunActive_ReturnsExistingRunId_AndDoesNotCreateAnother()
    {
        await using var h = new Harness();
        var controller = BuildController(h.Runs);

        var firstId = RunIdOf(await controller.Run());

        // Simulate the worker having picked it up.
        await h.SeedAsync(db => db.PipelineRuns.Single(r => r.Id == firstId).Status = PipelineRunStatus.Running);

        var second = await controller.Run();
        var secondId = RunIdOf(second);

        Assert.Equal(firstId, secondId);
        var alreadyActive = ((AcceptedResult)second).Value!.GetType().GetProperty("alreadyActive")!.GetValue(((AcceptedResult)second).Value);
        Assert.Equal(true, alreadyActive);
        Assert.Equal(1, await h.QueryAsync(db => db.PipelineRuns.CountAsync()));

        // Only scheduled once.
        Assert.True(h.Runs.Reader.TryRead(out _));
        Assert.False(h.Runs.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Run_AfterPreviousRunCompleted_CreatesNewRun()
    {
        await using var h = new Harness();
        var controller = BuildController(h.Runs);

        var firstId = RunIdOf(await controller.Run());
        await h.SeedAsync(db => db.PipelineRuns.Single(r => r.Id == firstId).Status = PipelineRunStatus.Succeeded);

        var secondId = RunIdOf(await controller.Run());

        Assert.NotEqual(firstId, secondId);
        Assert.Equal(2, await h.QueryAsync(db => db.PipelineRuns.CountAsync()));
    }

    // ---------- Status endpoint ----------

    [Fact]
    public async Task GetRun_ReturnsStatus_And404ForUnknown()
    {
        await using var h = new Harness();
        await h.SeedAsync(db => Harness.AddWatchlistUsers(db, 1, 2));
        var controller = BuildController(h.Runs);

        var runId = RunIdOf(await controller.Run());
        await h.Processor.ProcessAsync(runId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(await controller.GetRun(runId));
        var dto = Assert.IsType<PipelineRunStatusDto>(ok.Value);
        Assert.Equal(PipelineRunStatus.Succeeded, dto.Status);
        Assert.Equal(2, dto.TotalUsers);
        Assert.Equal(2, dto.SucceededUsers);
        Assert.Equal(2, dto.ProcessedUsers);
        Assert.NotNull(dto.CompletedAt);

        Assert.IsType<NotFoundResult>(await controller.GetRun(Guid.NewGuid()));
    }

    // ---------- Processing ----------

    [Fact]
    public async Task Process_PerUserException_ContinuesAndMarksPartiallyFailed()
    {
        await using var h = new Harness();
        h.Recommendations
            .Setup(s => s.AnalyzeAsync(1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Simulated failure for user 1"));
        await h.SeedAsync(db => Harness.AddWatchlistUsers(db, 1, 2));

        var enqueued = await h.Runs.EnqueueAsync();
        await h.Processor.ProcessAsync(enqueued.RunId, CancellationToken.None);

        h.Recommendations.Verify(s => s.AnalyzeAsync(2, It.IsAny<CancellationToken>()), Times.Once);

        var run = await h.QueryAsync(db => db.PipelineRuns.SingleAsync());
        Assert.Equal(PipelineRunStatus.PartiallyFailed, run.Status);
        Assert.Equal(2, run.TotalUsers);
        Assert.Equal(1, run.SucceededUsers);
        Assert.Equal(1, run.FailedUsers);
        Assert.Contains("Simulated failure for user 1", run.LastError);
    }

    [Fact]
    public async Task Recovery_ResumesInterruptedRun_SkippingAlreadyProcessedUsers()
    {
        await using var h = new Harness();
        var runId = Guid.NewGuid();

        // State left behind by a process that died mid-run: user 1 done, users 2 and 3 not.
        await h.SeedAsync(db =>
        {
            Harness.AddWatchlistUsers(db, 1, 2, 3);
            db.PipelineRuns.Add(new PipelineRun
            {
                Id = runId,
                Status = PipelineRunStatus.Running,
                CreatedAt = DateTime.UtcNow.AddMinutes(-10),
                StartedAt = DateTime.UtcNow.AddMinutes(-10),
                AttemptCount = 1,
                TotalUsers = 3,
            });
            db.PipelineRunUserResults.Add(new PipelineRunUserResult
            {
                PipelineRunId = runId, UserId = 1, Succeeded = true, CompletedAt = DateTime.UtcNow.AddMinutes(-9),
            });
        });

        // A fresh process starts: recovery finds the run and schedules it.
        var recovered = await h.Worker.RecoverAsync(CancellationToken.None);
        Assert.Equal(1, recovered);
        Assert.True(h.Runs.Reader.TryRead(out var scheduled));
        Assert.Equal(runId, scheduled);

        await h.Worker.RunOneAsync(scheduled, CancellationToken.None);

        h.Recommendations.Verify(s => s.AnalyzeAsync(1, It.IsAny<CancellationToken>()), Times.Never);
        h.Recommendations.Verify(s => s.AnalyzeAsync(2, It.IsAny<CancellationToken>()), Times.Once);
        h.Recommendations.Verify(s => s.AnalyzeAsync(3, It.IsAny<CancellationToken>()), Times.Once);

        var run = await h.QueryAsync(db => db.PipelineRuns.SingleAsync());
        Assert.Equal(PipelineRunStatus.Succeeded, run.Status);
        Assert.Equal(3, run.TotalUsers);
        Assert.Equal(3, run.SucceededUsers);
        Assert.Equal(2, run.AttemptCount);
        Assert.NotNull(run.CompletedAt);
    }

    [Fact]
    public async Task Recovery_QueuedRunNeverStarted_IsPickedUp()
    {
        await using var h = new Harness();
        var runId = Guid.NewGuid();
        await h.SeedAsync(db =>
        {
            Harness.AddWatchlistUsers(db, 7);
            db.PipelineRuns.Add(new PipelineRun { Id = runId, Status = PipelineRunStatus.Queued, CreatedAt = DateTime.UtcNow });
            db.PipelineRuns.Add(new PipelineRun { Id = Guid.NewGuid(), Status = PipelineRunStatus.Succeeded, CreatedAt = DateTime.UtcNow.AddDays(-1) });
        });

        Assert.Equal(1, await h.Worker.RecoverAsync(CancellationToken.None));
        Assert.True(h.Runs.Reader.TryRead(out var scheduled));
        Assert.Equal(runId, scheduled);
        Assert.False(h.Runs.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Process_RunExceedingMaxAttempts_IsMarkedFailed()
    {
        await using var h = new Harness();
        var runId = Guid.NewGuid();
        await h.SeedAsync(db =>
        {
            Harness.AddWatchlistUsers(db, 1);
            db.PipelineRuns.Add(new PipelineRun
            {
                Id = runId, Status = PipelineRunStatus.Running, CreatedAt = DateTime.UtcNow,
                AttemptCount = new SignalPipelineOptions().MaxAttempts,
            });
        });

        await h.Processor.ProcessAsync(runId, CancellationToken.None);

        h.Recommendations.Verify(s => s.AnalyzeAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        var run = await h.QueryAsync(db => db.PipelineRuns.SingleAsync());
        Assert.Equal(PipelineRunStatus.Failed, run.Status);
        Assert.Contains("abandoned", run.LastError);
    }

    [Fact]
    public async Task Process_RespectsMaxConcurrency()
    {
        await using var h = new Harness(maxConcurrency: 2);
        var current = 0;
        var max = 0;
        h.Recommendations
            .Setup(s => s.AnalyzeAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                var now = Interlocked.Increment(ref current);
                InterlockedMax(ref max, now);
                await Task.Delay(50);
                Interlocked.Decrement(ref current);
                return NoRecs;
            });
        await h.SeedAsync(db => Harness.AddWatchlistUsers(db, 1, 2, 3, 4, 5, 6));

        var enqueued = await h.Runs.EnqueueAsync();
        await h.Processor.ProcessAsync(enqueued.RunId, CancellationToken.None);

        Assert.Equal(2, max);
        h.Recommendations.Verify(s => s.AnalyzeAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Exactly(6));
        var run = await h.QueryAsync(db => db.PipelineRuns.SingleAsync());
        Assert.Equal(PipelineRunStatus.Succeeded, run.Status);
        Assert.Equal(6, run.SucceededUsers);
    }

    [Fact]
    public async Task Process_ShutdownMidRun_LeavesRunResumable()
    {
        await using var h = new Harness(maxConcurrency: 1);
        using var cts = new CancellationTokenSource();
        h.Recommendations
            .Setup(s => s.AnalyzeAsync(2, It.IsAny<CancellationToken>()))
            .Returns<int, CancellationToken>(async (_, ct) =>
            {
                cts.Cancel();
                await Task.Delay(Timeout.Infinite, ct);
                return NoRecs;
            });
        await h.SeedAsync(db => Harness.AddWatchlistUsers(db, 1, 2, 3));

        var enqueued = await h.Runs.EnqueueAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => h.Worker.RunOneAsync(enqueued.RunId, cts.Token));

        var run = await h.QueryAsync(db => db.PipelineRuns.SingleAsync());
        Assert.Equal(PipelineRunStatus.Running, run.Status);
        var processed = await h.QueryAsync(db => db.PipelineRunUserResults.Select(r => r.UserId).ToListAsync());
        Assert.Equal(new[] { 1 }, processed);
    }

    [Fact]
    public async Task Worker_EndToEnd_ProcessesEnqueuedRun()
    {
        await using var h = new Harness();
        await h.SeedAsync(db => Harness.AddWatchlistUsers(db, 1, 2));
        var worker = h.Worker;
        await worker.StartAsync(CancellationToken.None);
        try
        {
            var runId = RunIdOf(await BuildController(h.Runs).Run());

            PipelineRunStatusDto? status = null;
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                status = await h.Runs.GetAsync(runId);
                if (status is not null && !PipelineRunStatus.IsActive(status.Status))
                    break;
                await Task.Delay(20);
            }

            Assert.NotNull(status);
            Assert.Equal(PipelineRunStatus.Succeeded, status!.Status);
            Assert.Equal(2, status.SucceededUsers);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int snapshot;
        while ((snapshot = Volatile.Read(ref target)) < value &&
               Interlocked.CompareExchange(ref target, value, snapshot) != snapshot)
        {
        }
    }
}
