using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Stockr.Api;

namespace Stockr.Tests.Api;

public class RateLimitingTests
{
    // Same policies/partitioning as production, with tiny limits and no queue so tests are fast.
    private static readonly RateLimitSettings TestSettings = new(
        GlobalPermitLimit: 2,
        GlobalWindow: TimeSpan.FromMinutes(5),
        GlobalQueueLimit: 0,
        LoginPermitLimit: 2,
        LoginWindow: TimeSpan.FromMinutes(5),
        LoginQueueLimit: 0);

    private static async Task<(WebApplication App, HttpClient Client)> StartAppAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:TrustAllProxies"] = "true",
        });
        builder.Services.AddStockrForwardedHeaders(builder.Configuration);
        builder.Services.AddStockrRateLimiting(TestSettings);

        var app = builder.Build();
        app.UseForwardedHeaders();
        app.UseRouting();
        // Stand-in for JWT auth: X-Test-User becomes the NameIdentifier claim.
        app.Use(async (context, next) =>
        {
            if (context.Request.Headers.TryGetValue("X-Test-User", out var user))
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, user.ToString()) }, "Test"));
            }
            await next();
        });
        app.UseRateLimiter();

        app.MapGet("/ping", () => Results.Ok()).RequireRateLimiting(RateLimitingSetup.GlobalPolicy);
        app.MapPost("/login", () => Results.Ok()).RequireRateLimiting(RateLimitingSetup.LoginPolicy);

        await app.StartAsync();
        return (app, app.GetTestClient());
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string path, string? forwardedFor = null, string? user = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);
        if (user is not null) request.Headers.Add("X-Test-User", user);
        return client.SendAsync(request);
    }

    [Fact]
    public void DefaultSettings_KeepProductionLimits()
    {
        var s = RateLimitSettings.Default;
        Assert.Equal(60, s.GlobalPermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(1), s.GlobalWindow);
        Assert.Equal(5, s.GlobalQueueLimit);
        Assert.Equal(10, s.LoginPermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(5), s.LoginWindow);
        Assert.Equal(0, s.LoginQueueLimit);
    }

    [Fact]
    public async Task GlobalPolicy_DifferentIps_GetIndependentBuckets()
    {
        var (app, client) = await StartAppAsync();
        await using var _ = app;

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ping", "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ping", "203.0.113.1")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAsync(client, HttpMethod.Get, "/ping", "203.0.113.1")).StatusCode);

        // A different client IP is unaffected by the first one's exhausted bucket.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ping", "203.0.113.2")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ping", "203.0.113.2")).StatusCode);
    }

    [Fact]
    public async Task GlobalPolicy_DifferentUsers_SameIp_GetIndependentBuckets()
    {
        var (app, client) = await StartAppAsync();
        await using var _ = app;

        const string sharedIp = "198.51.100.7";
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ping", sharedIp, user: "1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ping", sharedIp, user: "1")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAsync(client, HttpMethod.Get, "/ping", sharedIp, user: "1")).StatusCode);

        // User 2 behind the same IP has their own bucket, as does an anonymous caller on that IP.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ping", sharedIp, user: "2")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/ping", sharedIp)).StatusCode);
    }

    [Fact]
    public async Task LoginPolicy_PartitionsByIp()
    {
        var (app, client) = await StartAppAsync();
        await using var _ = app;

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/login", "192.0.2.10")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/login", "192.0.2.10")).StatusCode);
        var rejected = await SendAsync(client, HttpMethod.Post, "/login", "192.0.2.10");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("Too many requests", await rejected.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/login", "192.0.2.11")).StatusCode);
    }

    [Fact]
    public async Task SpoofedLeftmostForwardedFor_DoesNotEscapeBucket()
    {
        var (app, client) = await StartAppAsync();
        await using var _ = app;

        // Only the right-most entry (appended by the trusted proxy) is used, so a client that
        // prepends random addresses still lands in its real IP's bucket.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/login", "10.9.9.1, 192.0.2.50")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/login", "10.9.9.2, 192.0.2.50")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAsync(client, HttpMethod.Post, "/login", "10.9.9.3, 192.0.2.50")).StatusCode);
    }

    [Fact]
    public void PartitionKey_PrefersUserIdOverIp()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("::ffff:203.0.113.9");
        Assert.Equal("ip:203.0.113.9", RateLimitingSetup.GetClientPartitionKey(context));

        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, "42") }, "Test"));
        Assert.Equal("user:42", RateLimitingSetup.GetClientPartitionKey(context));
        Assert.Equal("ip:203.0.113.9", RateLimitingSetup.GetIpPartitionKey(context));
    }
}
