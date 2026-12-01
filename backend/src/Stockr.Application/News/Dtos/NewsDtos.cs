using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Stockr.Application.News.Dtos;

public record NewsArticleDto(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("timestamp")] string Timestamp,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("scraped_at")] string ScrapedAt,
    [property: JsonPropertyName("relevant_symbols")] IReadOnlyList<string>? RelevantSymbols = null
);

public record NewsResult(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("articles")] IReadOnlyList<NewsArticleDto> Articles,
    [property: JsonPropertyName("error")] string? Error = null
);
