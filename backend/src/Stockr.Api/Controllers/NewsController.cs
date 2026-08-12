using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NewsController : ControllerBase
{
    private readonly HttpClient _httpClient;
    private readonly string _theNewsApiKey;
    private const string TheNewsApiUrl = "https://api.thenewsapi.com/v1/news/all";

    public NewsController(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    {
        _httpClient = httpClientFactory.CreateClient() ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _theNewsApiKey = configuration["ApiKeys:TheNewsApi"]
            ?? Environment.GetEnvironmentVariable("THENEWSAPI_KEY")
            ?? throw new InvalidOperationException("TheNewsApi key is not configured.");
    }

    [HttpGet]
    [ProducesResponseType(typeof(NewsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<NewsResponse>> GetLatestNews(
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        // Cap limit to prevent abuse
        limit = Math.Clamp(limit, 1, 50);

        try
        {
            var requestUrl = $"{TheNewsApiUrl}?api_token={_theNewsApiKey}" +
                $"&search={Uri.EscapeDataString("stock market OR finance OR economy OR stocks")}" +
                $"&categories=finance,business&language=en&limit={limit}&sort=published_at";

            var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            request.Headers.Add("User-Agent", "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36");

            var httpResponse = await _httpClient.SendAsync(request, cancellationToken);
            httpResponse.EnsureSuccessStatusCode();

            var json = await httpResponse.Content.ReadAsStringAsync(cancellationToken);
            var apiResponse = JsonSerializer.Deserialize<TheNewsApiResponse>(json);

            var articles = new List<NewsArticleDto>();
            if (apiResponse?.Data is not null)
            {
                foreach (var article in apiResponse.Data)
                {
                    if (string.IsNullOrEmpty(article.Title) || string.IsNullOrEmpty(article.Url))
                        continue;

                    var summary = article.Description ?? article.Snippet ?? "";
                    if (summary.Length > 300)
                        summary = summary[..300];

                    articles.Add(new NewsArticleDto(
                        article.Title,
                        summary,
                        article.Source ?? "Unknown",
                        article.PublishedAt ?? "",
                        article.Url,
                        DateTime.UtcNow.ToString("o")
                    ));
                }
            }

            return Ok(new NewsResponse("success", articles.Count, articles));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching news from TheNewsAPI: {ex.Message}");
            return Ok(new NewsResponse("error", 0, new List<NewsArticleDto>(),
                "Unable to fetch news at this time."));
        }
    }

    public record NewsResponse(
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("count")] int Count,
        [property: JsonPropertyName("articles")] List<NewsArticleDto> Articles,
        [property: JsonPropertyName("error")] string? Error = null
    );

    public record NewsArticleDto(
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("summary")] string Summary,
        [property: JsonPropertyName("source")] string Source,
        [property: JsonPropertyName("timestamp")] string Timestamp,
        [property: JsonPropertyName("url")] string Url,
        [property: JsonPropertyName("scraped_at")] string ScrapedAt
    );

    private record TheNewsApiResponse(
        [property: JsonPropertyName("data")] List<TheNewsApiArticle>? Data
    );

    private record TheNewsApiArticle(
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("description")] string? Description,
        [property: JsonPropertyName("snippet")] string? Snippet,
        [property: JsonPropertyName("url")] string? Url,
        [property: JsonPropertyName("source")] string? Source,
        [property: JsonPropertyName("published_at")] string? PublishedAt
    );
}

