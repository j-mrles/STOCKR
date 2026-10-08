# Multi-User Auth & Watchlist Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace fake base64 token with real JWT, add self-service registration, and persist per-user watchlists to SQLite.

**Architecture:** JWT Bearer middleware (ASP.NET Core shared framework, no extra NuGet). `IJwtTokenService` in Application layer, implementation in Infrastructure. New `WatchlistItem` entity with `(UserId, Symbol)` unique index. Angular HTTP interceptor attaches the token; `WatchlistService` replaces in-memory signal.

**Tech Stack:** .NET 10 / ASP.NET Core JWT Bearer, EF Core 9 / SQLite, Angular 17 signals + `HttpClient` interceptors, xUnit + Moq.

**Spec:** `docs/superpowers/specs/2026-10-08-multi-user-auth-watchlist-design.md`

## Global Constraints

- Target framework: `net10.0` throughout
- JWT algorithm: HS256; secret must be 32+ characters; reject at startup if shorter
- Password hashing: BCrypt via `BCrypt.Net-Next` (already in Infrastructure)
- Symbol format: 1–10 chars, `[A-Za-z0-9.]` — validated in both controller and service
- All watchlist endpoints require `[Authorize]`
- Register endpoint uses the existing `"login"` rate-limit policy (10 req / 5 min)
- Angular standalone components only — no NgModules
- Do not break existing tests; update the three tests that assert base64 token behavior

## Review Focus

- **Duplicate registration:** POST /api/auth/register with an existing username must return 409, not 500 — tested in Task 2
- **Expired/tampered JWT:** requests with invalid tokens must return 401, not crash — tested in Task 1 (JWT middleware rejects automatically; verify with integration test)
- **Watchlist symbol injection:** `DELETE /api/watchlist/AAPL;DROP TABLE` must be rejected by symbol validation — tested in Task 4
- **Empty watchlist on first login:** GET /api/watchlist for a brand-new user must return `[]` not 404 — tested in Task 4
- **Frontend token missing:** if `AuthService.getToken()` returns null, the interceptor must not send `Authorization: null` — tested in Task 5

---

## Task 1: Real JWT — token generation + validation middleware

**Files:**
- Create: `backend/src/Stockr.Application/Auth/Abstractions/UserValidationResult.cs`
- Modify: `backend/src/Stockr.Application/Auth/Abstractions/IUserCredentialValidator.cs`
- Create: `backend/src/Stockr.Application/Auth/Abstractions/IJwtTokenService.cs`
- Modify: `backend/src/Stockr.Application/Auth/Login/LoginCommandHandler.cs`
- Modify: `backend/src/Stockr.Infrastructure/Authentication/DatabaseCredentialValidator.cs`
- Create: `backend/src/Stockr.Infrastructure/Authentication/JwtTokenService.cs`
- Modify: `backend/src/Stockr.Infrastructure/Auth/CurrentUserService.cs`
- Modify: `backend/src/Stockr.Infrastructure/DependencyInjection.cs`
- Modify: `backend/src/Stockr.Api/appsettings.json`
- Modify: `backend/src/Stockr.Api/appsettings.Development.json`
- Modify: `backend/src/Stockr.Api/Program.cs`
- Modify: `backend/tests/Stockr.Tests/Application/LoginCommandHandlerTests.cs`
- Modify: `backend/tests/Stockr.Tests/Infrastructure/DatabaseCredentialValidatorTests.cs`

**Interfaces:**
- Produces: `IJwtTokenService.Generate(int userId, string username): string`
- Produces: `IUserCredentialValidator.ValidateAsync(...): Task<UserValidationResult?>`
- Produces: `ICurrentUserService.GetUserId(): string` (returns userId as string, same signature — now reads from JWT claim)

- [ ] **Step 1: Create `UserValidationResult`**

Create `backend/src/Stockr.Application/Auth/Abstractions/UserValidationResult.cs`:

```csharp
namespace Stockr.Application.Auth.Abstractions;

public sealed record UserValidationResult(int UserId, string Username);
```

- [ ] **Step 2: Update `IUserCredentialValidator` to return user info**

Replace content of `backend/src/Stockr.Application/Auth/Abstractions/IUserCredentialValidator.cs`:

```csharp
namespace Stockr.Application.Auth.Abstractions;

public interface IUserCredentialValidator
{
    /// <summary>
    /// Validates credentials. Returns user info on success, null on failure.
    /// </summary>
    Task<UserValidationResult?> ValidateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default);
}
```

- [ ] **Step 3: Create `IJwtTokenService`**

Create `backend/src/Stockr.Application/Auth/Abstractions/IJwtTokenService.cs`:

```csharp
namespace Stockr.Application.Auth.Abstractions;

public interface IJwtTokenService
{
    string Generate(int userId, string username);
}
```

- [ ] **Step 4: Write failing tests for updated `LoginCommandHandler`**

Replace `backend/tests/Stockr.Tests/Application/LoginCommandHandlerTests.cs`:

```csharp
using Moq;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Auth.Login;

namespace Stockr.Tests.Application;

public class LoginCommandHandlerTests
{
    private readonly Mock<IUserCredentialValidator> _validatorMock = new();
    private readonly Mock<IJwtTokenService> _jwtMock = new();
    private readonly LoginCommandHandler _handler;

    public LoginCommandHandlerTests()
    {
        _handler = new LoginCommandHandler(_validatorMock.Object, _jwtMock.Object);
    }

    [Fact]
    public async Task HandleAsync_ValidCredentials_ReturnsAuthenticatedWithToken()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync("jmrles", "123", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserValidationResult(1, "jmrles"));
        _jwtMock
            .Setup(j => j.Generate(1, "jmrles"))
            .Returns("fake.jwt.token");

        var result = await _handler.HandleAsync(new LoginCommand("jmrles", "123"));

        Assert.True(result.IsAuthenticated);
        Assert.Equal("fake.jwt.token", result.Token);
        Assert.Null(result.Message);
    }

    [Fact]
    public async Task HandleAsync_InvalidCredentials_ReturnsNotAuthenticated()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync("wrong", "bad", It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserValidationResult?)null);

        var result = await _handler.HandleAsync(new LoginCommand("wrong", "bad"));

        Assert.False(result.IsAuthenticated);
        Assert.Null(result.Token);
        Assert.Equal("Invalid credentials.", result.Message);
    }

    [Fact]
    public async Task HandleAsync_NullCommand_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _handler.HandleAsync(null!));
    }

    [Fact]
    public void Constructor_NullValidator_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => new LoginCommandHandler(null!, _jwtMock.Object));
    }

    [Fact]
    public void Constructor_NullJwtService_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => new LoginCommandHandler(_validatorMock.Object, null!));
    }
}
```

- [ ] **Step 5: Run tests — expect compile error (handler signature not updated yet)**

```bash
cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests/Stockr.Tests.csproj --no-build 2>&1 | tail -20
```

Expected: build failure mentioning `LoginCommandHandler` constructor.

- [ ] **Step 6: Update `LoginCommandHandler`**

Replace `backend/src/Stockr.Application/Auth/Login/LoginCommandHandler.cs`:

```csharp
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Auth.Login;

public sealed class LoginCommandHandler : ICommandHandler<LoginCommand, LoginResult>
{
    private readonly IUserCredentialValidator _credentialValidator;
    private readonly IJwtTokenService _jwtTokenService;

    public LoginCommandHandler(
        IUserCredentialValidator credentialValidator,
        IJwtTokenService jwtTokenService)
    {
        ArgumentNullException.ThrowIfNull(credentialValidator);
        ArgumentNullException.ThrowIfNull(jwtTokenService);
        _credentialValidator = credentialValidator;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<LoginResult> HandleAsync(
        LoginCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await _credentialValidator.ValidateAsync(
            command.Username,
            command.Password,
            cancellationToken);

        if (user is null)
            return new LoginResult(false, null, "Invalid credentials.");

        var token = _jwtTokenService.Generate(user.UserId, user.Username);
        return new LoginResult(true, token, null);
    }
}
```

- [ ] **Step 7: Update `DatabaseCredentialValidator` to return user info**

Replace `backend/src/Stockr.Infrastructure/Authentication/DatabaseCredentialValidator.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Stockr.Application.Auth.Abstractions;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Authentication;

public sealed class DatabaseCredentialValidator : IUserCredentialValidator
{
    private readonly StockrDbContext _dbContext;

    public DatabaseCredentialValidator(StockrDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<UserValidationResult?> ValidateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return null;

        var user = await _dbContext.Users
            .FirstOrDefaultAsync(
                u => u.Username.ToLower() == username.ToLower(),
                cancellationToken);

        if (user is null)
            return null;

        if (!BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return null;

        return new UserValidationResult(user.Id, user.Username);
    }
}
```

- [ ] **Step 8: Update `DatabaseCredentialValidatorTests`**

Replace `backend/tests/Stockr.Tests/Infrastructure/DatabaseCredentialValidatorTests.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Stockr.Domain.Users;
using Stockr.Infrastructure.Authentication;
using Stockr.Infrastructure.Data;

namespace Stockr.Tests.Infrastructure;

public class DatabaseCredentialValidatorTests
{
    private static StockrDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<StockrDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new StockrDbContext(options);
    }

    [Fact]
    public async Task ValidateAsync_CorrectCredentials_ReturnsUserResult()
    {
        using var context = CreateContext();
        context.Users.Add(new User
        {
            Username = "testuser",
            Email = "test@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correctpassword"),
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();

        var validator = new DatabaseCredentialValidator(context);
        var result = await validator.ValidateAsync("testuser", "correctpassword");

        Assert.NotNull(result);
        Assert.Equal("testuser", result.Username);
        Assert.True(result.UserId > 0);
    }

    [Fact]
    public async Task ValidateAsync_WrongPassword_ReturnsNull()
    {
        using var context = CreateContext();
        context.Users.Add(new User
        {
            Username = "testuser",
            Email = "test@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("correctpassword"),
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();

        var validator = new DatabaseCredentialValidator(context);
        var result = await validator.ValidateAsync("testuser", "wrongpassword");

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateAsync_UnknownUser_ReturnsNull()
    {
        using var context = CreateContext();
        var validator = new DatabaseCredentialValidator(context);

        var result = await validator.ValidateAsync("nobody", "pass");

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateAsync_EmptyUsername_ReturnsNull()
    {
        using var context = CreateContext();
        var validator = new DatabaseCredentialValidator(context);

        var result = await validator.ValidateAsync("", "pass");

        Assert.Null(result);
    }

    [Fact]
    public void Constructor_NullContext_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new DatabaseCredentialValidator(null!));
    }
}
```

- [ ] **Step 9: Create `JwtTokenService`**

Create `backend/src/Stockr.Infrastructure/Authentication/JwtTokenService.cs`:

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Stockr.Application.Auth.Abstractions;

namespace Stockr.Infrastructure.Authentication;

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly string _secret;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _expirationHours;

    public JwtTokenService(IConfiguration configuration)
    {
        _secret = configuration["Jwt:Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret is required.");

        if (_secret.Length < 32)
            throw new InvalidOperationException("Jwt:Secret must be at least 32 characters.");

        _issuer = configuration["Jwt:Issuer"] ?? "stockr-api";
        _audience = configuration["Jwt:Audience"] ?? "stockr-app";
        _expirationHours = int.TryParse(configuration["Jwt:ExpirationHours"], out var h) ? h : 24;
    }

    public string Generate(int userId, string username)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, username),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(_expirationHours),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

- [ ] **Step 10: Update `CurrentUserService` to read JWT claims**

Replace `backend/src/Stockr.Infrastructure/Auth/CurrentUserService.cs`:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Stockr.Application.Auth.Abstractions;

namespace Stockr.Infrastructure.Auth;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string GetUserId()
    {
        var userId = _httpContextAccessor.HttpContext?.User
            .FindFirstValue(ClaimTypes.NameIdentifier);
        return userId ?? "0";
    }
}
```

- [ ] **Step 11: Add JWT settings to `appsettings.json`**

Add the `"Jwt"` block to `backend/src/Stockr.Api/appsettings.json` (inside the root object, alongside existing keys):

```json
"Jwt": {
  "Secret": "",
  "Issuer": "stockr-api",
  "Audience": "stockr-app",
  "ExpirationHours": 24
}
```

- [ ] **Step 12: Add JWT dev secret to `appsettings.Development.json`**

Add to `backend/src/Stockr.Api/appsettings.Development.json`:

```json
"Jwt": {
  "Secret": "dev-super-secret-key-at-least-32-chars!",
  "Issuer": "stockr-api",
  "Audience": "stockr-app",
  "ExpirationHours": 24
}
```

- [ ] **Step 13: Configure JWT Bearer in `Program.cs`**

Add the following block to `Program.cs` after `builder.Services.AddApplication();` and before `builder.Services.AddInfrastructure();`:

```csharp
// JWT Authentication
var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? Environment.GetEnvironmentVariable("JWT__SECRET")
    ?? throw new InvalidOperationException("Jwt:Secret is required.");

if (jwtSecret.Length < 32)
    throw new InvalidOperationException("Jwt:Secret must be at least 32 characters.");

builder.Services
    .AddAuthentication(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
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
```

Also add Swagger JWT support by updating the `AddSwaggerGen` call — after the `IncludeXmlComments` block, add:

```csharp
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
```

Then add `app.UseAuthentication();` and `app.UseAuthorization();` in the middleware pipeline after `app.UseCors(CorsPolicyName);`:

```csharp
app.UseAuthentication();
app.UseAuthorization();
```

- [ ] **Step 14: Register `IJwtTokenService` and update `ICommandHandler<LoginCommand>` in DI**

In `backend/src/Stockr.Infrastructure/DependencyInjection.cs`, add:

```csharp
services.AddScoped<IJwtTokenService, JwtTokenService>();
```

Add the using at the top:

```csharp
using Stockr.Application.Auth.Abstractions;
using Stockr.Infrastructure.Authentication;
```

In `backend/src/Stockr.Application/DependencyInjection.cs`, update `LoginCommandHandler` registration — it now needs `IJwtTokenService` injected, but since it's resolved from DI this just means `IJwtTokenService` must be registered (done above). No change needed here.

- [ ] **Step 15: Run all tests**

```bash
cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests/Stockr.Tests.csproj -v minimal
```

Expected: all tests pass.

- [ ] **Step 16: Smoke-test login manually**

```bash
cd /Users/jmrles/DEV/STOCKR && make run-backend-local &
sleep 4
curl -s -X POST http://localhost:5100/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"jmrles","password":"123"}' | python3 -m json.tool
```

Expected: response with `isAuthenticated: true` and a three-part JWT (`xxxxx.yyyyy.zzzzz`).

- [ ] **Step 17: Commit**

```bash
cd /Users/jmrles/DEV/STOCKR/backend
git add -A
git commit -m "feat: replace fake base64 token with real HS256 JWT"
```

---

## Task 2: User registration endpoint

**Files:**
- Create: `backend/src/Stockr.Application/Auth/Abstractions/IUserRepository.cs`
- Create: `backend/src/Stockr.Application/Auth/Register/RegisterCommand.cs`
- Create: `backend/src/Stockr.Application/Auth/Register/RegisterResult.cs`
- Create: `backend/src/Stockr.Application/Auth/Register/RegisterCommandHandler.cs`
- Create: `backend/src/Stockr.Infrastructure/Persistence/UserRepository.cs`
- Create: `backend/src/Stockr.Api/Contracts/Auth/RegisterRequest.cs`
- Create: `backend/src/Stockr.Api/Contracts/Auth/RegisterResponse.cs`
- Modify: `backend/src/Stockr.Api/Controllers/AuthController.cs`
- Modify: `backend/src/Stockr.Application/DependencyInjection.cs`
- Modify: `backend/src/Stockr.Infrastructure/DependencyInjection.cs`
- Create: `backend/tests/Stockr.Tests/Application/RegisterCommandHandlerTests.cs`

**Interfaces:**
- Consumes: `IJwtTokenService.Generate(int userId, string username): string`
- Produces: `POST /api/auth/register` → `RegisterResponse { IsSuccess, Token?, Message? }`

- [ ] **Step 1: Create `IUserRepository`**

Create `backend/src/Stockr.Application/Auth/Abstractions/IUserRepository.cs`:

```csharp
using Stockr.Domain.Users;

namespace Stockr.Application.Auth.Abstractions;

public interface IUserRepository
{
    Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);
    /// <summary>Accepts plain-text password. Hashing is the repository's responsibility.</summary>
    Task<User> CreateAsync(string username, string email, string password, CancellationToken ct = default);
}
```

- [ ] **Step 2: Create `RegisterCommand` and `RegisterResult`**

Create `backend/src/Stockr.Application/Auth/Register/RegisterCommand.cs`:

```csharp
using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Auth.Register;

public sealed record RegisterCommand(string Username, string Email, string Password)
    : ICommand<RegisterResult>;
```

Create `backend/src/Stockr.Application/Auth/Register/RegisterResult.cs`:

```csharp
namespace Stockr.Application.Auth.Register;

public sealed record RegisterResult(bool IsSuccess, string? Token, string? Message);
```

- [ ] **Step 3: Write failing tests for `RegisterCommandHandler`**

Create `backend/tests/Stockr.Tests/Application/RegisterCommandHandlerTests.cs`:

```csharp
using Moq;
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Auth.Register;
using Stockr.Domain.Users;

namespace Stockr.Tests.Application;

public class RegisterCommandHandlerTests
{
    private readonly Mock<IUserRepository> _repoMock = new();
    private readonly Mock<IJwtTokenService> _jwtMock = new();
    private readonly RegisterCommandHandler _handler;

    public RegisterCommandHandlerTests()
    {
        _handler = new RegisterCommandHandler(_repoMock.Object, _jwtMock.Object);
    }

    [Fact]
    public async Task HandleAsync_NewUser_ReturnsSuccessWithToken()
    {
        _repoMock.Setup(r => r.UsernameExistsAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repoMock.Setup(r => r.EmailExistsAsync("alice@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repoMock.Setup(r => r.CreateAsync("alice", "alice@example.com", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = 42, Username = "alice", Email = "alice@example.com", PasswordHash = "hash" });
        _jwtMock.Setup(j => j.Generate(42, "alice")).Returns("new.jwt.token");

        var result = await _handler.HandleAsync(new RegisterCommand("alice", "alice@example.com", "password123"));

        Assert.True(result.IsSuccess);
        Assert.Equal("new.jwt.token", result.Token);
        Assert.Null(result.Message);
    }

    [Fact]
    public async Task HandleAsync_DuplicateUsername_ReturnsFailure()
    {
        _repoMock.Setup(r => r.UsernameExistsAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _handler.HandleAsync(new RegisterCommand("alice", "alice@example.com", "password123"));

        Assert.False(result.IsSuccess);
        Assert.Null(result.Token);
        Assert.Equal("Username is already taken.", result.Message);
    }

    [Fact]
    public async Task HandleAsync_DuplicateEmail_ReturnsFailure()
    {
        _repoMock.Setup(r => r.UsernameExistsAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repoMock.Setup(r => r.EmailExistsAsync("alice@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _handler.HandleAsync(new RegisterCommand("alice", "alice@example.com", "password123"));

        Assert.False(result.IsSuccess);
        Assert.Null(result.Token);
        Assert.Equal("Email is already registered.", result.Message);
    }

    [Fact]
    public async Task HandleAsync_NullCommand_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _handler.HandleAsync(null!));
    }
}
```

- [ ] **Step 4: Run tests — expect compile error (handler not created yet)**

```bash
cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests/Stockr.Tests.csproj --no-build 2>&1 | tail -10
```

Expected: build failure mentioning `RegisterCommandHandler`.

- [ ] **Step 5: Implement `RegisterCommandHandler`**

Create `backend/src/Stockr.Application/Auth/Register/RegisterCommandHandler.cs`:

```csharp
using Stockr.Application.Auth.Abstractions;
using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Auth.Register;

public sealed class RegisterCommandHandler : ICommandHandler<RegisterCommand, RegisterResult>
{
    private readonly IUserRepository _userRepository;
    private readonly IJwtTokenService _jwtTokenService;

    public RegisterCommandHandler(IUserRepository userRepository, IJwtTokenService jwtTokenService)
    {
        ArgumentNullException.ThrowIfNull(userRepository);
        ArgumentNullException.ThrowIfNull(jwtTokenService);
        _userRepository = userRepository;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<RegisterResult> HandleAsync(
        RegisterCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await _userRepository.UsernameExistsAsync(command.Username, cancellationToken))
            return new RegisterResult(false, null, "Username is already taken.");

        if (await _userRepository.EmailExistsAsync(command.Email, cancellationToken))
            return new RegisterResult(false, null, "Email is already registered.");

        var user = await _userRepository.CreateAsync(
            command.Username, command.Email, command.Password, cancellationToken);

        var token = _jwtTokenService.Generate(user.Id, user.Username);
        return new RegisterResult(true, token, null);
    }
}
```

Note: Password hashing happens in `UserRepository.CreateAsync` (Infrastructure layer) — BCrypt stays out of the Application project.

- [ ] **Step 6: Run tests**

```bash
cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests/Stockr.Tests.csproj -v minimal
```

Expected: all tests pass including the new register tests.

- [ ] **Step 7: Implement `UserRepository`**

Create `backend/src/Stockr.Infrastructure/Persistence/UserRepository.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Stockr.Application.Auth.Abstractions;
using Stockr.Domain.Users;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Persistence;

public sealed class UserRepository : IUserRepository
{
    private readonly StockrDbContext _dbContext;

    public UserRepository(StockrDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default) =>
        _dbContext.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct);

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
        _dbContext.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower(), ct);

    public async Task<User> CreateAsync(
        string username, string email, string password, CancellationToken ct = default)
    {
        var user = new User
        {
            Username = username,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(ct);
        return user;
    }
}
```

- [ ] **Step 8: Create API contracts**

Create `backend/src/Stockr.Api/Contracts/Auth/RegisterRequest.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace Stockr.Api.Contracts.Auth;

public sealed class RegisterRequest
{
    [Required, MinLength(3), MaxLength(100)]
    public string Username { get; init; } = string.Empty;

    [Required, EmailAddress, MaxLength(255)]
    public string Email { get; init; } = string.Empty;

    [Required, MinLength(6), MaxLength(100)]
    public string Password { get; init; } = string.Empty;
}
```

Create `backend/src/Stockr.Api/Contracts/Auth/RegisterResponse.cs`:

```csharp
namespace Stockr.Api.Contracts.Auth;

public sealed record RegisterResponse(bool IsSuccess, string? Token, string? Message);
```

- [ ] **Step 9: Add `/api/auth/register` to `AuthController`**

Add this method inside `AuthController.cs` (alongside the existing `Login` method):

```csharp
/// <summary>Registers a new user and returns a JWT token</summary>
[HttpPost("register")]
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
[ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status200OK)]
[ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(RegisterResponse), StatusCodes.Status409Conflict)]
public async Task<ActionResult<RegisterResponse>> Register(
    [FromBody] RegisterRequest request,
    CancellationToken cancellationToken)
{
    if (request is null)
        return BadRequest(new RegisterResponse(false, null, "Request payload is required."));

    try
    {
        var command = new Stockr.Application.Auth.Register.RegisterCommand(
            request.Username, request.Email, request.Password);

        var result = await _commandDispatcher
            .DispatchAsync<Stockr.Application.Auth.Register.RegisterCommand,
                           Stockr.Application.Auth.Register.RegisterResult>(command, cancellationToken);

        if (!result.IsSuccess)
            return Conflict(new RegisterResponse(false, null, result.Message));

        return Ok(new RegisterResponse(true, result.Token, null));
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Unhandled error during registration.");
        return StatusCode(StatusCodes.Status500InternalServerError,
            new RegisterResponse(false, null, "Registration service unavailable. Please try again."));
    }
}
```

Also add the required `using` at the top of `AuthController.cs`:

```csharp
using Stockr.Api.Contracts.Auth;
```

- [ ] **Step 10: Register handlers in DI**

In `backend/src/Stockr.Application/DependencyInjection.cs`, add:

```csharp
using Stockr.Application.Auth.Register;

// inside AddApplication():
services.AddScoped<ICommandHandler<RegisterCommand, RegisterResult>, RegisterCommandHandler>();
```

In `backend/src/Stockr.Infrastructure/DependencyInjection.cs`, add:

```csharp
using Stockr.Application.Auth.Abstractions;
using Stockr.Infrastructure.Persistence;

// inside AddInfrastructure():
services.AddScoped<IUserRepository, UserRepository>();
```

- [ ] **Step 11: Smoke-test registration**

```bash
curl -s -X POST http://localhost:5100/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username":"testuser","email":"test@example.com","password":"password123"}' | python3 -m json.tool
```

Expected: `isSuccess: true` with a JWT token.

```bash
# Duplicate username → 409
curl -s -o /dev/null -w "%{http_code}" -X POST http://localhost:5100/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username":"testuser","email":"other@example.com","password":"password123"}'
```

Expected: `409`.

- [ ] **Step 12: Commit**

```bash
cd /Users/jmrles/DEV/STOCKR/backend
git add -A
git commit -m "feat: add user registration endpoint with JWT response"
```

---

## Task 3: WatchlistItem entity + migration

**Files:**
- Create: `backend/src/Stockr.Domain/Watchlist/WatchlistItem.cs`
- Modify: `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs`
- Create: EF migration `AddWatchlistItems`

**Interfaces:**
- Produces: `DbSet<WatchlistItem> WatchlistItems` on `StockrDbContext`

- [ ] **Step 1: Create `WatchlistItem` entity**

Create `backend/src/Stockr.Domain/Watchlist/WatchlistItem.cs`:

```csharp
namespace Stockr.Domain.Watchlist;

public class WatchlistItem
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}
```

- [ ] **Step 2: Add `DbSet` and configure entity in `StockrDbContext`**

In `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs`:

Add the using at the top:

```csharp
using Stockr.Domain.Watchlist;
```

Add the DbSet property:

```csharp
public DbSet<WatchlistItem> WatchlistItems { get; set; }
```

Add entity configuration inside `OnModelCreating` (after the existing configurations):

```csharp
modelBuilder.Entity<WatchlistItem>(entity =>
{
    entity.ToTable("WatchlistItems");
    entity.HasKey(e => e.Id);
    entity.HasIndex(e => new { e.UserId, e.Symbol }).IsUnique();
    entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
});
```

- [ ] **Step 3: Generate EF migration**

```bash
cd /Users/jmrles/DEV/STOCKR/backend
dotnet ef migrations add AddWatchlistItems \
  --project src/Stockr.Infrastructure/Stockr.Infrastructure.csproj \
  --startup-project src/Stockr.Api/Stockr.Api.csproj
```

Expected: new migration files in `src/Stockr.Infrastructure/Migrations/`.

- [ ] **Step 4: Verify migration builds and applies**

```bash
dotnet build backend/src/Stockr.Api/Stockr.Api.csproj -c Debug
```

The migration runs automatically at startup via `DatabaseSeeder.SeedAsync` which calls `MigrateAsync()`.

- [ ] **Step 5: Commit**

```bash
cd /Users/jmrles/DEV/STOCKR/backend
git add -A
git commit -m "feat: add WatchlistItems table migration"
```

---

## Task 4: Watchlist API (GET / POST / DELETE)

**Files:**
- Create: `backend/src/Stockr.Application/Watchlist/GetWatchlist/GetWatchlistQuery.cs`
- Create: `backend/src/Stockr.Application/Watchlist/GetWatchlist/GetWatchlistQueryHandler.cs`
- Create: `backend/src/Stockr.Application/Watchlist/AddWatchlistItem/AddWatchlistItemCommand.cs`
- Create: `backend/src/Stockr.Application/Watchlist/AddWatchlistItem/AddWatchlistItemCommandHandler.cs`
- Create: `backend/src/Stockr.Application/Watchlist/RemoveWatchlistItem/RemoveWatchlistItemCommand.cs`
- Create: `backend/src/Stockr.Application/Watchlist/RemoveWatchlistItem/RemoveWatchlistItemCommandHandler.cs`
- Create: `backend/src/Stockr.Application/Watchlist/Abstractions/IWatchlistRepository.cs`
- Create: `backend/src/Stockr.Infrastructure/Persistence/WatchlistRepository.cs`
- Create: `backend/src/Stockr.Api/Controllers/WatchlistController.cs`
- Modify: `backend/src/Stockr.Application/DependencyInjection.cs`
- Modify: `backend/src/Stockr.Infrastructure/DependencyInjection.cs`
- Create: `backend/tests/Stockr.Tests/Application/WatchlistTests.cs`

**Interfaces:**
- Consumes: `ICurrentUserService.GetUserId(): string`
- Produces: `GET /api/watchlist` → `string[]`, `POST /api/watchlist` → `201`, `DELETE /api/watchlist/{symbol}` → `204`

Note: The CQRS infrastructure has `ICommand<TResult>` and `ICommandHandler`. For queries, use the same `ICommandHandler` pattern with a query object — this codebase does not have a separate `IQueryHandler`.

- [ ] **Step 1: Create watchlist repository interface**

Create `backend/src/Stockr.Application/Watchlist/Abstractions/IWatchlistRepository.cs`:

```csharp
namespace Stockr.Application.Watchlist.Abstractions;

public interface IWatchlistRepository
{
    Task<IReadOnlyList<string>> GetSymbolsAsync(int userId, CancellationToken ct = default);
    Task AddAsync(int userId, string symbol, CancellationToken ct = default);
    Task RemoveAsync(int userId, string symbol, CancellationToken ct = default);
}
```

- [ ] **Step 2: Create query and command records**

Create `backend/src/Stockr.Application/Watchlist/GetWatchlist/GetWatchlistQuery.cs`:

```csharp
using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Watchlist.GetWatchlist;

public sealed record GetWatchlistQuery(int UserId) : ICommand<IReadOnlyList<string>>;
```

Create `backend/src/Stockr.Application/Watchlist/AddWatchlistItem/AddWatchlistItemCommand.cs`:

```csharp
using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Watchlist.AddWatchlistItem;

public sealed record AddWatchlistItemCommand(int UserId, string Symbol) : ICommand<bool>;
```

Create `backend/src/Stockr.Application/Watchlist/RemoveWatchlistItem/RemoveWatchlistItemCommand.cs`:

```csharp
using Stockr.Application.Common.Cqrs;

namespace Stockr.Application.Watchlist.RemoveWatchlistItem;

public sealed record RemoveWatchlistItemCommand(int UserId, string Symbol) : ICommand<bool>;
```

- [ ] **Step 3: Write failing tests**

Create `backend/tests/Stockr.Tests/Application/WatchlistTests.cs`:

```csharp
using Moq;
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Application.Watchlist.GetWatchlist;
using Stockr.Application.Watchlist.AddWatchlistItem;
using Stockr.Application.Watchlist.RemoveWatchlistItem;

namespace Stockr.Tests.Application;

public class WatchlistTests
{
    private readonly Mock<IWatchlistRepository> _repoMock = new();

    [Fact]
    public async Task GetWatchlist_ReturnsUserSymbols()
    {
        _repoMock.Setup(r => r.GetSymbolsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { "AAPL", "NVDA" });

        var handler = new GetWatchlistQueryHandler(_repoMock.Object);
        var result = await handler.HandleAsync(new GetWatchlistQuery(1));

        Assert.Equal(new[] { "AAPL", "NVDA" }, result);
    }

    [Fact]
    public async Task GetWatchlist_NewUser_ReturnsEmpty()
    {
        _repoMock.Setup(r => r.GetSymbolsAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<string>());

        var handler = new GetWatchlistQueryHandler(_repoMock.Object);
        var result = await handler.HandleAsync(new GetWatchlistQuery(99));

        Assert.Empty(result);
    }

    [Fact]
    public async Task AddWatchlistItem_CallsRepository()
    {
        var handler = new AddWatchlistItemCommandHandler(_repoMock.Object);
        var result = await handler.HandleAsync(new AddWatchlistItemCommand(1, "TSLA"));

        Assert.True(result);
        _repoMock.Verify(r => r.AddAsync(1, "TSLA", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveWatchlistItem_CallsRepository()
    {
        var handler = new RemoveWatchlistItemCommandHandler(_repoMock.Object);
        var result = await handler.HandleAsync(new RemoveWatchlistItemCommand(1, "TSLA"));

        Assert.True(result);
        _repoMock.Verify(r => r.RemoveAsync(1, "TSLA", It.IsAny<CancellationToken>()), Times.Once);
    }
}
```

- [ ] **Step 4: Run tests — expect compile error**

```bash
cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests/Stockr.Tests.csproj --no-build 2>&1 | tail -10
```

Expected: build failure mentioning missing handler classes.

- [ ] **Step 5: Implement query and command handlers**

Create `backend/src/Stockr.Application/Watchlist/GetWatchlist/GetWatchlistQueryHandler.cs`:

```csharp
using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.Abstractions;

namespace Stockr.Application.Watchlist.GetWatchlist;

public sealed class GetWatchlistQueryHandler
    : ICommandHandler<GetWatchlistQuery, IReadOnlyList<string>>
{
    private readonly IWatchlistRepository _repo;

    public GetWatchlistQueryHandler(IWatchlistRepository repo)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
    }

    public Task<IReadOnlyList<string>> HandleAsync(
        GetWatchlistQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _repo.GetSymbolsAsync(query.UserId, cancellationToken);
    }
}
```

Create `backend/src/Stockr.Application/Watchlist/AddWatchlistItem/AddWatchlistItemCommandHandler.cs`:

```csharp
using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.Abstractions;

namespace Stockr.Application.Watchlist.AddWatchlistItem;

public sealed class AddWatchlistItemCommandHandler : ICommandHandler<AddWatchlistItemCommand, bool>
{
    private readonly IWatchlistRepository _repo;

    public AddWatchlistItemCommandHandler(IWatchlistRepository repo)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
    }

    public async Task<bool> HandleAsync(
        AddWatchlistItemCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await _repo.AddAsync(command.UserId, command.Symbol, cancellationToken);
        return true;
    }
}
```

Create `backend/src/Stockr.Application/Watchlist/RemoveWatchlistItem/RemoveWatchlistItemCommandHandler.cs`:

```csharp
using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.Abstractions;

namespace Stockr.Application.Watchlist.RemoveWatchlistItem;

public sealed class RemoveWatchlistItemCommandHandler : ICommandHandler<RemoveWatchlistItemCommand, bool>
{
    private readonly IWatchlistRepository _repo;

    public RemoveWatchlistItemCommandHandler(IWatchlistRepository repo)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
    }

    public async Task<bool> HandleAsync(
        RemoveWatchlistItemCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await _repo.RemoveAsync(command.UserId, command.Symbol, cancellationToken);
        return true;
    }
}
```

- [ ] **Step 6: Implement `WatchlistRepository`**

Create `backend/src/Stockr.Infrastructure/Persistence/WatchlistRepository.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Domain.Watchlist;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Persistence;

public sealed class WatchlistRepository : IWatchlistRepository
{
    private readonly StockrDbContext _dbContext;

    public WatchlistRepository(StockrDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<string>> GetSymbolsAsync(int userId, CancellationToken ct = default)
    {
        return await _dbContext.WatchlistItems
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.AddedAt)
            .Select(w => w.Symbol)
            .ToListAsync(ct);
    }

    public async Task AddAsync(int userId, string symbol, CancellationToken ct = default)
    {
        var exists = await _dbContext.WatchlistItems
            .AnyAsync(w => w.UserId == userId && w.Symbol == symbol.ToUpper(), ct);

        if (exists) return; // idempotent

        _dbContext.WatchlistItems.Add(new WatchlistItem
        {
            UserId = userId,
            Symbol = symbol.ToUpper(),
            AddedAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task RemoveAsync(int userId, string symbol, CancellationToken ct = default)
    {
        var item = await _dbContext.WatchlistItems
            .FirstOrDefaultAsync(w => w.UserId == userId && w.Symbol == symbol.ToUpper(), ct);

        if (item is not null)
        {
            _dbContext.WatchlistItems.Remove(item);
            await _dbContext.SaveChangesAsync(ct);
        }
    }
}
```

- [ ] **Step 7: Create `WatchlistController`**

Create `backend/src/Stockr.Api/Controllers/WatchlistController.cs`:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stockr.Application.Common.Cqrs;
using Stockr.Application.Watchlist.AddWatchlistItem;
using Stockr.Application.Watchlist.GetWatchlist;
using Stockr.Application.Watchlist.RemoveWatchlistItem;

namespace Stockr.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WatchlistController : ControllerBase
{
    private readonly ICommandDispatcher _dispatcher;

    public WatchlistController(ICommandDispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    private int GetUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<string>>> GetWatchlist(CancellationToken ct)
    {
        var symbols = await _dispatcher
            .DispatchAsync<GetWatchlistQuery, IReadOnlyList<string>>(
                new GetWatchlistQuery(GetUserId()), ct);
        return Ok(symbols);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AddToWatchlist(
        [FromBody] AddWatchlistRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request?.Symbol))
            return BadRequest("Symbol is required.");

        if (request.Symbol.Length > 10 ||
            !System.Text.RegularExpressions.Regex.IsMatch(request.Symbol, @"^[A-Za-z0-9.]{1,10}$"))
            return BadRequest("Invalid symbol format.");

        await _dispatcher.DispatchAsync<AddWatchlistItemCommand, bool>(
            new AddWatchlistItemCommand(GetUserId(), request.Symbol), ct);

        return StatusCode(StatusCodes.Status201Created);
    }

    [HttpDelete("{symbol}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RemoveFromWatchlist(string symbol, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(symbol) ||
            !System.Text.RegularExpressions.Regex.IsMatch(symbol, @"^[A-Za-z0-9.]{1,10}$"))
            return BadRequest("Invalid symbol format.");

        await _dispatcher.DispatchAsync<RemoveWatchlistItemCommand, bool>(
            new RemoveWatchlistItemCommand(GetUserId(), symbol), ct);

        return NoContent();
    }
}

public sealed class AddWatchlistRequest
{
    public string Symbol { get; init; } = string.Empty;
}
```

- [ ] **Step 8: Register handlers and repository in DI**

In `backend/src/Stockr.Application/DependencyInjection.cs`, add:

```csharp
using Stockr.Application.Watchlist.GetWatchlist;
using Stockr.Application.Watchlist.AddWatchlistItem;
using Stockr.Application.Watchlist.RemoveWatchlistItem;

// inside AddApplication():
services.AddScoped<ICommandHandler<GetWatchlistQuery, IReadOnlyList<string>>, GetWatchlistQueryHandler>();
services.AddScoped<ICommandHandler<AddWatchlistItemCommand, bool>, AddWatchlistItemCommandHandler>();
services.AddScoped<ICommandHandler<RemoveWatchlistItemCommand, bool>, RemoveWatchlistItemCommandHandler>();
```

In `backend/src/Stockr.Infrastructure/DependencyInjection.cs`, add:

```csharp
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Infrastructure.Persistence;

// inside AddInfrastructure():
services.AddScoped<IWatchlistRepository, WatchlistRepository>();
```

- [ ] **Step 9: Run all tests**

```bash
cd /Users/jmrles/DEV/STOCKR/backend && dotnet test tests/Stockr.Tests/Stockr.Tests.csproj -v minimal
```

Expected: all tests pass.

- [ ] **Step 10: Smoke-test watchlist endpoints**

```bash
# Get a JWT first
TOKEN=$(curl -s -X POST http://localhost:5100/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"jmrles","password":"123"}' | python3 -c "import sys,json; print(json.load(sys.stdin)['token'])")

# Add AAPL
curl -s -X POST http://localhost:5100/api/watchlist \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"symbol":"AAPL"}'

# Get watchlist
curl -s http://localhost:5100/api/watchlist \
  -H "Authorization: Bearer $TOKEN" | python3 -m json.tool

# Remove AAPL
curl -s -X DELETE http://localhost:5100/api/watchlist/AAPL \
  -H "Authorization: Bearer $TOKEN"

# Verify symbol injection rejected (400)
curl -s -o /dev/null -w "%{http_code}" \
  -X DELETE "http://localhost:5100/api/watchlist/AAPL;DROP" \
  -H "Authorization: Bearer $TOKEN"
```

Expected: `["AAPL"]` after add, empty after delete, `400` for bad symbol.

- [ ] **Step 11: Commit**

```bash
cd /Users/jmrles/DEV/STOCKR/backend
git add -A
git commit -m "feat: add watchlist CRUD API scoped per user"
```

---

## Task 5: Frontend HTTP auth interceptor + AuthService register method

**Files:**
- Create: `frontend/src/app/core/auth/auth.interceptor.ts`
- Modify: `frontend/src/main.ts`
- Modify: `frontend/src/app/core/auth/auth.service.ts`

**Interfaces:**
- Produces: `AuthService.register(req): Observable<RegisterResponse>`
- Produces: interceptor attaches `Authorization: Bearer <token>` when token is present

- [ ] **Step 1: Create `auth.interceptor.ts`**

Create `frontend/src/app/core/auth/auth.interceptor.ts`:

```typescript
import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const token = authService.getToken();

  if (!token) {
    return next(req);
  }

  const cloned = req.clone({
    setHeaders: { Authorization: `Bearer ${token}` }
  });

  return next(cloned);
};
```

- [ ] **Step 2: Register interceptor in `main.ts`**

Replace `frontend/src/main.ts`:

```typescript
import { bootstrapApplication } from '@angular/platform-browser';
import { provideAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';

import { AppComponent } from './app/app.component';
import { routes } from './app/app.routes';
import { authInterceptor } from './app/core/auth/auth.interceptor';

bootstrapApplication(AppComponent, {
  providers: [
    provideRouter(routes),
    provideAnimations(),
    provideHttpClient(withInterceptors([authInterceptor]))
  ]
}).catch((err) => console.error(err));
```

- [ ] **Step 3: Add `register()` method to `AuthService`**

Add these types and method to `frontend/src/app/core/auth/auth.service.ts`:

Add at the top (with existing interfaces):

```typescript
export interface RegisterRequest {
  username: string;
  email: string;
  password: string;
}

export interface RegisterResponse {
  isSuccess: boolean;
  token: string | null;
  message: string | null;
}
```

Add inside the `AuthService` class:

```typescript
register(request: RegisterRequest): Observable<RegisterResponse> {
  const url = `${this.config.apiUrl}/api/auth/register`;
  return this.http.post<RegisterResponse>(url, request);
}
```

- [ ] **Step 4: Build frontend to verify no compile errors**

```bash
cd /Users/jmrles/DEV/STOCKR/frontend && npm run build -- --configuration development 2>&1 | tail -20
```

Expected: build succeeds.

- [ ] **Step 5: Commit**

```bash
cd /Users/jmrles/DEV/STOCKR
git add frontend/src/app/core/auth/auth.interceptor.ts frontend/src/main.ts frontend/src/app/core/auth/auth.service.ts
git commit -m "feat: add JWT auth interceptor and register method to AuthService"
```

---

## Task 6: Registration page

**Files:**
- Create: `frontend/src/app/pages/register/register.component.ts`
- Create: `frontend/src/app/pages/register/register.component.html`
- Create: `frontend/src/app/pages/register/register.component.scss`
- Modify: `frontend/src/app/app.routes.ts`
- Modify: `frontend/src/app/pages/login/login.component.html`

**Interfaces:**
- Consumes: `AuthService.register()`, `AuthService.setToken()`
- Produces: `/register` route, navigates to `/home` on success

- [ ] **Step 1: Create `RegisterComponent`**

Create `frontend/src/app/pages/register/register.component.ts`:

```typescript
import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './register.component.html',
  styleUrls: ['./register.component.scss']
})
export class RegisterComponent {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  readonly username = signal('');
  readonly email = signal('');
  readonly password = signal('');
  readonly isLoading = signal(false);
  readonly errorMessage = signal<string | null>(null);

  onSubmit(): void {
    if (!this.username() || !this.email() || !this.password()) {
      this.errorMessage.set('All fields are required.');
      return;
    }

    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.authService.register({
      username: this.username(),
      email: this.email(),
      password: this.password()
    }).subscribe({
      next: (response) => {
        this.isLoading.set(false);
        if (response.isSuccess && response.token) {
          this.authService.setToken(response.token, false);
          this.router.navigate(['/home']);
        } else {
          this.errorMessage.set(response.message ?? 'Registration failed.');
        }
      },
      error: (err) => {
        this.isLoading.set(false);
        const msg = err?.error?.message ?? 'Registration failed. Please try again.';
        this.errorMessage.set(msg);
      }
    });
  }
}
```

- [ ] **Step 2: Create register template**

Create `frontend/src/app/pages/register/register.component.html`:

```html
<div class="register-page">
  <div class="register-card card">
    <h1 class="register-title">Create account</h1>
    <p class="register-subtitle">Join STOCKR to track your watchlist</p>

    <form (ngSubmit)="onSubmit()" class="register-form">
      <div class="field">
        <label for="username">Username</label>
        <input
          id="username"
          type="text"
          [value]="username()"
          (input)="username.set($any($event.target).value)"
          placeholder="Choose a username"
          autocomplete="username"
          [disabled]="isLoading()"
        />
      </div>

      <div class="field">
        <label for="email">Email</label>
        <input
          id="email"
          type="email"
          [value]="email()"
          (input)="email.set($any($event.target).value)"
          placeholder="you@example.com"
          autocomplete="email"
          [disabled]="isLoading()"
        />
      </div>

      <div class="field">
        <label for="password">Password</label>
        <input
          id="password"
          type="password"
          [value]="password()"
          (input)="password.set($any($event.target).value)"
          placeholder="At least 6 characters"
          autocomplete="new-password"
          [disabled]="isLoading()"
        />
      </div>

      <div *ngIf="errorMessage()" class="error-message">
        {{ errorMessage() }}
      </div>

      <button type="submit" class="btn-primary" [disabled]="isLoading()">
        <span *ngIf="!isLoading()">Create account</span>
        <span *ngIf="isLoading()">Creating...</span>
      </button>
    </form>

    <p class="login-link">
      Already have an account? <a routerLink="/login">Sign in</a>
    </p>
  </div>
</div>
```

- [ ] **Step 3: Create register styles**

Create `frontend/src/app/pages/register/register.component.scss`:

```scss
.register-page {
  min-height: 100vh;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 24px;
  background: var(--bg);
}

.register-card {
  width: 100%;
  max-width: 400px;
}

.register-title {
  font-size: 24px;
  font-weight: 700;
  margin: 0 0 4px;
  color: var(--text-primary);
}

.register-subtitle {
  font-size: 14px;
  color: var(--text-secondary);
  margin: 0 0 24px;
}

.register-form {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.field {
  display: flex;
  flex-direction: column;
  gap: 6px;

  label {
    font-size: 14px;
    font-weight: 500;
    color: var(--text-primary);
  }

  input {
    padding: 10px 14px;
    border: 1px solid var(--border);
    border-radius: 8px;
    font-size: 14px;
    color: var(--text-primary);
    background: var(--surface);
    transition: border-color 0.2s;

    &:focus {
      outline: none;
      border-color: var(--accent);
    }

    &:disabled {
      opacity: 0.6;
    }
  }
}

.error-message {
  font-size: 14px;
  color: var(--error);
  padding: 10px 14px;
  background: rgba(209, 50, 18, 0.06);
  border-radius: 8px;
}

.btn-primary {
  width: 100%;
  justify-content: center;
  margin-top: 4px;
}

.login-link {
  text-align: center;
  font-size: 14px;
  color: var(--text-secondary);
  margin: 20px 0 0;

  a {
    color: var(--accent);
    text-decoration: none;
    font-weight: 500;

    &:hover { text-decoration: underline; }
  }
}
```

- [ ] **Step 4: Add `/register` route**

In `frontend/src/app/app.routes.ts`, import `RegisterComponent` and add the route:

```typescript
import { RegisterComponent } from './pages/register/register.component';

// Add to routes array (after the login route):
{
  path: 'register',
  component: RegisterComponent
},
```

- [ ] **Step 5: Add "Sign up" link to login page**

Find the login template at `frontend/src/app/pages/login/login.component.html`. Add a link to `/register` at the bottom of the form card. Look for a natural place (e.g., after the submit button) and add:

```html
<p style="text-align:center; font-size:14px; color:var(--text-secondary); margin-top:16px;">
  Don't have an account? <a routerLink="/register" style="color:var(--accent); font-weight:500; text-decoration:none;">Sign up</a>
</p>
```

Also ensure `RouterLink` is imported in the login component's `imports` array.

- [ ] **Step 6: Build and verify**

```bash
cd /Users/jmrles/DEV/STOCKR/frontend && npm run build -- --configuration development 2>&1 | tail -10
```

Expected: build succeeds with no errors.

- [ ] **Step 7: Commit**

```bash
cd /Users/jmrles/DEV/STOCKR
git add frontend/src/app/pages/register/ frontend/src/app/app.routes.ts frontend/src/app/pages/login/
git commit -m "feat: add registration page at /register"
```

---

## Task 7: Frontend WatchlistService + HomeComponent persistence

**Files:**
- Create: `frontend/src/app/core/watchlist/watchlist.service.ts`
- Modify: `frontend/src/app/pages/home/home.component.ts`

**Interfaces:**
- Consumes: `GET/POST/DELETE /api/watchlist` (token attached by interceptor)
- Produces: `WatchlistService.getSymbols()`, `.addSymbol(s)`, `.removeSymbol(s)`

- [ ] **Step 1: Create `WatchlistService`**

Create `frontend/src/app/core/watchlist/watchlist.service.ts`:

```typescript
import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '../config/app.config';

@Injectable({ providedIn: 'root' })
export class WatchlistService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  getSymbols(): Observable<string[]> {
    return this.http.get<string[]>(`${this.config.apiUrl}/api/watchlist`);
  }

  addSymbol(symbol: string): Observable<void> {
    return this.http.post<void>(
      `${this.config.apiUrl}/api/watchlist`,
      { symbol }
    );
  }

  removeSymbol(symbol: string): Observable<void> {
    return this.http.delete<void>(
      `${this.config.apiUrl}/api/watchlist/${symbol}`
    );
  }
}
```

- [ ] **Step 2: Update `HomeComponent` to use `WatchlistService`**

Replace the content of `frontend/src/app/pages/home/home.component.ts`:

```typescript
import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { interval, Subscription } from 'rxjs';
import { StockService } from '../../core/stocks/stock.service';
import { WatchlistService } from '../../core/watchlist/watchlist.service';
import { RobinhoodService, RobinhoodPortfolio } from '../../core/robinhood/robinhood.service';

interface TrendSnapshot {
  symbol: string;
  company: string;
  sentiment: 'Bullish' | 'Neutral' | 'Bearish';
  score: number;
  change24h: number;
  currentPrice?: number;
  priceChangePercent?: number;
}

@Component({
  standalone: true,
  selector: 'app-home',
  imports: [CommonModule],
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class HomeComponent implements OnInit, OnDestroy {
  private readonly stockService = inject(StockService);
  private readonly watchlistService = inject(WatchlistService);
  private readonly robinhoodService = inject(RobinhoodService);
  readonly accountData = signal<RobinhoodPortfolio | null>(null);
  private refreshSubscription?: Subscription;

  readonly isModalOpen = signal(false);
  readonly modalSearchQuery = signal('');
  readonly modalSearchResults = signal<string[]>([]);

  readonly sentimentPalette: Record<TrendSnapshot['sentiment'], string> = {
    Bullish: 'var(--color-accent)',
    Neutral: '#bfbfbf',
    Bearish: '#ff6a8a'
  };

  private readonly availableStocks = [
    'AAPL', 'MSFT', 'GOOGL', 'AMZN', 'NVDA', 'TSLA', 'META', 'BRK.B', 'UNH', 'JNJ',
    'V', 'WMT', 'PG', 'JPM', 'MA', 'DIS', 'HD', 'PYPL', 'BAC', 'CMCSA',
    'NFLX', 'ADBE', 'INTC', 'PFE', 'KO', 'NKE', 'XOM', 'CSCO', 'TMO', 'COST',
    'AVGO', 'PEP', 'TMUS', 'ABBV', 'DHR', 'ABT', 'MRK', 'MCD', 'ACN', 'CRM'
  ];

  readonly highlightStats = [
    { label: 'Trending Sentiment', value: '+12.4%', meta: 'Across watchlist today' },
    { label: 'Articles Ingested', value: '248', meta: 'Past 24 hours' },
    { label: 'AI Confidence', value: '91%', meta: 'Weighted ensemble score' }
  ];

  readonly trendSnapshots = signal<TrendSnapshot[]>([]);

  ngOnInit(): void {
    this.loadWatchlist();

    this.refreshSubscription = interval(15000).subscribe(() => {
      this.loadStockPrices();
    });

    this.robinhoodService.getPortfolio().subscribe({
      next: (p) => this.accountData.set(p),
      error: (err) => console.error('Account data error:', err)
    });
  }

  ngOnDestroy(): void {
    this.refreshSubscription?.unsubscribe();
  }

  private loadWatchlist(): void {
    this.watchlistService.getSymbols().subscribe({
      next: (symbols) => {
        const snapshots: TrendSnapshot[] = symbols.map(symbol => ({
          symbol,
          company: `${symbol} Inc.`,
          sentiment: 'Neutral' as const,
          score: 0.5,
          change24h: 0
        }));
        this.trendSnapshots.set(snapshots);
        if (snapshots.length > 0) this.loadStockPrices();
      },
      error: (err) => console.error('Failed to load watchlist:', err)
    });
  }

  private loadStockPrices(): void {
    const symbols = this.trendSnapshots().map(t => t.symbol);
    if (symbols.length === 0) return;

    this.stockService.getMultipleQuotes(symbols).subscribe({
      next: (prices) => {
        const updatedSnapshots = this.trendSnapshots().map(snapshot => {
          const price = prices.find(p => p.symbol === snapshot.symbol);
          if (price) {
            return {
              ...snapshot,
              currentPrice: price.currentPrice,
              priceChangePercent: ((price.currentPrice - price.previousClose) / price.previousClose) * 100
            };
          }
          return snapshot;
        });
        this.trendSnapshots.set(updatedSnapshots);
      },
      error: (err) => console.error('Failed to load stock prices:', err)
    });
  }

  formatCurrency(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }

  formatPercent(value: number): string {
    return (value >= 0 ? '+' : '') + value.toFixed(2) + '%';
  }

  openConfigureModal(): void { this.isModalOpen.set(true); }

  closeModal(): void {
    this.isModalOpen.set(false);
    this.modalSearchQuery.set('');
    this.modalSearchResults.set([]);
  }

  onModalSearchInput(value: string): void {
    this.modalSearchQuery.set(value);
    if (!value || value.length < 1) {
      this.modalSearchResults.set([]);
      return;
    }
    const query = value.toUpperCase();
    const matches = this.availableStocks.filter(s => s.includes(query)).slice(0, 10);
    this.modalSearchResults.set(matches);
  }

  addStockToWatchlist(symbol: string): void {
    const exists = this.trendSnapshots().some(t => t.symbol === symbol);
    if (exists) return;

    this.watchlistService.addSymbol(symbol).subscribe({
      next: () => {
        const newStock: TrendSnapshot = {
          symbol,
          company: `${symbol} Inc.`,
          sentiment: 'Neutral',
          score: 0.5,
          change24h: 0
        };
        this.trendSnapshots.update(stocks => [...stocks, newStock]);
        this.loadStockPrices();
      },
      error: (err) => console.error('Failed to add stock:', err)
    });

    this.modalSearchQuery.set('');
    this.modalSearchResults.set([]);
  }

  removeFromWatchlist(symbol: string): void {
    this.watchlistService.removeSymbol(symbol).subscribe({
      next: () => {
        this.trendSnapshots.update(stocks => stocks.filter(s => s.symbol !== symbol));
      },
      error: (err) => console.error('Failed to remove stock:', err)
    });
  }
}
```

- [ ] **Step 3: Build to verify**

```bash
cd /Users/jmrles/DEV/STOCKR/frontend && npm run build -- --configuration development 2>&1 | tail -10
```

Expected: clean build.

- [ ] **Step 4: End-to-end smoke test**

Start both services:

```bash
cd /Users/jmrles/DEV/STOCKR && make run-all
```

1. Open http://localhost:4200/register — create a new account
2. Should redirect to `/home` after registration
3. Add `NVDA` to watchlist — reload page — `NVDA` should still be there
4. Remove `NVDA` — reload — should be gone
5. Log in as `jmrles` — watchlist should be separate from the new account's

- [ ] **Step 5: Commit**

```bash
cd /Users/jmrles/DEV/STOCKR
git add frontend/src/app/core/watchlist/ frontend/src/app/pages/home/home.component.ts
git commit -m "feat: persist watchlist per user via backend API"
```

---

## Final: Push to GitHub

```bash
cd /Users/jmrles/DEV/STOCKR && git push origin main
```
