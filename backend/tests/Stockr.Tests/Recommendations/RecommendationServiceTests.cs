using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Stockr.Application.Orders.Abstractions;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Recommendations.Dtos;
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;
using Stockr.Infrastructure.Recommendations;

namespace Stockr.Tests.Recommendations;

[Trait("Category", "Phase3")]
public class RecommendationServiceTests
{
    private readonly Mock<ISignalServiceClient> _signalClientMock;
    private readonly Mock<IRecommendationRepository> _repositoryMock;
    private readonly Mock<IWatchlistRepository> _watchlistRepositoryMock;
    private readonly Mock<ILogger<RecommendationService>> _loggerMock;
    private readonly Mock<IPythonOrderService> _orderServiceMock;
    private readonly Mock<IOrderAttemptRepository> _orderAttemptRepositoryMock;
    private readonly IConfiguration _configuration;
    private readonly StockrDbContext _dbContext;

    public RecommendationServiceTests()
    {
        _signalClientMock = new Mock<ISignalServiceClient>();
        _repositoryMock = new Mock<IRecommendationRepository>();
        _watchlistRepositoryMock = new Mock<IWatchlistRepository>();
        _loggerMock = new Mock<ILogger<RecommendationService>>();
        _orderServiceMock = new Mock<IPythonOrderService>();
        _orderAttemptRepositoryMock = new Mock<IOrderAttemptRepository>();

        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _dbContext = new StockrDbContext(options);

        _configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GoogleAI:ApiKey"] = "test-key"
            })
            .Build();
    }

    private RecommendationService CreateService() =>
        new RecommendationService(
            _signalClientMock.Object,
            _repositoryMock.Object,
            _watchlistRepositoryMock.Object,
            _configuration,
            _loggerMock.Object,
            _orderServiceMock.Object,
            _orderAttemptRepositoryMock.Object,
            _dbContext);

    [Fact]
    public async Task AnalyzeAsync_EmptyWatchlist_ReturnsEmptyList()
    {
        // Arrange
        _watchlistRepositoryMock
            .Setup(w => w.GetSymbolsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string>());

        var service = CreateService();

        // Act
        var result = await service.AnalyzeAsync(1);

        // Assert
        Assert.Empty(result);
        _signalClientMock.Verify(
            s => s.ComputeSignalsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task AnalyzeAsync_AllInsufficientData_ReturnsEmptyList()
    {
        // Arrange
        _watchlistRepositoryMock
            .Setup(w => w.GetSymbolsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "AAPL" });

        var signalResponse = new SignalResponse(new List<SymbolSignalDto>
        {
            new SymbolSignalDto("AAPL", "insufficient_data", null, null, "Not enough data")
        });

        _signalClientMock
            .Setup(s => s.ComputeSignalsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(signalResponse);

        var service = CreateService();

        // Act
        var result = await service.AnalyzeAsync(1);

        // Assert
        Assert.Empty(result);
        _repositoryMock.Verify(
            r => r.AddAsync(It.IsAny<TradeRecommendation>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetActiveRecommendationsAsync_ReturnsMappedDtos()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var recommendations = new List<TradeRecommendation>
        {
            new TradeRecommendation
            {
                Id = 1,
                UserId = 42,
                Symbol = "AAPL",
                Action = "Buy",
                Strength = "Strong",
                Evidence = "RSI at 34.2",
                Reasoning = "Oversold condition with strong volume support.",
                RiskLevel = "Medium",
                CompositeScore = 0.75,
                GeneratedAt = now,
                ExpiresAt = now.AddHours(4),
                Side = "buy",
                Quantity = 0,
                Status = "Active",
                CreatedAt = now,
                UpdatedAt = now
            },
            new TradeRecommendation
            {
                Id = 2,
                UserId = 42,
                Symbol = "MSFT",
                Action = "Hold",
                Strength = "Moderate",
                Evidence = "MACD histogram at 0.1234",
                Reasoning = "Neutral signal with moderate volume.",
                RiskLevel = "Low",
                CompositeScore = 0.55,
                GeneratedAt = now,
                ExpiresAt = now.AddHours(4),
                Side = "hold",
                Quantity = 0,
                Status = "Active",
                CreatedAt = now,
                UpdatedAt = now
            }
        };

        _repositoryMock
            .Setup(r => r.GetActiveAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(recommendations);

        var service = CreateService();

        // Act
        var result = await service.GetActiveRecommendationsAsync(42);

        // Assert
        Assert.Equal(2, result.Count);

        var first = result.First(r => r.Symbol == "AAPL");
        Assert.Equal("AAPL", first.Symbol);
        Assert.Equal("Buy", first.Action);
        Assert.Equal("Strong", first.Strength);
        Assert.Equal("RSI at 34.2", first.Evidence);
        Assert.Equal("Oversold condition with strong volume support.", first.Reasoning);
        Assert.Equal("Medium", first.RiskLevel);
        Assert.Equal(0.75, first.CompositeScore);

        var second = result.First(r => r.Symbol == "MSFT");
        Assert.Equal("Hold", second.Action);
        Assert.Equal("Low", second.RiskLevel);
    }
}
