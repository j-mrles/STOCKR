using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Stockr.Application.News.Dtos;
using Stockr.Infrastructure.Caching;

namespace Stockr.Tests.Infrastructure;

public class CachingRegistrationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddStockrCaching(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void NoRedisConfig_FallsBackToInMemoryDistributedCache()
    {
        using var provider = Build(new());

        Assert.IsType<MemoryDistributedCache>(provider.GetRequiredService<IDistributedCache>());
        Assert.NotNull(provider.GetRequiredService<HybridCache>());
    }

    [Fact]
    public void BlankRedisConfig_FallsBackToInMemoryDistributedCache()
    {
        using var provider = Build(new() { ["REDIS_URL"] = "", ["ConnectionStrings:Redis"] = " " });

        Assert.IsType<MemoryDistributedCache>(provider.GetRequiredService<IDistributedCache>());
    }

    [Theory]
    [InlineData("REDIS_URL", "redis://localhost:6379")]
    [InlineData("ConnectionStrings:Redis", "localhost:6379")]
    public void RedisConfig_RegistersRedisDistributedCache(string key, string value)
    {
        // Resolving RedisCache doesn't connect, so no Redis server is needed.
        using var provider = Build(new() { [key] = value });

        Assert.IsAssignableFrom<RedisCache>(provider.GetRequiredService<IDistributedCache>());
        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<RedisCacheOptions>>().Value;
        Assert.StartsWith("localhost:6379", options.Configuration);
        Assert.Equal(CachingServiceCollectionExtensions.RedisInstanceName, options.InstanceName);
    }

    [Theory]
    [InlineData("redis://red-abc123:6379", "red-abc123:6379,abortConnect=false")]
    [InlineData("rediss://default:s3cret@host.example.com:6380", "host.example.com:6380,password=s3cret,ssl=true,abortConnect=false")]
    [InlineData("redis://user1:p%40ss@host:6379/2", "host:6379,user=user1,password=p@ss,defaultDatabase=2,abortConnect=false")]
    [InlineData("localhost:6379,password=x", "localhost:6379,password=x")]
    public void NormalizeRedisConnectionString_HandlesUrlsAndRawStrings(string input, string expected)
    {
        Assert.Equal(expected, CachingServiceCollectionExtensions.NormalizeRedisConnectionString(input));
    }

    [Fact]
    public async Task InMemoryFallback_CachesNewsResultAndSkipsFactoryOnHit()
    {
        using var provider = Build(new());
        var cache = provider.GetRequiredService<HybridCache>();
        var options = new HybridCacheEntryOptions
        {
            Expiration = TimeSpan.FromMinutes(15),
            LocalCacheExpiration = TimeSpan.FromMinutes(15),
        };

        var calls = 0;
        ValueTask<NewsResult> Factory(CancellationToken _)
        {
            calls++;
            var article = new NewsArticleDto("Title", "Summary", "reuters.com", "2026-12-08T00:00:00Z",
                "https://example.com/a", "2026-12-08T00:00:01Z", new[] { "AAPL" });
            return ValueTask.FromResult(new NewsResult("success", 1, new[] { article }));
        }

        var first = await cache.GetOrCreateAsync("news:portfolio:AAPL:10", Factory, options);
        var second = await cache.GetOrCreateAsync("news:portfolio:AAPL:10", Factory, options);

        Assert.Equal(1, calls);
        Assert.Equal(1, second.Count);
        Assert.Equal("https://example.com/a", second.Articles[0].Url);
        Assert.Equal(new[] { "AAPL" }, second.Articles[0].RelevantSymbols);
        Assert.Equal(first.Articles[0].Title, second.Articles[0].Title);
    }
}
