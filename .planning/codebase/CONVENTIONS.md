# Coding Conventions

**Analysis Date:** 2026-11-23

## Naming Patterns

**Files:**
- **Frontend (TypeScript/Angular):** Kebab-case with descriptive suffixes
  - Components: `app-name.component.ts` (e.g., `auth.component.ts`, `home.component.ts`)
  - Services: `name.service.ts` (e.g., `auth.service.ts`, `stock.service.ts`)
  - Guards: `name.guard.ts` (e.g., `auth.guard.ts`)
  - Interceptors: `name.interceptor.ts` (e.g., `auth.interceptor.ts`)
  - Configuration: `app.config.ts`
  - Routing: `app.routes.ts`
  - Examples: `frontend/src/app/core/auth/auth.service.ts`, `frontend/src/app/pages/settings/settings.component.ts`

- **Backend (C#):** PascalCase following .NET conventions
  - Controllers: `{Name}Controller.cs` (e.g., `AuthController.cs`, `StockController.cs`)
  - Handlers: `{CommandName}CommandHandler.cs` or `{QueryName}QueryHandler.cs` (e.g., `LoginCommandHandler.cs`, `GetWatchlistQueryHandler.cs`)
  - Domain models: `{EntityName}.cs` (e.g., `User.cs`, `RobinhoodToken.cs`, `WatchlistItem.cs`)
  - Services: `{Name}Service.cs` or `{Name}ServiceImpl.cs`
  - Repositories: `{Name}Repository.cs` (e.g., `UserRepository.cs`, `WatchlistRepository.cs`)
  - Examples: `backend/src/Stockr.Api/Controllers/AuthController.cs`, `backend/src/Stockr.Application/Auth/Login/LoginCommandHandler.cs`

- **Python (Auth Service):** snake_case
  - Main file: `main.py`
  - Request/Response models: PascalCase classes with BaseModel inheritance
  - Functions: snake_case (e.g., `get_portfolio()`, `get_positions()`)
  - Example: `auth_service/main.py`

**Functions:**
- **Frontend:** camelCase for methods
  - Service methods: `getToken()`, `setToken()`, `getQuote()`, `addSymbol()`
  - Component methods: `toggleMobileMenu()`, `selectStock()`, `onSearchInput()`
  - Private/internal: `readonly` and `private readonly` with underscore prefix for injected dependencies: `private readonly authService = inject(AuthService)`

- **Backend:** camelCase for method names (C# style: pascal-case for public methods, camelCase for private)
  - Public methods: `Generate()`, `ValidateAsync()`, `DispatchAsync()`
  - Private/internal: typically lowercase or private scoped
  - Async methods: `{Action}Async()` suffix (e.g., `ValidateAsync()`, `DispatchAsync()`)

- **Python:** snake_case
  - Async endpoints: decorated with `@app.post()`, `@app.get()`
  - Request handlers: `def login(request: LoginRequest):`, `def get_portfolio():`

**Variables:**
- **Frontend (TypeScript):**
  - Private/internal: `private readonly` or `private` with optional underscore prefix
  - Signals and computed values: camelCase (e.g., `authToken`, `isAuthenticated`, `searchQuery`)
  - Type annotations: Always present (e.g., `readonly isAuthenticated = signal<boolean>(false)`)
  - Examples from code: `private readonly authToken = signal<string | null>(null)`, `readonly isAuthenticated = computed(() => { ... })`

- **Backend (C#):**
  - Private fields: `_camelCase` with underscore prefix (e.g., `_commandDispatcher`, `_logger`, `_jwtTokenService`)
  - Public properties: `PascalCase` (e.g., `Id`, `Username`, `Email`)
  - Local variables: `camelCase` (e.g., `result`, `command`, `user`)
  - Nullable types: Explicit nullability (`string?`, `int?`)

- **Python:**
  - Variables: snake_case (e.g., `login_result`, `access_token`, `error_msg`)
  - Constants: UPPER_SNAKE_CASE

**Types:**
- **Frontend (TypeScript):**
  - Interfaces: `I{Name}` or `{Name}Interface` (not commonly used in this codebase; used for contract definitions)
  - Examples: `LoginResponse`, `StockPrice`, `RobinhoodPortfolio` (see `auth.service.ts`)
  - Convention: Export interfaces at module level
  - File location: Defined at top of service or in separate `.ts` file near consumer

- **Backend (C#):**
  - Domain entities: `{Name}` without prefix (e.g., `User`, `RobinhoodToken`, `WatchlistItem`)
  - Request/Response DTOs: `{Name}Request`, `{Name}Response` (e.g., `LoginRequest`, `LoginResponse`)
  - Commands: `{Action}Command` (e.g., `LoginCommand`, `RegisterCommand`)
  - Query results: `{Name}Result` (e.g., `LoginResult`, `RegisterResult`)
  - Abstractions/Interfaces: `I{Name}` (e.g., `ICommandDispatcher`, `IUserRepository`, `IJwtTokenService`)

- **Python:**
  - Pydantic models: `{Name}` PascalCase with BaseModel inheritance
  - Examples: `LoginRequest(BaseModel)`, `LoginResponse(BaseModel)`

## Code Style

**Formatting:**
- **Frontend:** TypeScript uses no explicit formatter config detected (follows Angular defaults)
  - Indentation: 2 spaces (inferred from code)
  - Line length: No explicit limit observed
  - Import order: Angular core → third-party → local modules
  - Semicolons: Present (TypeScript/JavaScript convention)

- **Backend:** C# project - no explicit .editorconfig found
  - Indentation: 4 spaces (C# convention)
  - Namespace: File-scoped namespaces used (e.g., `namespace Stockr.Domain.Users;`)
  - Braces: Allman style (opening brace on new line for classes, same line for methods)
  - Nullable annotations: Enabled (`<Nullable>enable</Nullable>` in `.csproj`)

- **Python:** FastAPI service
  - Indentation: 4 spaces (Python PEP 8)
  - Line length: 88 characters (inferred Black formatting)
  - Type hints: Present for function parameters

**Linting:**
- **Frontend:** No `.eslintrc` or linting config found in project root (uses Angular CLI defaults)
  - Run command: `ng lint` (defined in `frontend/package.json`)
  - Likely uses Angular ESLint defaults

- **Backend:** No explicit linting config found
  - Code analysis: Likely uses built-in C# analyzers

- **Python:** No linting config found (uses FastAPI/Pydantic conventions)

## Import Organization

**Order:**

**Frontend (TypeScript):**
1. Angular core imports (`@angular/core`, `@angular/common`, etc.)
2. Third-party libraries (`rxjs`, etc.)
3. Local module imports (relative paths or path aliases)
4. Example from `app.component.ts`:
   ```typescript
   import { NgFor, NgIf, NgClass } from '@angular/common';
   import { ChangeDetectionStrategy, Component, inject, computed, signal } from '@angular/core';
   import { Router, RouterLink, RouterLinkActive, RouterOutlet, NavigationEnd } from '@angular/router';
   import { filter, map } from 'rxjs/operators';
   import { toSignal } from '@angular/core/rxjs-interop';
   import { AuthService } from './core/auth/auth.service';
   ```

**Backend (C#):**
1. `System` and `System.Collections` namespaces
2. `System.Threading` and async-related namespaces
3. `Microsoft.*` namespaces (framework)
4. `Stockr.*` namespaces (local project)
5. Example from `AuthController.cs`:
   ```csharp
   using System;
   using System.Threading;
   using System.Threading.Task;
   using Microsoft.AspNetCore.Mvc;
   using Microsoft.AspNetCore.RateLimiting;
   using Microsoft.Extensions.Logging;
   using Stockr.Api.Contracts.Auth;
   using Stockr.Application.Auth.Login;
   ```

**Path Aliases:**
- **Frontend:** `tsconfig.base.json` likely defines path aliases; not visible in this reading but Angular conventions suggest `@app/*` or similar
- **Backend:** Uses logical namespacing; no path aliases

## Error Handling

**Patterns:**

**Frontend (TypeScript/Angular):**
- Services use Observable-based error handling (RxJS)
- No explicit error handling middleware visible; likely delegated to HTTP interceptor
- Methods return Observables: callers responsible for error subscription
- Example: `login(request: LoginRequest): Observable<LoginResponse>`
- Storage access checked with `typeof window === 'undefined'` for SSR compatibility (see `auth.service.ts`)

**Backend (C#):**
- Constructor validation: `ArgumentNullException.ThrowIfNull(paramName)` pattern (see `LoginCommandHandler.cs`)
- Null coalescing operator for required config: `_secret = configuration["Jwt:Secret"] ?? throw new InvalidOperationException(...)`
- try-catch in controllers wraps command dispatch; logs errors, returns safe HTTP responses
- Controllers return specific HTTP status codes: `BadRequest()`, `Unauthorized()`, `NotFound()`, `Ok()`, `Conflict()`
- Example from `AuthController.cs`:
  ```csharp
  try
  {
      var result = await _commandDispatcher.DispatchAsync<LoginCommand, LoginResult>(command, cancellationToken);
      if (!result.IsAuthenticated)
          return Unauthorized(new LoginResponse(false, null, result.Message ?? "Invalid credentials."));
      return Ok(new LoginResponse(true, result.Token, null));
  }
  catch (Exception ex)
  {
      _logger.LogError(ex, "Unhandled error during login.");
      return StatusCode(StatusCodes.Status500InternalServerError,
          new LoginResponse(false, null, "Login service unavailable. Please try again."));
  }
  ```

**Python (Auth Service):**
- try-except blocks in endpoints catch all exceptions
- Returns structured response models
- Error messages returned in response (not in HTTP status alone)
- Example: `LoginResponse(success=False, message=f"Login error: {error_msg}")`

## Logging

**Framework:**
- **Frontend:** `console.log()` for development; no logging framework detected
  - Example: `console.log('Selected stock:', symbol);` in `app.component.ts`
  - Pattern: Direct console calls in component methods

- **Backend:** `ILogger<T>` from Microsoft.Extensions.Logging
  - Injected via dependency injection: `ILogger<AuthController> logger`
  - Called as: `_logger.LogError(ex, "message")`
  - Example: `_logger.LogError(ex, "Unhandled error during login.");`

- **Python:** No explicit logging framework detected; uses `print()` for errors
  - Example: `print(f"Auth service error: {ex.Message}")`

## Comments

**When to Comment:**
- **Frontend:** Minimal comments observed; code is self-documenting
  - Inline comments rare; prefer clear method names
  - Block comments on complex logic (search filtering, state management)

- **Backend:**
  - XML documentation (`///`) on public methods and types (C# convention)
  - Validation logic includes inline comments explaining regex or business rules
  - Example from `StockController.cs`:
    ```csharp
    /// <summary>
    /// Gets real-time quote for a single stock symbol
    /// </summary>
    /// <param name="symbol">Stock symbol (e.g., AAPL, NVDA)</param>
    ```

- **Python:** Module-level docstring at top of `main.py`
  - Function docstrings for API endpoints
  - Inline comments for complex business logic

**JSDoc/TSDoc:**
- **Frontend:** Not observed in this codebase
- **Backend:** XML doc comments used (`///` syntax)
  - Attributes: `<summary>`, `<param>`, `<returns>`, `<exception>`
- **Python:** Docstrings in triple quotes

## Function Design

**Size:**
- **Frontend:** Small to medium (10-50 lines typical)
  - Service methods: 1-5 lines
  - Component methods: 10-20 lines
  - Examples: `getToken()` is 6 lines, `selectStock()` is 4 lines

- **Backend:** Small to medium (10-30 lines typical)
  - Handler methods: 10-20 lines (business logic separated)
  - Controller methods: 15-30 lines (validation + dispatch + response)
  - Service methods: 5-15 lines

- **Python:** Small (5-20 lines typical)
  - Endpoint handlers: 10-15 lines

**Parameters:**
- **Frontend:** 0-3 parameters typical
  - Use dependency injection for services: `private readonly authService = inject(AuthService)`
  - Use signals for state instead of multiple method parameters
  - Example: `selectStock(symbol: string): void` takes one param

- **Backend:** 0-2 parameters typical plus CancellationToken
  - Command/Query objects bundle parameters: `LoginCommand(username, password)`
  - CancellationToken always last: `async Task<Result> HandleAsync(Command cmd, CancellationToken cancellationToken = default)`
  - Dependency injection via constructor: `public AuthController(ICommandDispatcher dispatcher, ILogger logger)`

- **Python:** Pydantic request object per endpoint
  - `def login(request: LoginRequest):` extracts fields from request

**Return Values:**
- **Frontend:**
  - Services return Observable or Signal
  - `getToken(): string | null`
  - `login(request): Observable<LoginResponse>`
  - Void for state mutations

- **Backend:**
  - Async handlers return Result objects: `Task<LoginResult>`, `Task<RegisterResult>`
  - Controllers return `ActionResult<ResponseType>`
  - Command handlers return domain result types

- **Python:**
  - Endpoint handlers return response models or dicts
  - `LoginResponse(...)` with structured fields

## Module Design

**Exports:**

**Frontend (TypeScript):**
- Services export class and interfaces
  - Example `auth.service.ts`:
    ```typescript
    export interface LoginResponse { ... }
    export interface LoginRequest { ... }
    @Injectable({ providedIn: 'root' })
    export class AuthService { ... }
    ```

- Components export component class only
  - Example `app.component.ts`:
    ```typescript
    @Component({ ... })
    export class AppComponent { ... }
    ```

**Backend (C#):**
- Namespaces organize exports (implicit public classes)
- Example: `namespace Stockr.Domain.Users;` exports `User` class
- Handler classes exported from namespace: `Stockr.Application.Auth.Login` exports `LoginCommandHandler`
- Interfaces defined in `Abstractions` subdirectories: `Stockr.Application.Auth.Abstractions`

**Barrel Files:**
- **Frontend:** Not observed in this codebase; each file imported individually
- **Backend:** Not applicable (C# uses namespacing)
- **Python:** Not applicable (single main.py)

## Dependency Injection

**Frontend (Angular):**
- Constructor injection via `inject()` function (modern standalone pattern)
  - Example from `auth.service.ts`:
    ```typescript
    private readonly http = inject(HttpClient);
    private readonly config = inject(APP_CONFIG);
    ```
  - Alternative: Traditional constructor params (not seen in this codebase)
  - Services registered with `@Injectable({ providedIn: 'root' })`

**Backend (C#):**
- Constructor injection (traditional ASP.NET Core)
  - Example from `LoginCommandHandler.cs`:
    ```typescript
    public LoginCommandHandler(
        IUserCredentialValidator credentialValidator,
        IJwtTokenService jwtTokenService)
    {
        ArgumentNullException.ThrowIfNull(credentialValidator);
        ArgumentNullException.ThrowIfNull(jwtTokenService);
        _credentialValidator = credentialValidator;
        _jwtTokenService = jwtTokenService;
    }
    ```

**Python:**
- Not applicable (FastAPI uses function-level dependency injection via parameters)

## Null Handling

**Frontend (TypeScript):**
- Nullable types: `string | null`, `SomeType | null`
- Null checks: `if (!token || token.length === 0)`
- Example from `auth.service.ts`: `private readonly authToken = signal<string | null>(null)`

**Backend (C#):**
- Nullable reference types enabled: `<Nullable>enable</Nullable>` in `.csproj`
- Nullable syntax: `string?`, `int?`
- Null-coalescing: `value ?? fallback`
- Null-coalescing assignment: `_field ??= value`
- Null checks: `if (user is null)`, `if (!result.IsAuthenticated)`

**Python:**
- Union types: `str | None`
- None checks: `if login_result is None:`, `if positions:` (truthiness)
- Optional fields in Pydantic: `mfa_code: str | None = None`

## Async Patterns

**Frontend (Angular):**
- RxJS Observables for async operations
- `toSignal()` to convert Observable to signal for template binding
- `async/await` NOT used in services; kept Observables
- Component lifecycle: `OnInit`, `OnDestroy` lifecycle hooks
- Example from `app.component.ts`:
  ```typescript
  readonly isLandingPage = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map(e => e.urlAfterRedirects === '/')
    ),
    { initialValue: this.router.url === '/' }
  );
  ```

**Backend (C#):**
- `async/await` throughout
- Methods suffixed with `Async` when async: `LoginAsync()`, `ValidateAsync()`
- `CancellationToken` always accepted: `CancellationToken cancellationToken = default`
- Example: `public async Task<LoginResult> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)`

**Python:**
- Synchronous endpoints; async not explicitly used
- FastAPI handles async implicitly if needed
- Example: `def login(request: LoginRequest):` (sync)

---

*Convention analysis: 2026-11-23*
