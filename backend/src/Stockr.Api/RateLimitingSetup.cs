using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace Stockr.Api;

/// <summary>Limits for the two rate-limit policies. <see cref="Default"/> holds the production values.</summary>
public sealed record RateLimitSettings(
    int GlobalPermitLimit,
    TimeSpan GlobalWindow,
    int GlobalQueueLimit,
    int LoginPermitLimit,
    TimeSpan LoginWindow,
    int LoginQueueLimit)
{
    public static RateLimitSettings Default { get; } = new(
        GlobalPermitLimit: 60,
        GlobalWindow: TimeSpan.FromMinutes(1),
        GlobalQueueLimit: 5,
        LoginPermitLimit: 10,
        LoginWindow: TimeSpan.FromMinutes(5),
        LoginQueueLimit: 0);
}

/// <summary>
/// Rate limiting and forwarded-header setup.
///
/// Each client gets its own fixed-window bucket (a plain AddFixedWindowLimiter is a single bucket
/// shared by every caller). Partitions:
/// - "fixed" (all controllers): authenticated user id, else client IP.
/// - "login" (login/register): always client IP, since callers aren't authenticated yet.
///
/// Limiter state is in-process. With several instances each keeps its own counters, so the
/// effective limit is up to N x the configured value. There's no first-party distributed
/// limiter for ASP.NET Core; if exact cross-instance limits are needed, a Redis-backed
/// limiter (e.g. the community RedisRateLimiting package) could replace these partitions.
/// </summary>
public static class RateLimitingSetup
{
    public const string GlobalPolicy = "fixed";
    public const string LoginPolicy = "login";

    public static IServiceCollection AddStockrRateLimiting(
        this IServiceCollection services, RateLimitSettings? settings = null)
    {
        settings ??= RateLimitSettings.Default;

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(GlobalPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    GetClientPartitionKey(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.GlobalPermitLimit,
                        Window = settings.GlobalWindow,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = settings.GlobalQueueLimit,
                    }));

            // Stricter limit for login to prevent brute force
            options.AddPolicy(LoginPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    GetIpPartitionKey(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.LoginPermitLimit,
                        Window = settings.LoginWindow,
                        QueueLimit = settings.LoginQueueLimit,
                    }));

            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsync(
                    """{"error":"Too many requests. Please try again later."}""",
                    cancellationToken);
            };
        });

        return services;
    }

    /// <summary>Authenticated user id when present, otherwise client IP.</summary>
    public static string GetClientPartitionKey(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrEmpty(userId))
                return "user:" + userId;
        }
        return GetIpPartitionKey(context);
    }

    public static string GetIpPartitionKey(HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress;
        if (ip is null) return "ip:unknown";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return "ip:" + ip;
    }

    /// <summary>
    /// Makes <c>HttpContext.Connection.RemoteIpAddress</c> the real client IP behind a proxy, so the
    /// IP partitions above aren't all the proxy's address. Only X-Forwarded-For is applied
    /// (scheme/host are left alone).
    ///
    /// Render's proxy IPs aren't published, so on Render (RENDER env var set) or when
    /// <c>ForwardedHeaders:TrustAllProxies=true</c> every upstream peer is trusted. That's safe only
    /// because the container isn't reachable except through Render's proxy. <c>ForwardLimit</c>
    /// (default 1, <c>ForwardedHeaders:ForwardLimit</c>) takes the right-most X-Forwarded-For entry,
    /// i.e. the address the proxy itself saw, so a client can't spoof its IP by sending its own header.
    /// Elsewhere only loopback proxies are trusted (framework default).
    /// </summary>
    public static IServiceCollection AddStockrForwardedHeaders(
        this IServiceCollection services, IConfiguration configuration)
    {
        var trustAll = configuration.GetValue<bool?>("ForwardedHeaders:TrustAllProxies")
            ?? !string.IsNullOrWhiteSpace(configuration["RENDER"]);
        var forwardLimit = configuration.GetValue<int?>("ForwardedHeaders:ForwardLimit") ?? 1;

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            options.ForwardLimit = forwardLimit;
            if (trustAll)
            {
                options.KnownProxies.Clear();
                options.KnownIPNetworks.Clear();
            }
        });

        return services;
    }
}
