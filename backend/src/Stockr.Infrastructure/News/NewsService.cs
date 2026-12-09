using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Stockr.Infrastructure.Ai;
using Stockr.Application.News.Abstractions;
using Stockr.Application.News.Dtos;

namespace Stockr.Infrastructure.News;

public class NewsService : INewsService
{
    private readonly HttpClient _httpClient;
    private readonly HybridCache _cache;
    private readonly ILogger<NewsService> _logger;
    private readonly string _theNewsApiKey;
    private readonly string _googleAiKey;
    private readonly string _yahooNewsBaseUrl;

    private const string TheNewsApiUrl = "https://api.thenewsapi.com/v1/news/all";
    private const string TopSources =
        "bloomberg.com,reuters.com,wsj.com,cnbc.com,ft.com,marketwatch.com," +
        "barrons.com,seekingalpha.com,fool.com,businessinsider.com," +
        "fortune.com,forbes.com,investopedia.com,apnews.com,benzinga.com";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);
    // Same 15-minute TTL for the shared (Redis) entry and the per-instance copy.
    private static readonly HybridCacheEntryOptions CacheEntryOptions = new()
    {
        Expiration = CacheTtl,
        LocalCacheExpiration = CacheTtl,
    };
    private const int MaxPortfolioSymbolQueries = 5;

    public NewsService(
        IHttpClientFactory httpClientFactory,
        HybridCache cache,
        IConfiguration configuration,
        ILogger<NewsService> logger)
    {
        _httpClient = httpClientFactory.CreateClient();
        _cache = cache;
        _logger = logger;
        _theNewsApiKey = configuration.GetNonEmpty("ApiKeys:TheNewsApi")
            ?? Environment.GetEnvironmentVariable("THENEWSAPI_KEY")
            ?? throw new InvalidOperationException("TheNewsApi key is not configured.");
        _googleAiKey = configuration.GetNonEmpty("GoogleAI:ApiKey")
            ?? Environment.GetEnvironmentVariable("GOOGLE_AI_API_KEY")
            ?? throw new InvalidOperationException("GOOGLE_AI_API_KEY is not configured.");
        // Python signal service exposes yfinance news (/news) — no daily quota.
        _yahooNewsBaseUrl = (configuration.GetNonEmpty("SignalService:BaseUrl")
            ?? Environment.GetEnvironmentVariable("SIGNAL_SERVICE_URL")
            ?? "http://localhost:8000").TrimEnd('/');
    }

    public async Task<NewsResult> GetGeneralNewsAsync(int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 50);
        var cacheKey = $"news:general:{limit}";

        return await _cache.GetOrCreateAsync(
            cacheKey,
            limit,
            (l, token) => new ValueTask<NewsResult>(FetchGeneralNewsAsync(l, token)),
            CacheEntryOptions,
            cancellationToken: ct);
    }

    private async Task<NewsResult> FetchGeneralNewsAsync(int limit, CancellationToken ct)
    {
        var articles = await FetchArticlesAsync(
            search: "stock market OR earnings OR Fed OR inflation OR economy OR S&P OR Nasdaq OR Wall Street",
            fetchCount: Math.Min(limit * 2, 50),
            ct: ct);

        if (articles.Count < limit)
        {
            var seen = articles.Select(a => a.Url).ToHashSet();
            var yahoo = await FetchYahooNewsAsync(new[] { "SPY", "QQQ", "DIA" }, 10, ct);
            articles.AddRange(yahoo.Select(y => y.Article).Where(a => seen.Add(a.Url)));
        }

        if (articles.Count == 0)
        {
            return new NewsResult("success", 0, Array.Empty<NewsArticleDto>());
        }

        var ranked = await RankByMarketSignificanceAsync(articles, limit, ct);
        return new NewsResult("success", ranked.Count, ranked);
    }

    public async Task<NewsResult> GetPortfolioNewsAsync(IReadOnlyList<string> symbols, int limit, CancellationToken ct)
    {
        if (symbols.Count == 0)
            return new NewsResult("success", 0, Array.Empty<NewsArticleDto>());

        limit = Math.Clamp(limit, 1, 50);
        var sortedSymbols = symbols.Select(s => s.ToUpperInvariant()).OrderBy(s => s).ToList();
        var cacheKey = $"news:portfolio:{string.Join(",", sortedSymbols)}:{limit}";

        return await _cache.GetOrCreateAsync(
            cacheKey,
            (sortedSymbols, limit),
            (state, token) => new ValueTask<NewsResult>(FetchPortfolioNewsAsync(state.sortedSymbols, state.limit, token)),
            CacheEntryOptions,
            cancellationToken: ct);
    }

    private async Task<NewsResult> FetchPortfolioNewsAsync(List<string> sortedSymbols, int limit, CancellationToken ct)
    {
        var bySymbol = new Dictionary<string, (NewsArticleDto Article, List<string> Symbols)>();
        foreach (var (article, syms) in await FetchYahooNewsAsync(sortedSymbols.Take(10), 8, ct))
            bySymbol[article.Url] = (article, syms.ToList());

        if (bySymbol.Count == 0)
        {
            // TheNewsAPI's plan returns only a few articles per request, so query each symbol
            // separately (capped to protect the daily quota) and remember which symbol found it.
            var querySymbols = sortedSymbols.Take(MaxPortfolioSymbolQueries).ToList();
            var perSymbol = await Task.WhenAll(querySymbols.Select(async sym =>
                (Symbol: sym, Articles: await FetchArticlesAsync(search: sym, fetchCount: 10, ct: ct))));

            foreach (var (sym, found) in perSymbol)
            {
                foreach (var article in found)
                {
                    if (bySymbol.TryGetValue(article.Url, out var entry))
                        entry.Symbols.Add(sym);
                    else
                        bySymbol[article.Url] = (article, new List<string> { sym });
                }
            }
        }

        var articles = bySymbol.Values.Select(v => v.Article).ToList();
        if (articles.Count == 0)
        {
            return new NewsResult("success", 0, Array.Empty<NewsArticleDto>());
        }

        var tagged = await TagBySymbolRelevanceAsync(articles, sortedSymbols, ct);
        if (tagged.Count == 0)
        {
            // Gemini found nothing (or failed): fall back to the symbol each article was searched for.
            tagged = bySymbol.Values
                .OrderByDescending(v => v.Article.Timestamp, StringComparer.Ordinal)
                .Select(v => v.Article with { RelevantSymbols = v.Symbols })
                .ToList();
        }

        var top = tagged.Take(limit).ToList();
        return new NewsResult("success", top.Count, top);
    }

    private async Task<List<(NewsArticleDto Article, IReadOnlyList<string> Symbols)>> FetchYahooNewsAsync(
        IEnumerable<string> symbols, int perSymbolLimit, CancellationToken ct)
    {
        var result = new List<(NewsArticleDto, IReadOnlyList<string>)>();
        try
        {
            var url = $"{_yahooNewsBaseUrl}/news?symbols={Uri.EscapeDataString(string.Join(",", symbols))}&limit={perSymbolLimit}";
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(60)); // free-tier Python service may be cold-starting
            var response = await _httpClient.GetAsync(url, cts.Token);
            response.EnsureSuccessStatusCode();

            var payload = JsonSerializer.Deserialize<YahooNewsResponse>(
                await response.Content.ReadAsStringAsync(cts.Token));
            foreach (var a in payload?.Articles ?? new List<YahooNewsArticle>())
            {
                if (string.IsNullOrEmpty(a.Title) || string.IsNullOrEmpty(a.Url)) continue;
                result.Add((new NewsArticleDto(
                    a.Title, a.Summary ?? "", a.Source ?? "Yahoo Finance", a.Timestamp ?? "", a.Url,
                    DateTime.UtcNow.ToString("o")), (IReadOnlyList<string>)(a.Symbols ?? new List<string>())));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch Yahoo news from signal service");
        }
        return result;
    }

    private record YahooNewsResponse([property: JsonPropertyName("articles")] List<YahooNewsArticle>? Articles);

    private record YahooNewsArticle(
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("summary")] string? Summary,
        [property: JsonPropertyName("source")] string? Source,
        [property: JsonPropertyName("timestamp")] string? Timestamp,
        [property: JsonPropertyName("url")] string? Url,
        [property: JsonPropertyName("symbols")] List<string>? Symbols);

    private async Task<List<NewsArticleDto>> FetchArticlesAsync(string search, int fetchCount, CancellationToken ct)
    {
        try
        {
            var url = $"{TheNewsApiUrl}?api_token={_theNewsApiKey}" +
                $"&search={Uri.EscapeDataString(search)}" +
                $"&categories=finance,business&language=en&limit={fetchCount}&sort=published_at" +
                $"&domains={Uri.EscapeDataString(TopSources)}";

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("User-Agent", "Mozilla/5.0");

            var response = await _httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            var apiResponse = JsonSerializer.Deserialize<TheNewsApiResponse>(json);

            var articles = new List<NewsArticleDto>();
            if (apiResponse?.Data is null) return articles;

            foreach (var article in apiResponse.Data)
            {
                if (string.IsNullOrEmpty(article.Title) || string.IsNullOrEmpty(article.Url))
                    continue;

                var summary = article.Description ?? article.Snippet ?? "";
                if (summary.Length > 300) summary = summary[..300];

                articles.Add(new NewsArticleDto(
                    article.Title,
                    summary,
                    article.Source ?? "Unknown",
                    article.PublishedAt ?? "",
                    article.Url,
                    DateTime.UtcNow.ToString("o")));
            }

            return articles;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch articles from TheNewsAPI");
            return new List<NewsArticleDto>();
        }
    }

    private async Task<IReadOnlyList<NewsArticleDto>> RankByMarketSignificanceAsync(
        List<NewsArticleDto> articles, int topN, CancellationToken ct)
    {
        try
        {
            var articleList = string.Join("\n", articles.Select((a, i) =>
                $"{i}: \"{a.Title}\" — {a.Source}"));

            var prompt = $"""
                You are a financial news editor. Given these articles, return ONLY a JSON array of integers
                representing the indices (0-based) of the top {topN} articles ordered by market significance
                for a retail stock investor today. No markdown, no explanation — just the JSON array.

                Articles:
                {articleList}
                """;

            var kernel = BuildKernel();
            var result = await kernel.InvokePromptAsync(prompt, cancellationToken: ct);
            var raw = result?.GetValue<string>()?.Trim() ?? "";

            raw = raw.Replace("```json", "").Replace("```", "").Trim();
            var indices = JsonSerializer.Deserialize<List<int>>(raw);

            if (indices is null || indices.Count == 0)
                return articles.Take(topN).ToList();

            return indices
                .Where(i => i >= 0 && i < articles.Count)
                .Distinct()
                .Take(topN)
                .Select(i => articles[i])
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gemini ranking failed, returning unranked articles");
            return articles.Take(topN).ToList();
        }
    }

    private async Task<IReadOnlyList<NewsArticleDto>> TagBySymbolRelevanceAsync(
        List<NewsArticleDto> articles, List<string> symbols, CancellationToken ct)
    {
        try
        {
            var articleList = string.Join("\n", articles.Select((a, i) =>
                $"{i}: \"{a.Title}\" — {a.Source}"));

            var symbolList = string.Join(", ", symbols);

            var prompt = $"""
                You are a financial news analyst. Given these articles and stock symbols, identify which
                symbols each article is relevant to. Return ONLY a JSON array where each element has
                "index" (int) and "symbols" (string array). Only include articles relevant to at least
                one symbol. No markdown, no explanation.

                Symbols: {symbolList}

                Articles:
                {articleList}
                """;

            var kernel = BuildKernel();
            var result = await kernel.InvokePromptAsync(prompt, cancellationToken: ct);
            var raw = result?.GetValue<string>()?.Trim() ?? "";

            raw = raw.Replace("```json", "").Replace("```", "").Trim();
            var tagged = JsonSerializer.Deserialize<List<TaggedArticle>>(raw,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (tagged is null || tagged.Count == 0)
                return Array.Empty<NewsArticleDto>();

            // Keep only symbols we asked about (the model occasionally invents tags).
            var allowed = symbols.ToHashSet(StringComparer.OrdinalIgnoreCase);
            return tagged
                .Where(t => t.Index >= 0 && t.Index < articles.Count && t.Symbols is not null)
                .Select(t => (t.Index, Symbols: t.Symbols!
                    .Where(allowed.Contains).Select(x => x.ToUpperInvariant()).Distinct().ToList()))
                .Where(t => t.Symbols.Count > 0)
                .OrderByDescending(t => t.Symbols.Count)
                .Select(t => articles[t.Index] with { RelevantSymbols = t.Symbols })
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gemini symbol tagging failed, returning empty portfolio news");
            return Array.Empty<NewsArticleDto>();
        }
    }

    private Kernel BuildKernel() => GeminiKernelFactory.Build(_googleAiKey, _logger);

    private record TheNewsApiResponse(
        [property: JsonPropertyName("data")] List<TheNewsApiArticle>? Data);

    private record TheNewsApiArticle(
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("description")] string? Description,
        [property: JsonPropertyName("snippet")] string? Snippet,
        [property: JsonPropertyName("url")] string? Url,
        [property: JsonPropertyName("source")] string? Source,
        [property: JsonPropertyName("published_at")] string? PublishedAt);

    private record TaggedArticle(int Index, List<string>? Symbols);
}
