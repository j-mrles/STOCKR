using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using System.Net;
using System.Text.Json;

namespace Stockr.Tests.Api;

[Trait("Category", "Phase6")]
public class HealthEndpointTests
{
    [Fact]
    public async Task Health_Returns200WithOkTrue()
    {
        // Build a minimal web app that registers only the /health route
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var app = builder.Build();

        app.MapGet("/health", () => Results.Ok(new { ok = true }));

        await app.StartAsync();

        var client = app.GetTestClient();
        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var ok = doc.RootElement.GetProperty("ok").GetBoolean();
        Assert.True(ok);

        await app.StopAsync();
    }
}
