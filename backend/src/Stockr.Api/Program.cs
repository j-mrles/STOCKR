using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Stockr.Api;
using Stockr.Application;
using Stockr.Infrastructure;
using Stockr.Infrastructure.Data;

const string CorsPolicyName = "AllowFrontend";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "STOCKR API",
        Version = "v1",
        Description = "API for STOCKR - AI-powered sentiment analytics platform",
        Contact = new Microsoft.OpenApi.Models.OpenApiContact
        {
            Name = "STOCKR Development Team"
        }
    });
    
    // Enable XML documentation
    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

// Add SQLite database
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=stockr.db";

var frontendUrl = builder.Configuration["FrontendUrl"]
    ?? Environment.GetEnvironmentVariable("FRONTEND_URL")
    ?? "http://localhost:4200";
builder.Services.AddSingleton(new FrontendConfig(frontendUrl));

builder.Services.AddDbContext<StockrDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddCors(options =>
{
    // Allow localhost and local network IPs (for phone access)
    var allowedOrigins = new List<string> { "http://localhost:4200" };
    
    // Add common local network IP patterns if in Development
    if (builder.Environment.IsDevelopment())
    {
        allowedOrigins.AddRange(new[]
        {
            "http://127.0.0.1:4200",
            "http://0.0.0.0:4200"
        });
        
        // Allow any origin in development for easy local network access
        // In production, you should restrict this to specific domains
        options.AddPolicy(
            CorsPolicyName,
            policy => policy
                .SetIsOriginAllowed(origin => 
                {
                    // Allow localhost and local network IPs (192.168.x.x, 10.x.x.x, 172.16-31.x.x)
                    return origin.StartsWith("http://localhost") ||
                           origin.StartsWith("http://127.0.0.1") ||
                           origin.StartsWith("http://192.168.") ||
                           origin.StartsWith("http://10.") ||
                           origin.StartsWith("http://172.16.") ||
                           origin.StartsWith("http://172.17.") ||
                           origin.StartsWith("http://172.18.") ||
                           origin.StartsWith("http://172.19.") ||
                           origin.StartsWith("http://172.20.") ||
                           origin.StartsWith("http://172.21.") ||
                           origin.StartsWith("http://172.22.") ||
                           origin.StartsWith("http://172.23.") ||
                           origin.StartsWith("http://172.24.") ||
                           origin.StartsWith("http://172.25.") ||
                           origin.StartsWith("http://172.26.") ||
                           origin.StartsWith("http://172.27.") ||
                           origin.StartsWith("http://172.28.") ||
                           origin.StartsWith("http://172.29.") ||
                           origin.StartsWith("http://172.30.") ||
                           origin.StartsWith("http://172.31.");
                })
                .AllowAnyHeader()
                .AllowAnyMethod());
    }
    else
    {
        // Production: Get allowed origins from environment variable or use defaults
        var frontendUrl = builder.Configuration["FrontendUrl"];
        if (!string.IsNullOrEmpty(frontendUrl))
        {
            allowedOrigins.Add(frontendUrl);
        }
        
        // Also allow any .onrender.com subdomain (for Render preview deployments)
        options.AddPolicy(
            CorsPolicyName,
            policy => policy
                .SetIsOriginAllowed(origin => 
                {
                    // Allow specific origins from config
                    if (allowedOrigins.Any(allowed => origin == allowed || origin.StartsWith(allowed)))
                    {
                        return true;
                    }
                    
                    // Allow Render preview deployments
                    if (origin.Contains(".onrender.com"))
                    {
                        return true;
                    }
                    
                    // Allow common frontend hosting platforms and custom domains
                    if (origin.Contains(".netlify.app") ||
                        origin.Contains(".vercel.app") ||
                        origin.Contains(".pages.dev") ||
                        origin.Contains("stockr.trade"))
                    {
                        return true;
                    }
                    
                    return false;
                })
                .AllowAnyHeader()
                .AllowAnyMethod());
    }
});
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
    });

var app = builder.Build();

// Enable Swagger in all environments (useful for API testing on Render)
// Remove this in production if you want to disable API docs
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();

// Ensure routing runs before CORS so CORS can apply to controller endpoints + preflight requests.
app.UseRouting();
app.UseCors(CorsPolicyName);

// Health endpoint (useful for validating DB connectivity in production)
app.MapGet("/healthz", async (StockrDbContext dbContext, CancellationToken ct) =>
{
    static string DescribeException(Exception ex)
    {
        // Surface the exception chain without dumping secrets.
        var parts = new List<string>();
        var current = ex;
        var depth = 0;
        while (current is not null && depth++ < 5)
        {
            parts.Add($"{current.GetType().Name}: {current.Message}");
            current = current.InnerException;
        }
        return string.Join(" | ", parts);
    }

    bool? canConnect = null;
    try
    {
        canConnect = await dbContext.Database.CanConnectAsync(ct);

        // Verify the main table is reachable (will throw if schema/migrations are missing)
        _ = await dbContext.Users.AnyAsync(ct);

        var pendingMigrations = (await dbContext.Database.GetPendingMigrationsAsync(ct)).ToArray();

        return Results.Ok(new
        {
            ok = true,
            canConnect,
            pendingMigrationsCount = pendingMigrations.Length
        });
    }
    catch (Exception ex)
    {
        // Don't leak secrets; just enough to diagnose from the client side.
        return Results.Problem(
            title: "Backend unhealthy",
            detail: $"canConnect={canConnect?.ToString() ?? "unknown"}; {DescribeException(ex)}",
            statusCode: StatusCodes.Status500InternalServerError);
    }
});

app.MapControllers();

// Seed database on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<StockrDbContext>();
        await DatabaseSeeder.SeedAsync(context);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while seeding the database.");
    }
}

app.Run();
