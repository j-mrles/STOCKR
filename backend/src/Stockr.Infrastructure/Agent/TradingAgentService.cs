using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Google;
using Stockr.Application.Agent.Abstractions;
using Stockr.Application.Agent.Dtos;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Infrastructure.Agent;

public class TradingAgentService : ITradingAgentService
{
    private readonly IRobinhoodService _robinhoodService;
    private readonly IStockPriceService _stockPriceService;
    private readonly string _apiKey;
    private readonly string _newsApiKey;
    private ChatHistory _chatHistory;

    private const string SystemPrompt = """
        You are STOCKR's AI trading assistant. You help users analyze their portfolio, market data, and news to make informed trading decisions.

        RULES:
        - Use the available tools to get real portfolio data, stock quotes, and news before making recommendations.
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
        IConfiguration configuration)
    {
        _robinhoodService = robinhoodService;
        _stockPriceService = stockPriceService;
        _apiKey = configuration["GoogleAI:ApiKey"]
            ?? Environment.GetEnvironmentVariable("GOOGLE_AI_API_KEY")
            ?? throw new InvalidOperationException("GOOGLE_AI_API_KEY is not configured.");
        _newsApiKey = configuration["ApiKeys:TheNewsApi"]
            ?? Environment.GetEnvironmentVariable("THENEWSAPI_KEY")
            ?? "";
        _chatHistory = new ChatHistory(SystemPrompt);
    }

    public async Task<AgentResponse> ChatAsync(string message, CancellationToken cancellationToken = default)
    {
        var kernel = BuildKernel();
        var chatCompletion = kernel.GetRequiredService<IChatCompletionService>();

        _chatHistory.AddUserMessage(message);

#pragma warning disable SKEXP0070
        var executionSettings = new GeminiPromptExecutionSettings
        {
            FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
        };
#pragma warning restore SKEXP0070

        var result = await chatCompletion.GetChatMessageContentAsync(
            _chatHistory,
            executionSettings: executionSettings,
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

            Use the tools to fetch the user's current positions, portfolio value, and latest news.

            Return your suggestions as a JSON array in this exact format:
            [SUGGESTIONS][{"symbol":"AAPL","action":"buy","reasoning":"Strong earnings beat with positive guidance","estimatedAmount":200},{"symbol":"TSLA","action":"sell","reasoning":"Bearish sentiment after missed delivery targets","estimatedAmount":150}][/SUGGESTIONS]

            Keep reasoning to 1-2 sentences. Only suggest stocks the user holds or that appear in their news feed.
            """);

        suggestionsHistory.AddUserMessage("Analyze my portfolio and news, then give me trade suggestions.");

#pragma warning disable SKEXP0070
        var executionSettings = new GeminiPromptExecutionSettings
        {
            FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
        };
#pragma warning restore SKEXP0070

        var result = await chatCompletion.GetChatMessageContentAsync(
            suggestionsHistory,
            executionSettings: executionSettings,
            kernel: kernel,
            cancellationToken: cancellationToken);

        return ExtractSuggestions(result.Content ?? "");
    }

    private Kernel BuildKernel()
    {
        var builder = Kernel.CreateBuilder();

        var httpClient = new HttpClient();

#pragma warning disable SKEXP0070
        builder.AddGoogleAIGeminiChatCompletion(
            modelId: "gemini-2.5-flash",
            apiKey: _apiKey,
            httpClient: httpClient);
#pragma warning restore SKEXP0070

        var kernel = builder.Build();

        var tools = new TradingTools(_robinhoodService, _stockPriceService, _newsApiKey);
        kernel.Plugins.AddFromObject(tools, "Trading");

        return kernel;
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
