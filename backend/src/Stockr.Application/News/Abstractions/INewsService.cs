using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Stockr.Application.News.Dtos;

namespace Stockr.Application.News.Abstractions;

public interface INewsService
{
    Task<NewsResult> GetGeneralNewsAsync(int limit, CancellationToken ct);
    Task<NewsResult> GetPortfolioNewsAsync(IReadOnlyList<string> symbols, int limit, CancellationToken ct);
}
