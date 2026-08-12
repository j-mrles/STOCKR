using System.ComponentModel;
using System.Text.Json;
using Microsoft.SemanticKernel;
using Stockr.Application.Robinhood.Abstractions;
using Stockr.Application.Stocks.Abstractions;

namespace Stockr.Infrastructure.Agent;

public class TradingTools
{
    private readonly IRobinhoodService _robinhoodService;
    private readonly IStockPriceService _stockPriceService;
    private readonly string _newsApiKey;

    public TradingTools(IRobinhoodService robinhoodService, IStockPriceService stockPriceService, string newsApiKey)
    {
        _robinhoodService = robinhoodService;
        _stockPriceService = stockPriceService;
        _newsApiKey = newsApiKey;
    }

    [KernelFunction("get_portfolio")]
    [Description("Get the user's Robinhood portfolio value, buying power, and day change")]
    public async Task<string> GetPortfolioAsync()
    {
        var portfolio = await _robinhoodService.GetPortfolioAsync();
        if (portfolio is null) return "Portfolio data unavailable.";
        return JsonSerializer.Serialize(portfolio);
    }

    [KernelFunction("get_positions")]
    [Description("Get the user's current stock holdings with symbol, quantity, average cost, current price, and P&L")]
    public async Task<string> GetPositionsAsync()
    {
        var positions = await _robinhoodService.GetPositionsAsync();
        return JsonSerializer.Serialize(positions);
    }

    [KernelFunction("get_stock_quote")]
    [Description("Get the current price and market data for a specific stock symbol")]
    public async Task<string> GetStockQuoteAsync(
        [Description("Stock ticker symbol, e.g. AAPL, NVDA, TSLA")] string symbol)
    {
        var quote = await _stockPriceService.GetQuoteAsync(symbol);
        if (quote is null) return $"Could not get quote for {symbol}.";
        return JsonSerializer.Serialize(quote);
    }

    [KernelFunction("get_latest_news")]
    [Description("Get the latest financial news articles about the stock market")]
    public async Task<string> GetLatestNewsAsync(
        [Description("Number of news articles to retrieve, default 10")] int limit = 10)
    {
        using var httpClient = new HttpClient();
        try
        {
            var url = $"https://api.thenewsapi.com/v1/news/all?api_token={_newsApiKey}" +
                $"&search={Uri.EscapeDataString("stock market OR finance OR economy")}" +
                $"&categories=finance,business&language=en&limit={limit}&sort=published_at";
            var response = await httpClient.GetStringAsync(url);
            return response;
        }
        catch (Exception ex)
        {
            return $"Could not fetch news: {ex.Message}";
        }
    }
}
