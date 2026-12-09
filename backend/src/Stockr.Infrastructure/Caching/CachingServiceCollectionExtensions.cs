using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Stockr.Infrastructure.Caching;

/// <summary>
/// Registers the app's cache. Services depend on <see cref="HybridCache"/>: an in-process L1
/// plus an optional shared L2 (<see cref="Microsoft.Extensions.Caching.Distributed.IDistributedCache"/>).
///
/// - Redis configured (<c>ConnectionStrings:Redis</c> or <c>REDIS_URL</c>): Redis is the L2,
///   so every instance shares cached entries.
/// - Not configured: in-memory distributed cache only, so a single instance behaves exactly
///   as it did with <c>IMemoryCache</c>.
///
/// Values are serialized with System.Text.Json (HybridCache's default for non-string types).
/// </summary>
public static class CachingServiceCollectionExtensions
{
    /// <summary>Key prefix inside Redis, so a shared Redis instance can't collide with other apps.</summary>
    public const string RedisInstanceName = "stockr:";

    public static IServiceCollection AddStockrCaching(this IServiceCollection services, IConfiguration? configuration)
    {
        var redis = GetRedisConfiguration(configuration);
        if (redis is not null)
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redis;
                options.InstanceName = RedisInstanceName;
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }

        // AddHybridCache also registers IMemoryCache for its L1.
        services.AddHybridCache();
        return services;
    }

    /// <summary>
    /// Returns a StackExchange.Redis configuration string, or null when Redis isn't configured.
    /// Accepts either a StackExchange.Redis string ("host:6379,password=...") or a URL
    /// ("redis://user:pass@host:6379", "rediss://..." for TLS) as Render Key Value provides.
    /// </summary>
    public static string? GetRedisConfiguration(IConfiguration? configuration)
    {
        if (configuration is null) return null;
        var raw = configuration.GetNonEmpty("ConnectionStrings:Redis")
            ?? configuration.GetNonEmpty("REDIS_URL");
        return raw is null ? null : NormalizeRedisConnectionString(raw);
    }

    public static string NormalizeRedisConnectionString(string value)
    {
        value = value.Trim();
        if (!value.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) &&
            !value.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        var uri = new Uri(value);
        var parts = new List<string> { $"{uri.Host}:{(uri.Port > 0 ? uri.Port : 6379)}" };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var userInfo = uri.UserInfo.Split(':', 2);
            var user = Uri.UnescapeDataString(userInfo[0]);
            var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null;
            if (password is null)
            {
                // "redis://:password@host" has an empty user; "redis://password@host" is password-only.
                password = user;
                user = string.Empty;
            }
            if (!string.IsNullOrEmpty(user) && user != "default") parts.Add($"user={user}");
            if (!string.IsNullOrEmpty(password)) parts.Add($"password={password}");
        }

        if (uri.Scheme.Equals("rediss", StringComparison.OrdinalIgnoreCase)) parts.Add("ssl=true");

        var db = uri.AbsolutePath.Trim('/');
        if (int.TryParse(db, out var dbIndex)) parts.Add($"defaultDatabase={dbIndex}");

        // Don't fail app startup if Redis is briefly unreachable; the client keeps retrying.
        parts.Add("abortConnect=false");
        return string.Join(",", parts);
    }
}
