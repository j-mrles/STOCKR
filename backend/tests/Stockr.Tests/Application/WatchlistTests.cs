using Moq;
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Application.Watchlist.GetWatchlist;
using Stockr.Application.Watchlist.AddWatchlistItem;
using Stockr.Application.Watchlist.RemoveWatchlistItem;

namespace Stockr.Tests.Application;

public class WatchlistTests
{
    private readonly Mock<IWatchlistRepository> _repoMock = new();

    [Fact]
    public async Task GetWatchlist_ReturnsUserSymbols()
    {
        _repoMock.Setup(r => r.GetSymbolsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "AAPL", "NVDA" });

        var handler = new GetWatchlistQueryHandler(_repoMock.Object);
        var result = await handler.HandleAsync(new GetWatchlistQuery(1));

        Assert.Equal(new[] { "AAPL", "NVDA" }, result);
    }

    [Fact]
    public async Task GetWatchlist_NewUser_ReturnsEmpty()
    {
        _repoMock.Setup(r => r.GetSymbolsAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<string>());

        var handler = new GetWatchlistQueryHandler(_repoMock.Object);
        var result = await handler.HandleAsync(new GetWatchlistQuery(99));

        Assert.Empty(result);
    }

    [Fact]
    public async Task AddWatchlistItem_CallsRepository()
    {
        var handler = new AddWatchlistItemCommandHandler(_repoMock.Object);
        var result = await handler.HandleAsync(new AddWatchlistItemCommand(1, "TSLA"));

        Assert.True(result);
        _repoMock.Verify(r => r.AddAsync(1, "TSLA", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveWatchlistItem_CallsRepository()
    {
        var handler = new RemoveWatchlistItemCommandHandler(_repoMock.Object);
        var result = await handler.HandleAsync(new RemoveWatchlistItemCommand(1, "TSLA"));

        Assert.True(result);
        _repoMock.Verify(r => r.RemoveAsync(1, "TSLA", It.IsAny<CancellationToken>()), Times.Once);
    }
}
