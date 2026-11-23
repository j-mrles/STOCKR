# Architecture

**Analysis Date:** 2026-11-23

## Pattern Overview

**Overall:** Three-service distributed microservices architecture with clean separation of concerns. The backend uses clean architecture layers (API, Application, Domain, Infrastructure) with CQRS pattern for command handling. Frontend is a standalone Angular SPA. Auth service is a separate Python FastAPI microservice for Robinhood OAuth flows.

**Key Characteristics:**
- **Layered architecture** in backend with clear dependency flow: API → Application → Domain/Infrastructure
- **CQRS pattern** for command dispatch (LoginCommand, RegisterCommand, WatchlistCommands)
- **JWT authentication** with per-user data isolation enforced at application layer
- **Domain-driven design** with entities in Stockr.Domain (User, RobinhoodToken, WatchlistItem)
- **Microservice coupling** through HTTP APIs with shared concerns (authentication, Robinhood integration)

## Layers

**API Layer (Presentation):**
- Purpose: HTTP request handling, routing, response formatting, security headers
- Location: `backend/src/Stockr.Api/Controllers/`
- Contains: ASP.NET Core controllers (AuthController, WatchlistController, RobinhoodController, StockController, AgentController, NewsController, DevSyncController)
- Depends on: Application layer (command dispatcher), Infrastructure layer (logging, HTTP clients)
- Used by: Frontend SPA and external clients
- Security: JWT Bearer authentication required (except /login, /register, /healthz endpoints)

**Application Layer (Business Logic):**
- Purpose: Command/Query handlers implementing core business rules, orchestration
- Location: `backend/src/Stockr.Application/`
- Contains: Command handlers (LoginCommandHandler, RegisterCommandHandler), Query handlers (GetWatchlistQueryHandler), CQRS abstractions
- Depends on: Domain (entity contracts), Infrastructure (services, repositories)
- Used by: API layer via CommandDispatcher
- Pattern: Each feature area (Auth, Watchlist, Agent, Stocks) has Commands and Handlers

**Domain Layer (Entities & Rules):**
- Purpose: Core business entities, domain contracts, immutable data structures
- Location: `backend/src/Stockr.Domain/`
- Contains: Entities (User, RobinhoodToken, RobinhoodAuthState, TradingDailyLog, WatchlistItem)
- Depends on: Nothing (zero external dependencies)
- Used by: Application and Infrastructure layers for type definitions

**Infrastructure Layer (External Integrations):**
- Purpose: Database access, external service integration, concrete implementations
- Location: `backend/src/Stockr.Infrastructure/`
- Contains:
  - `Data/StockrDbContext.cs` — SQLite Entity Framework Core DbContext
  - `Auth/CurrentUserService.cs` — HTTP context user extraction
  - `Authentication/JwtTokenService.cs` — JWT token generation
  - `Robinhood/` — RobinhoodOAuthService, RobinhoodMcpClient, RobinhoodDirectApiClient
  - `Stocks/FinnhubStockPriceService.cs` — Finnhub API integration
  - `Persistence/UserRepository.cs`, `WatchlistRepository.cs` — Data access
- Depends on: Domain (entity types), Application (interfaces)
- Used by: Application handlers, API controllers

**Frontend Layer (Angular SPA):**
- Purpose: User interface, client-side state management via signals, HTTP communication
- Location: `frontend/src/app/`
- Contains: Standalone Angular components, services, routing, interceptors
- Architecture: Feature-based with `/core` services and `/pages` components
- Depends on: Backend API endpoints

**Auth Service (Python Microservice):**
- Purpose: Robinhood OAuth flow handling with device approval and MFA
- Location: `auth_service/main.py`
- Contains: FastAPI endpoints for Robinhood login, portfolio fetch, position fetch
- Depends on: robin_stocks library, Robinhood Unofficial API
- Used by: Backend via HTTP (not currently integrated in production)

## Data Flow

**Authentication Flow:**

1. User submits login credentials via `/login` endpoint (frontend → backend AuthController)
2. AuthController dispatches LoginCommand through CommandDispatcher
3. LoginCommandHandler calls IUserCredentialValidator (DatabaseCredentialValidator) to verify password hash
4. If valid, IJwtTokenService (JwtTokenService) generates JWT token with userId and username claims
5. Token is returned to frontend, stored in sessionStorage or localStorage
6. Frontend auth interceptor (`auth.interceptor.ts`) attaches Bearer token to all subsequent requests

**User-Scoped Data Access:**

1. JWT token claims contain userId (NameIdentifier claim = integer user ID)
2. Backend extracts userId from ClaimTypes.NameIdentifier in controllers (e.g., `WatchlistController.GetUserId()`)
3. userId is passed to command handlers (e.g., `GetWatchlistQuery(userId)`)
4. Database queries filtered by userId at repository layer (e.g., `WatchlistRepository.GetSymbols(userId)`)
5. Frontend maintains authentication state via `AuthService.isAuthenticated` computed signal

**Robinhood Integration:**

1. User initiates Robinhood connection via Settings page
2. Frontend posts to `/api/robinhood/auth/login` with username/password
3. Backend RobinhoodOAuthService or RobinhoodDirectApiClient handles OAuth/token refresh
4. Tokens stored in RobinhoodTokens table with userId association
5. Backend Dev Sync flow: DevSyncController receives portfolio/position data, persists via repositories

**State Management:**

- Backend: Stateless request-response; state persisted to SQLite via EF Core
- Frontend: Reactive using Angular Signals and RxJS Observables; auth state in `AuthService.authToken` signal
- Cross-component communication: Services with RxJS Observables (WatchlistService, RobinhoodService, StockService)

## Key Abstractions

**CommandDispatcher (CQRS):**
- Purpose: Central dispatcher for command-handler resolution
- Examples: `backend/src/Stockr.Application/Common/Cqrs/CqrsAbstractions.cs`
- Pattern: Generic `ICommandDispatcher.DispatchAsync<TCommand, TResult>()` with service provider resolution
- Implementations: Command records (LoginCommand, RegisterCommand, AddWatchlistItemCommand) inherit `ICommand<TResult>`

**ICommandHandler & ICommand:**
- Purpose: Generic command-handler contract for loose coupling
- Examples: `LoginCommandHandler : ICommandHandler<LoginCommand, LoginResult>`
- Pattern: Each command has exactly one handler; handlers are registered in DependencyInjection.cs

**Service Abstractions:**
- `ICurrentUserService` — Extracts user ID from JWT claims
- `IUserCredentialValidator` — Validates username/password pairs
- `IJwtTokenService` — Generates JWT tokens with claims
- `IUserRepository` — CRUD operations on User entity
- `IWatchlistRepository` — CRUD operations on WatchlistItem entities
- `IRobinhoodService` — Robinhood MCP client abstraction
- `IRobinhoodOAuthService` — OAuth token management
- `IStockPriceService` — External stock price fetch (Finnhub)

**Signal-Based State (Frontend):**
- `AuthService.authToken` — Private signal storing raw JWT token
- `AuthService.isAuthenticated` — Computed signal from authToken
- `AppComponent.mobileMenuOpen`, `searchQuery`, `isSearchOpen` — UI state signals

## Entry Points

**Backend API:**
- Location: `backend/src/Stockr.Api/Program.cs`
- Triggers: ASP.NET Core host startup; executed via `dotnet run` or container entry
- Responsibilities:
  - Configure services (DI, authentication, CORS, rate limiting)
  - Setup middleware pipeline (security headers, routing, auth, CORS)
  - Seed database on startup
  - Log warnings for legacy Robinhood tokens

**Frontend Bootstrap:**
- Location: `frontend/src/main.ts`
- Triggers: Browser loads Angular app bundle
- Responsibilities:
  - Setup Angular providers (router, HTTP interceptors, animations)
  - Bootstrap AppComponent with `bootstrapApplication()`
  - Initialize auth state via `AuthService.initializeAuth()`

**Frontend Routing:**
- Location: `frontend/src/app/app.routes.ts`
- Entry: LandingComponent at `/` (unauthenticated)
- Protected routes: HomeComponent, AnalyticsComponent, NewsComponent, PortfolioComponent, TradingComponent, SettingsComponent, LearnComponent (all require `authGuard`)
- Login/Register: LoginComponent, RegisterComponent (public)

**Auth Service Entry:**
- Location: `auth_service/main.py`
- Endpoints: `/auth/login`, `/auth/logout`, `/auth/portfolio`, `/auth/positions`
- Triggers: When deployed as separate service or invoked by backend

## Error Handling

**Strategy:** Try-catch at controller level with safe error responses; detailed logs server-side

**Patterns:**

Backend:
```csharp
// AuthController.Login()
try {
    var command = new LoginCommand(request.Username, request.Password);
    var result = await _commandDispatcher.DispatchAsync<LoginCommand, LoginResult>(command, cancellationToken);
    if (!result.IsAuthenticated)
        return Unauthorized(new LoginResponse(false, null, result.Message ?? "Invalid credentials."));
    return Ok(new LoginResponse(true, result.Token, null));
} catch (Exception ex) {
    _logger.LogError(ex, "Unhandled error during login.");
    return StatusCode(StatusCodes.Status500InternalServerError,
        new LoginResponse(false, null, "Login service unavailable. Please try again."));
}
```

Frontend (implicit via HTTP error handling in components; no global error boundary visible in provided files):
- Components subscribe to service observables and handle errors in subscribe blocks or via error callbacks

Validation:
- WatchlistController validates symbol format: `Regex.IsMatch(symbol, @"^[A-Za-z0-9.]{1,10}$")`
- RegisterCommand rate limited to 10 requests per 5 minutes

## Cross-Cutting Concerns

**Logging:**
- Backend: `ILogger<T>` injected into controllers; errors logged at ERROR level
- Frontend: `console.error()` for unhandled errors (AppComponent bootstrap error)

**Validation:**
- Backend: Input validation in controllers (symbol format), business logic validation in handlers
- Frontend: Form validation at component level (not visible in provided files)

**Authentication:**
- Backend: JWT Bearer scheme via `AddAuthentication()` and `UseAuthentication()` middleware
- Frontend: Auth interceptor injects Bearer token; AuthService manages token lifecycle
- Claims: `NameIdentifier` (userId), `UniqueName` (username), `Jti` (token ID)

**Rate Limiting:**
- Global: 60 requests/minute per IP (fixed window)
- Login endpoint: 10 requests/5 minutes (brute force protection)
- Configured via `RateLimiter` middleware; rejects with 429 status

**CORS:**
- Development: Allows localhost origins (4200, 127.0.0.1, 192.168.x.x, 10.x.x.x)
- Production: Explicit allowlist via config and env var `ALLOWED_ORIGINS`
- Methods: GET, POST, PUT, DELETE, OPTIONS

**Security Headers:**
- X-Content-Type-Options: nosniff
- X-Frame-Options: DENY
- X-XSS-Protection: 1; mode=block
- Referrer-Policy: strict-origin-when-cross-origin
- Permissions-Policy: Disables camera, microphone, geolocation

---

*Architecture analysis: 2026-11-23*
