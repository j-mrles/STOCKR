using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Stockr.Api;
using Stockr.Application;
using Stockr.Infrastructure;
using Stockr.Infrastructure.Data;

const string CorsPolicyName = "AllowFrontend";
const string RateLimitPolicy = "fixed";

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

// Rate limiting
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Global fixed window: 60 requests per minute per IP
    options.AddFixedWindowLimiter(RateLimitPolicy, opt =>
    {
        opt.PermitLimit = 60;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 5;
    });

    // Stricter limit for login to prevent brute force
    options.AddFixedWindowLimiter("login", opt =>
    {
        opt.PermitLimit = 10;
        opt.Window = TimeSpan.FromMinutes(5);
        opt.QueueLimit = 0;
    });

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            """{"error":"Too many requests. Please try again later."}""",
            cancellationToken);
    };
});

builder.Services.AddCors(options =>
{
    if (builder.Environment.IsDevelopment())
    {
        options.AddPolicy(
            CorsPolicyName,
            policy => policy
                .SetIsOriginAllowed(origin =>
                {
                    return origin.StartsWith("http://localhost") ||
                           origin.StartsWith("http://127.0.0.1") ||
                           origin.StartsWith("http://192.168.") ||
                           origin.StartsWith("http://10.");
                })
                .AllowAnyHeader()
                .AllowAnyMethod());
    }
    else
    {
        // Production: explicit origins only
        var allowedOrigins = new List<string> { "http://localhost:4200" };

        var configuredFrontendUrl = builder.Configuration["FrontendUrl"];
        if (!string.IsNullOrEmpty(configuredFrontendUrl))
        {
            allowedOrigins.Add(configuredFrontendUrl);
        }

        // Add known deployment origins from environment
        var extraOrigins = Environment.GetEnvironmentVariable("ALLOWED_ORIGINS");
        if (!string.IsNullOrEmpty(extraOrigins))
        {
            allowedOrigins.AddRange(extraOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        options.AddPolicy(
            CorsPolicyName,
            policy => policy
                .WithOrigins(allowedOrigins.ToArray())
                .AllowAnyHeader()
                .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS"));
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

// Security headers
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["X-XSS-Protection"] = "1; mode=block";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

// Swagger — development only
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

// HTTPS redirection in production
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Ensure routing runs before CORS so CORS can apply to controller endpoints + preflight requests.
app.UseRouting();
app.UseCors(CorsPolicyName);
app.UseRateLimiter();

// Health endpoint
app.MapGet("/healthz", async (StockrDbContext dbContext, CancellationToken ct) =>
{
    try
    {
        var canConnect = await dbContext.Database.CanConnectAsync(ct);
        return Results.Ok(new { ok = canConnect });
    }
    catch
    {
        return Results.Problem(
            title: "Backend unhealthy",
            statusCode: StatusCodes.Status500InternalServerError);
    }
});

app.MapControllers().RequireRateLimiting(RateLimitPolicy);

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
