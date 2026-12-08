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

    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header
    });
    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// PostgreSQL (Supabase). Accepts either an Npgsql key/value string or a
// postgres:// URI (the format Supabase shows in its dashboard).
var configuredConnection = builder.Configuration.GetConnectionString("DefaultConnection");
var connectionString = DatabaseConnectionString.Normalize(
    string.IsNullOrWhiteSpace(configuredConnection)
        ? Environment.GetEnvironmentVariable("DATABASE_URL")
        : configuredConnection);

var frontendUrl = builder.Configuration.GetNonEmpty("FrontendUrl")
    ?? Environment.GetEnvironmentVariable("FRONTEND_URL")
    ?? "http://localhost:4200";
builder.Services.AddSingleton(new FrontendConfig(frontendUrl));

builder.Services.AddDbContext<StockrDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure(3)));

builder.Services.AddApplication();

// JWT Authentication
var jwtSecret = builder.Configuration.GetNonEmpty("Jwt:Secret")
    ?? Environment.GetEnvironmentVariable("JWT__SECRET")
    ?? throw new InvalidOperationException("Jwt:Secret is required.");

if (jwtSecret.Length < 32)
    throw new InvalidOperationException("Jwt:Secret must be at least 32 characters.");

builder.Services
    .AddAuthentication(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = true;
        options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "stockr-api",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "stockr-app",
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                System.Text.Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();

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
        // Production: explicit origins only — no localhost seed
        var allowedOrigins = new List<string>
        {
            // Hardcoded production origins as fallback — env vars override/extend these
            "https://stockr.trade",
            "https://www.stockr.trade",
            "https://gilded-druid-af962c.netlify.app"
        };

        var configuredFrontendUrl = builder.Configuration.GetNonEmpty("FrontendUrl")
            ?? Environment.GetEnvironmentVariable("FRONTEND_URL");
        if (!string.IsNullOrEmpty(configuredFrontendUrl) && !allowedOrigins.Contains(configuredFrontendUrl))
        {
            allowedOrigins.Add(configuredFrontendUrl);
        }

        // Add known deployment origins from environment
        var extraOrigins = Environment.GetEnvironmentVariable("ALLOWED_ORIGINS");
        if (!string.IsNullOrEmpty(extraOrigins))
        {
            foreach (var origin in extraOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!allowedOrigins.Contains(origin))
                    allowedOrigins.Add(origin);
            }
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
app.UseAuthentication();
app.UseAuthorization();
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

// Liveness endpoint — no DB hit; keeps Render container warm via cron-job.org ping
app.MapGet("/health", () => Results.Ok(new { ok = true }));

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

    // Warn about legacy Robinhood tokens stored with non-numeric UserId (old username-based format)
    try
    {
        var context = services.GetRequiredService<StockrDbContext>();
        var allUserIds = await context.RobinhoodTokens
            .Select(t => t.UserId)
            .ToListAsync();
        var legacyTokenCount = allUserIds.Count(id => !System.Text.RegularExpressions.Regex.IsMatch(id ?? "", @"^\d+$"));
        if (legacyTokenCount > 0)
        {
            var logger = services.GetRequiredService<ILogger<Program>>();
            logger.LogWarning(
                "Found {Count} legacy Robinhood tokens with non-numeric UserId — users may need to re-link Robinhood in Settings.",
                legacyTokenCount);
        }
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while checking for legacy Robinhood tokens.");
    }
}

app.Run();
