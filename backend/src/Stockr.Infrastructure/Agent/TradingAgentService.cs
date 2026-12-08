using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Stockr.Infrastructure.Ai;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Google;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.News.Abstractions;
using Stockr.Application.Watchlist.Abstractions;
using Microsoft.EntityFrameworkCore;
using Stockr.Infrastructure.Data;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Infrastructure.Agent;

public class TradingAgentService : ITradingAgentService
{
    private readonly IRobinhoodService _robinhoodService;
    private readonly IStockPriceService _stockPriceService;
    private readonly string _apiKey;
    private readonly string _newsApiKey;
    private readonly ILogger<TradingAgentService> _logger;
    private readonly INewsService _newsService;
    private readonly IWatchlistRepository _watchlist;
    private readonly ICurrentUserService _currentUser;
    private readonly StockrDbContext _db;
    private ChatHistory _chatHistory;

    private const string SystemPrompt = """
        You are STOCKR's AI trading assistant. You help users analyze their portfolio, market data, and news to make informed trading decisions.

        RULES:
        - Base your analysis on the LIVE DATA block provided (portfolio, positions, quotes, news). Do not invent numbers.
        - When you recommend a trade, include a JSON trade proposal in your response in this exact format:
          [TRADE_PROPOSAL]{"symbol":"AAPL","side":"buy","quantity":5,"estimatedCost":875.00}[/TRADE_PROPOSAL]
        - Never execute trades yourself — only suggest them for user approval.
        - Always explain your reasoning clearly.
        - Be concise but thorough in your analysis.
        - If you don't have enough information to make a recommendation, say so.
        - Consider the user's existing positions before recommending trades.
        """;

    public TradingAgentService(
        IRobinhoodService robinhoodService,
        IStockPriceService stockPriceService,
        IConfiguration configuration,
        ILogger<TradingAgentService> logger,
        INewsService newsService,
        IWatchlistRepository watchlist,
        ICurrentUserService currentUser,
        StockrDbContext db)
    {
        _logger = logger;
        _newsService = newsService;
        _watchlist = watchlist;
        _currentUser = currentUser;
        _db = db;
        _robinhoodService = robinhoodService;
        _stockPriceService = stockPriceService;
        _apiKey = configuration.GetNonEmpty("GoogleAI:ApiKey")
            ?? Environment.GetEnvironmentVariable("GOOGLE_AI_API_KEY")
            ?? throw new InvalidOperationException("GOOGLE_AI_API_KEY is not configured.");
        _newsApiKey = configuration.GetNonEmpty("ApiKeys:TheNewsApi")
            ?? Environment.GetEnvironmentVariable("THENEWSAPI_KEY")
            ?? "";
        _chatHistory = new ChatHistory(SystemPrompt);
    }

    public async Task<AgentResponse> ChatAsync(string message, CancellationToken cancellationToken = default)
    {
        var kernel = BuildKernel();
        var chatCompletion = kernel.GetRequiredService<IChatCompletionService>();

        _chatHistory.AddUserMessage(message);

        // Gemini rejects SK's tool-calling message format, so fetch the data up front
        // and give it to the model as context instead of letting it call tools.
        var context = await BuildDataContextAsync(ExtractTickers(message), cancellationToken);
        var request = new ChatHistory(SystemPrompt + "\n\n" + context);
        foreach (var turn in _chatHistory.Where(m => m.Role != AuthorRole.System))
            request.Add(turn);

        var result = await chatCompletion.GetChatMessageContentAsync(
            request,
            kernel: kernel,
            cancellationToken: cancellationToken);

        var responseText = result.Content ?? "I couldn't generate a response. Please try again.";
        _chatHistory.AddAssistantMessage(responseText);

        // Parse trade proposal if present
        var tradeProposal = ExtractTradeProposal(responseText);

        // Clean the response text (remove the JSON tag)
        var cleanMessage = Regex.Replace(responseText, @"\[TRADE_PROPOSAL\].*?\[/TRADE_PROPOSAL\]", "").Trim();

        return new AgentResponse(cleanMessage, tradeProposal);
    }

    public async Task<List<TradeSuggestion>> GetSuggestionsAsync(CancellationToken cancellationToken = default)
    {
        var kernel = BuildKernel();
        var chatCompletion = kernel.GetRequiredService<IChatCompletionService>();

        var suggestionsHistory = new ChatHistory("""
            You are STOCKR's AI trading assistant. Analyze the user's portfolio and recent market news to generate 3-5 actionable trade suggestions.

            Use the LIVE DATA block below (positions, portfolio value, latest news).

            Return your suggestions as a JSON array in this exact format:
            [SUGGESTIONS][{"symbol":"AAPL","action":"buy","reasoning":"Strong earnings beat with positive guidance","estimatedAmount":200},{"symbol":"TSLA","action":"sell","reasoning":"Bearish sentiment after missed delivery targets","estimatedAmount":150}][/SUGGESTIONS]

            Keep reasoning to 1-2 sentences. Only suggest stocks the user holds, has on their watchlist, or that appear in the news or AI signals. Always return the [SUGGESTIONS] block with at least 3 entries when the watchlist or signals are non-empty.
            """);

        suggestionsHistory.AddSystemMessage(await BuildDataContextAsync(Array.Empty<string>(), cancellationToken));
        suggestionsHistory.AddUserMessage("Analyze my portfolio and news, then give me trade suggestions.");

        var result = await chatCompletion.GetChatMessageContentAsync(
            suggestionsHistory,
            kernel: kernel,
            cancellationToken: cancellationToken);

        return ExtractSuggestions(result.Content ?? "");
    }

    private Kernel BuildKernel()
    {
        return GeminiKernelFactory.Build(_apiKey, _logger);
    }

    private static readonly HashSet<string> NonTickers = new(StringComparer.Ordinal)
    {
        "I", "A", "AI", "OK", "US", "USA", "CEO", "IPO", "ETF", "EPS", "PE", "RSI", "MACD", "THE", "AND", "OR", "IS", "IT", "BUY", "SELL", "HOLD",
    };

    private int? TryGetUserId()
    {
        try { return int.TryParse(_currentUser.GetUserId(), out var id) ? id : null; }
        catch { return null; }
    }

    private static IReadOnlyList<string> ExtractTickers(string message) =>
        Regex.Matches(message ?? "", @"\$?\b([A-Z]{1,5})\b")
            .Select(m => m.Groups[1].Value)
            .Where(t => !NonTickers.Contains(t))
            .Distinct()
            .Take(3)
            .ToList();

    private async Task<string> BuildDataContextAsync(IReadOnlyList<string> tickers, CancellationToken ct)
    {
        var tools = new TradingTools(_robinhoodService, _stockPriceService, _newsApiKey);

        async Task<string> Safe(string label, Func<Task<string>> fetch)
        {
            try { return $"{label}:\n{await fetch()}"; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Agent context fetch failed for {Label}", label);
                return $"{label}: unavailable";
            }
        }

        var userId = TryGetUserId();

        // Sequential DB work (DbContext is not thread-safe), then parallel external calls.
        var watchlistSection = "WATCHLIST: none";
        var signalsSection = "AI SIGNALS: none";
        if (userId is int uid)
        {
            try
            {
                var symbols = await _watchlist.GetSymbolsAsync(uid, ct);
                if (symbols.Count > 0) watchlistSection = "WATCHLIST: " + string.Join(", ", symbols);

                var now = DateTime.UtcNow;
                var recs = await _db.TradeRecommendations.AsNoTracking()
                    .Where(r => r.UserId == uid && r.ExpiresAt > now)
                    .OrderByDescending(r => r.Id)
                    .Take(10)
                    .Select(r => new { r.Symbol, r.Action, r.Strength, r.RiskLevel, r.Evidence, r.Reasoning })
                    .ToListAsync(ct);
                if (recs.Count > 0)
                    signalsSection = "AI SIGNALS (from technical analysis):\n" + string.Join("\n", recs.Select(r =>
                        $"- {r.Symbol}: {r.Action} ({r.Strength}, risk {r.RiskLevel}). Evidence: {r.Evidence}. {r.Reasoning}"));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Agent context: failed to load watchlist/signals");
            }
        }

        // Robinhood calls share the scoped DbContext (token lookup) — run them sequentially.
        var portfolioSection = await Safe("PORTFOLIO", tools.GetPortfolioAsync);
        var positionsSection = await Safe("POSITIONS", tools.GetPositionsAsync);

        var parts = new List<Task<string>>
        {
            Task.FromResult(watchlistSection),
            Task.FromResult(signalsSection),
            Task.FromResult(portfolioSection),
            Task.FromResult(positionsSection),
            Safe("LATEST NEWS", async () =>
            {
                // Cached NewsService (15 min) — avoids burning the TheNewsAPI daily quota.
                var news = await _newsService.GetGeneralNewsAsync(8, ct);
                return news.Articles.Count == 0
                    ? "none available"
                    : string.Join("\n", news.Articles.Select(a => $"- {a.Title} ({a.Source}): {a.Summary}"));
            }),
        };
        parts.AddRange(tickers.Select(t => Safe($"QUOTE {t}", () => tools.GetStockQuoteAsync(t))));

        var sections = await Task.WhenAll(parts);
        return "LIVE DATA (fetched just now):\n" + string.Join("\n\n", sections);
    }

    private static TradeProposal? ExtractTradeProposal(string text)
    {
        var match = Regex.Match(text, @"\[TRADE_PROPOSAL\](.*?)\[/TRADE_PROPOSAL\]", RegexOptions.Singleline);
        if (!match.Success) return null;

        try
        {
            var json = match.Groups[1].Value;
            var proposal = JsonSerializer.Deserialize<TradeProposal>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return proposal;
        }
        catch
        {
            return null;
        }
    }

    private static List<TradeSuggestion> ExtractSuggestions(string text)
    {
        var match = Regex.Match(text, @"\[SUGGESTIONS\](.*?)\[/SUGGESTIONS\]", RegexOptions.Singleline);
        if (!match.Success) return new List<TradeSuggestion>();

        try
        {
            var json = match.Groups[1].Value;
            return JsonSerializer.Deserialize<List<TradeSuggestion>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new List<TradeSuggestion>();
        }
        catch
        {
            return new List<TradeSuggestion>();
        }
    }
}
