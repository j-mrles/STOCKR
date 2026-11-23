# Codebase Structure

**Analysis Date:** 2026-11-23

## Directory Layout

```
/Users/jmrles/DEV/STOCKR/
├── backend/                          # ASP.NET Core 10 API
│   ├── src/
│   │   ├── Stockr.Api/              # HTTP Controllers, contracts, program entry
│   │   ├── Stockr.Application/      # Command handlers, CQRS abstractions, DTOs
│   │   ├── Stockr.Domain/           # Entity definitions (User, WatchlistItem, etc)
│   │   └── Stockr.Infrastructure/   # DB context, service implementations, repos
│   ├── tests/
│   │   └── Stockr.Tests/            # XUnit tests for API, Application, Infrastructure
│   ├── Dockerfile                   # Multi-stage .NET 10 build
│   └── [.csproj files]              # Solution structure
├── frontend/                         # Angular 17 SPA
│   ├── src/
│   │   ├── app/
│   │   │   ├── core/                # Services (auth, robinhood, watchlist, stocks, news, agent)
│   │   │   │   ├── auth/           # AuthService, AuthGuard, AuthInterceptor
│   │   │   │   ├── config/         # APP_CONFIG injection token
│   │   │   │   ├── robinhood/      # RobinhoodService
│   │   │   │   ├── watchlist/      # WatchlistService
│   │   │   │   ├── stocks/         # StockService
│   │   │   │   ├── news/           # NewsService
│   │   │   │   └── agent/          # AgentService
│   │   │   ├── pages/              # Route components (home, login, register, trading, etc)
│   │   │   ├── app.routes.ts       # Route definitions
│   │   │   └── app.component.ts    # Root component (nav, search, layout)
│   │   ├── main.ts                 # Bootstrap entry point
│   │   └── [styles, assets]
│   ├── dist/                        # Built output (deployed to Netlify)
│   ├── angular.json                 # Angular CLI config
│   ├── package.json                 # Node.js dependencies
│   ├── tsconfig.json                # TypeScript config
│   └── [playwright tests]
├── auth_service/                    # FastAPI Python microservice (optional/dev)
│   ├── main.py                     # Robinhood OAuth endpoints via robin_stocks
│   ├── requirements.txt             # FastAPI, robin_stocks, uvicorn
│   └── venv/                        # Virtual environment (not committed)
├── tests/                           # E2E tests
│   └── stockr-dashboard.spec.ts    # Playwright dashboard tests
├── netlify.toml                     # Netlify deployment config (frontend build)
├── docker-compose.yml               # Local dev orchestration
├── .planning/
│   └── codebase/                    # This directory (ARCHITECTURE.md, STRUCTURE.md, etc)
├── CLAUDE.md                        # Critical deployment rules
└── [github workflows, docs]
```

## Directory Purposes

**`backend/src/Stockr.Api/`:**
- Purpose: HTTP API surface and application setup
- Contains: ASP.NET Core controllers, DTOs/contracts, Program.cs
- Key files:
  - `Program.cs` — Startup, DI registration, middleware pipeline, security headers, rate limiting
  - `Controllers/AuthController.cs` — Login/register endpoints
  - `Controllers/WatchlistController.cs` — Watchlist CRUD endpoints (protected)
  - `Controllers/RobinhoodController.cs` — Robinhood portfolio/positions endpoints
  - `Controllers/StockController.cs` — Stock data endpoints (Finnhub integration)
  - `Controllers/AgentController.cs` — AI trading agent endpoints
  - `Controllers/NewsController.cs` — News/sentiment endpoints
  - `Controllers/DevSyncController.cs` — Development sync endpoint (Claude Code integration)
  - `Contracts/Auth/` — Request/response DTOs

**`backend/src/Stockr.Application/`:**
- Purpose: Business logic, command handlers, CQRS coordination
- Contains: Command/Query classes, handlers, DTOs
- Sub-directories:
  - `Auth/Login/` — LoginCommand, LoginCommandHandler, LoginResult
  - `Auth/Register/` — RegisterCommand, RegisterCommandHandler, RegisterResult
  - `Auth/Abstractions/` — ICurrentUserService, IJwtTokenService, IUserCredentialValidator, IUserRepository
  - `Watchlist/GetWatchlist/` — GetWatchlistQuery, GetWatchlistQueryHandler
  - `Watchlist/AddWatchlistItem/` — AddWatchlistItemCommand, handler
  - `Watchlist/RemoveWatchlistItem/` — RemoveWatchlistItemCommand, handler
  - `Watchlist/Abstractions/` — IWatchlistRepository interface
  - `Agent/` — Agent DTOs, abstractions
  - `Stocks/` — Stock abstractions
  - `Robinhood/` — Robinhood abstractions
  - `Common/Cqrs/` — ICommand, ICommandHandler, ICommandDispatcher abstractions

**`backend/src/Stockr.Domain/`:**
- Purpose: Core domain entities, immutable and dependency-free
- Contains: Entity classes
  - `Users/User.cs` — Id, Username, PasswordHash, Email, CreatedAt
  - `Watchlist/WatchlistItem.cs` — Id, UserId, Symbol, timestamps
  - `Robinhood/RobinhoodToken.cs` — AccessToken, RefreshToken, ExpiresAt, UserId
  - `Robinhood/RobinhoodAuthState.cs` — PKCE state/verifier for OAuth
  - `Robinhood/RobinhoodClientRegistration.cs` — OAuth client config
  - `Agent/TradingDailyLog.cs` — Agent trade logs per user per day

**`backend/src/Stockr.Infrastructure/`:**
- Purpose: External integration implementations, data access, concrete services
- Sub-directories:
  - `Data/StockrDbContext.cs` — EF Core DbContext, model configuration, migrations
  - `Auth/CurrentUserService.cs` — Extracts userId from HttpContext claims
  - `Authentication/JwtTokenService.cs` — Generates JWT tokens
  - `Authentication/DatabaseCredentialValidator.cs` — Validates username/password via DB
  - `Persistence/UserRepository.cs` — User CRUD
  - `Persistence/WatchlistRepository.cs` — Watchlist CRUD per user
  - `Stocks/FinnhubStockPriceService.cs` — Finnhub API client
  - `Robinhood/RobinhoodOAuthService.cs` — Token refresh, OAuth coordination
  - `Robinhood/RobinhoodMcpClient.cs` — MCP server integration (Claude Code)
  - `Robinhood/RobinhoodDirectApiClient.cs` — Direct Robinhood API calls
  - `Agent/TradingAgentService.cs` — Agent execution
  - `Agent/TradingGuardrails.cs` — Position size, order validation
  - `Migrations/` — EF Core migration files

**`backend/tests/Stockr.Tests/`:**
- Purpose: Unit and integration tests
- Contains: XUnit test classes
  - `Api/AuthControllerTests.cs`
  - `Api/StockControllerTests.cs`
  - `Api/AgentControllerTests.cs`
  - `Application/LoginCommandHandlerTests.cs`
  - `Application/RegisterCommandHandlerTests.cs`
  - `Application/WatchlistTests.cs`
  - `Infrastructure/DatabaseCredentialValidatorTests.cs`
  - `Infrastructure/FinnhubStockPriceServiceTests.cs`
  - `Infrastructure/TradingGuardrailsTests.cs`

**`frontend/src/app/core/`:**
- Purpose: Shared application services and cross-cutting concerns
- Contains: Injectable services and guards
  - `auth/AuthService.ts` — Token management, login/register, computed `isAuthenticated` signal
  - `auth/AuthGuard.ts` — Route guard using `authService.isAuthenticated()`
  - `auth/AuthInterceptor.ts` — HTTP interceptor attaching Bearer token
  - `config/app.config.ts` — APP_CONFIG with apiUrl (injected token)
  - `robinhood/RobinhoodService.ts` — Portfolio, positions, auth endpoints
  - `watchlist/WatchlistService.ts` — Watchlist CRUD (get, add, remove symbols)
  - `stocks/StockService.ts` — Stock search, quotes, fundamentals
  - `news/NewsService.ts` — News/sentiment data
  - `agent/AgentService.ts` — Agent trading execution

**`frontend/src/app/pages/`:**
- Purpose: Route components for each page
- Contains: Standalone components
  - `home/HomeComponent.ts` — Dashboard, portfolio overview
  - `login/LoginComponent.ts` — Login form
  - `register/RegisterComponent.ts` — Registration form
  - `landing/LandingComponent.ts` — Public landing/marketing page
  - `analytics/AnalyticsComponent.ts` — Analytics and charts
  - `news/NewsComponent.ts` — News feed
  - `portfolio/PortfolioComponent.ts` — Portfolio details
  - `trading/TradingComponent.ts` — Trading interface
  - `settings/SettingsComponent.ts` — User settings, Robinhood connection
  - `learn/LearnComponent.ts` — Educational content

**`auth_service/`:**
- Purpose: Robinhood OAuth/session management (FastAPI microservice)
- Contains:
  - `main.py` — FastAPI app with endpoints for Robinhood login, portfolio, positions
  - Implements device approval polling and MFA handling via robin_stocks library

**`tests/`:**
- Purpose: End-to-end tests
- Contains:
  - `stockr-dashboard.spec.ts` — Playwright tests for dashboard flows

## Key File Locations

**Entry Points:**

Backend:
- `backend/src/Stockr.Api/Program.cs` — Main entry; DI setup, middleware configuration, database seeding
- `backend/Dockerfile` — Container build (must use `dotnet/sdk:10.0` and `dotnet/aspnet:10.0`)

Frontend:
- `frontend/src/main.ts` — Angular bootstrap with providers (router, HTTP, animations)
- `frontend/src/app/app.component.ts` — Root component (layout, navigation)
- `frontend/src/app/app.routes.ts` — Route definitions

**Configuration:**

Backend:
- `backend/src/Stockr.Api/Program.cs` — JWT secrets, frontend URL, DB connection (via env vars or appsettings)
- Env vars: `JWT__SECRET`, `JWT__ISSUER`, `JWT__AUDIENCE`, `FRONTEND_URL`, `ALLOWED_ORIGINS`

Frontend:
- `frontend/src/app/core/config/app.config.ts` — API_CONFIG injection token
- `netlify.toml` — Build command, publish directory (must NOT set `base = "frontend"`)
- Env vars: `VITE_API_URL` (injected at build time)

**Core Logic:**

Backend:
- `backend/src/Stockr.Application/Auth/Login/LoginCommandHandler.cs` — Credential validation, JWT generation
- `backend/src/Stockr.Application/Watchlist/GetWatchlist/GetWatchlistQueryHandler.cs` — User watchlist fetch
- `backend/src/Stockr.Infrastructure/Authentication/JwtTokenService.cs` — Token encoding
- `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs` — All entity mappings

Frontend:
- `frontend/src/app/core/auth/AuthService.ts` — Auth state management with signals
- `frontend/src/app/pages/login/LoginComponent.ts` — Login form submission
- `frontend/src/app/pages/home/HomeComponent.ts` — Dashboard logic

**Testing:**

Backend:
- `backend/tests/Stockr.Tests/Api/AuthControllerTests.cs` — API endpoint tests
- `backend/tests/Stockr.Tests/Application/LoginCommandHandlerTests.cs` — Business logic tests

Frontend:
- `tests/stockr-dashboard.spec.ts` — Playwright E2E tests

## Naming Conventions

**Files:**

Backend C#:
- Controllers: `[FeatureName]Controller.cs` (AuthController.cs, WatchlistController.cs)
- Commands: `[Action]Command.cs` (LoginCommand.cs, RegisterCommand.cs)
- Handlers: `[Action]CommandHandler.cs` (LoginCommandHandler.cs)
- Results/DTOs: `[Concept]Result.cs`, `[Concept]Response.cs` (LoginResult.cs, LoginResponse.cs)
- Services: `I[ServiceName].cs` (interfaces), `[ServiceName].cs` (implementations)
- Entities: `[EntityName].cs` (User.cs, WatchlistItem.cs)
- Repositories: `[Entity]Repository.cs` (UserRepository.cs, WatchlistRepository.cs)

Frontend TypeScript:
- Components: `[Feature].component.ts` (LoginComponent.ts, HomeComponent.ts)
- Services: `[Feature].service.ts` (AuthService.ts, WatchlistService.ts)
- Guards: `[Feature].guard.ts` (AuthGuard.ts)
- Interceptors: `[Feature].interceptor.ts` (AuthInterceptor.ts)
- Interfaces: `[Name]` or `I[Name]` (LoginResponse, RobinhoodPortfolio)

**Directories:**

Backend:
- Feature areas: Plural noun (Auth, Watchlist, Robinhood, Stocks, Agent)
- Sub-layers: Abstractions (interfaces), concrete implementations by feature

Frontend:
- Core: `/core/[feature]/` (auth, robinhood, watchlist, stocks)
- Pages: `/pages/[route-name]/` (login, register, home, portfolio, trading)
- Shared: `/shared/` (if components/pipes/etc used across features)

## Where to Add New Code

**New Feature (e.g., "Alerts"):**

Backend:
1. Create domain entity: `backend/src/Stockr.Domain/Alerts/Alert.cs`
2. Create DbSet in `backend/src/Stockr.Infrastructure/Data/StockrDbContext.cs`
3. Create migration: `dotnet ef migrations add AddAlerts`
4. Create repository: `backend/src/Stockr.Infrastructure/Persistence/AlertRepository.cs` implementing `IAlertRepository` interface
5. Create abstractions: `backend/src/Stockr.Application/Alerts/Abstractions/IAlertRepository.cs`
6. Create commands: `backend/src/Stockr.Application/Alerts/CreateAlert/CreateAlertCommand.cs` and handler
7. Create controller: `backend/src/Stockr.Api/Controllers/AlertsController.cs`
8. Register in DI: `backend/src/Stockr.Application/DependencyInjection.cs` and `backend/src/Stockr.Infrastructure/DependencyInjection.cs`
9. Write tests: `backend/tests/Stockr.Tests/[Feature]/`

Frontend:
1. Create service: `frontend/src/app/core/alerts/alerts.service.ts` (if sharing data)
2. Create page component: `frontend/src/app/pages/alerts/alerts.component.ts` (if new route)
3. Add route: `frontend/src/app/app.routes.ts`
4. Add navigation link: `frontend/src/app/app.component.ts` (if authenticated user)
5. Write tests: `tests/[feature].spec.ts`

**New Component (e.g., "Stock Chart"):**

Frontend:
1. Create shared component directory: `frontend/src/app/shared/stock-chart/`
2. Create component: `frontend/src/app/shared/stock-chart/stock-chart.component.ts`
3. Import in parent component that uses it
4. If needed, create service in `core/` for data fetching

**Utilities/Helpers:**

Backend:
- Shared utilities: `backend/src/Stockr.Infrastructure/Common/` or `backend/src/Stockr.Application/Common/`
- Example: `backend/src/Stockr.Application/Common/Cqrs/CqrsAbstractions.cs`

Frontend:
- Shared utilities: `frontend/src/app/shared/utils/`
- Pipes: `frontend/src/app/shared/pipes/`
- Guards: `frontend/src/app/core/`

## Special Directories

**`backend/src/Stockr.Infrastructure/Migrations/`:**
- Purpose: EF Core migration files for schema changes
- Generated: Yes (auto-generated by `dotnet ef migrations add`)
- Committed: Yes (versioning database schema)
- Note: Never manually edit migration files; create new ones for schema changes

**`frontend/dist/`:**
- Purpose: Compiled Angular app output
- Generated: Yes (by `npm run build`)
- Committed: No (but deployed to Netlify)
- Build command: `cd frontend && npm install && npm run build -- --configuration production`
- Output published to: `frontend/dist/stockr` (must match netlify.toml `publish` directory)

**`backend/bin/` and `backend/obj/`:**
- Purpose: .NET build artifacts
- Generated: Yes (auto-generated during build)
- Committed: No (.gitignore)

**`frontend/node_modules/`:**
- Purpose: npm dependencies
- Generated: Yes (by `npm install`)
- Committed: No (.gitignore)

**`auth_service/venv/`:**
- Purpose: Python virtual environment
- Generated: Yes (by `python -m venv venv`)
- Committed: No (.gitignore)

**`.planning/codebase/`:**
- Purpose: GSD codebase analysis documents (this directory)
- Generated: Yes (by `/gsd-map-codebase` command)
- Committed: Yes (versioned with codebase for consistency)
- Contents: ARCHITECTURE.md, STRUCTURE.md, CONVENTIONS.md, TESTING.md, CONCERNS.md, STACK.md, INTEGRATIONS.md

---

*Structure analysis: 2026-11-23*
