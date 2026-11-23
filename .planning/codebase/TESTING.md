# Testing Patterns

**Analysis Date:** 2026-11-23

## Test Framework

**Runner:**

**Frontend:**
- **Framework:** Karma (via Angular CLI)
- **Config:** `frontend/karma.conf.js`
- **Test framework:** Jasmine
- **Coverage reporter:** istanbul/nyc (via karma-coverage)
- **Build config:** `frontend/angular.json` - test section configured with karma

**Backend:**
- **Framework:** xUnit.NET
- **Config:** None (uses NUnit conventions)
- **Test SDK:** Microsoft.NET.Test.Sdk
- **Mocking:** Moq (via NuGet package)
- **Coverage:** coverlet.collector
- **Project file:** `backend/tests/Stockr.Tests/Stockr.Tests.csproj` with:
  - Target framework: `net10.0`
  - Nullable: enabled
  - Using implicit: enabled
  - Global using: `using Xunit;` (via ItemGroup)

**E2E:**
- **Framework:** Playwright
- **Config:** `playwright.config.ts` at project root
- **Test directory:** `tests/`
- **Browser:** Chromium
- **Base URL:** `http://localhost:4200`
- **Timeout:** 30 seconds per test
- **Screenshots:** Captured on failure only

**Run Commands:**

```bash
# Frontend unit tests (Angular/Jasmine)
cd frontend && npm test                          # Run tests
cd frontend && npm test -- --watch=false         # Single run
cd frontend && npm test -- --code-coverage       # With coverage

# Backend unit tests (xUnit)
cd backend && dotnet test                        # Run all tests
cd backend && dotnet test --no-build             # Run existing build
cd backend && dotnet test /p:CollectCoverage=true  # With coverage

# E2E tests (Playwright)
npx playwright test                              # Run all tests
npx playwright test --headed                     # Show browser
npx playwright test tests/stockr-dashboard.spec.ts  # Specific test file
npx playwright show-report                       # View HTML report
```

## Test File Organization

**Location:**

**Frontend:**
- **Pattern:** Co-located with source (not enforced)
- **Status:** No `.spec.ts` files found in `frontend/src/app/` - testing coverage minimal
- **Configuration:** `tsconfig.spec.json` exists (see `angular.json` test builder)
- **Entry point:** `frontend/src/test.ts` (Karma setup)

**Backend:**
- **Location:** Separate directory `backend/tests/Stockr.Tests/`
- **Structure:**
  ```
  backend/tests/Stockr.Tests/
  ├── Api/
  │   ├── AuthControllerTests.cs
  │   ├── StockControllerTests.cs
  │   ├── AgentControllerTests.cs
  ├── Application/
  │   ├── AuthControllerTests.cs
  │   ├── LoginCommandHandlerTests.cs
  │   ├── RegisterCommandHandlerTests.cs
  │   ├── CommandDispatcherTests.cs
  │   ├── WatchlistTests.cs
  ```

**E2E:**
- **Location:** `tests/` directory (project root)
- **File:** `tests/stockr-dashboard.spec.ts`
- **Pattern:** Single test file for integration testing

**Naming:**
- **Backend:** `{ComponentName}Tests.cs` (e.g., `AuthControllerTests.cs`, `LoginCommandHandlerTests.cs`)
- **E2E:** `{Feature}.spec.ts` (e.g., `stockr-dashboard.spec.ts`)

## Test Structure

**Suite Organization:**

**Backend (xUnit):**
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
        // Arrange
        _validatorMock
            .Setup(v => v.ValidateAsync("jmrles", "123", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserValidationResult(1, "jmrles"));
        _jwtMock
            .Setup(j => j.Generate(1, "jmrles"))
            .Returns("fake.jwt.token");

        // Act
        var result = await _handler.HandleAsync(new LoginCommand("jmrles", "123"));

        // Assert
        Assert.True(result.IsAuthenticated);
        Assert.Equal("fake.jwt.token", result.Token);
        Assert.Null(result.Message);
    }
}
```

**E2E (Playwright):**
```typescript
import { test, expect } from '@playwright/test';

test.describe('STOCKR Landing Page', () => {
  test('loads landing page', async ({ page }) => {
    await page.goto('/');
    await expect(page).toHaveTitle(/stockr/i);
  });
});

test.describe('STOCKR Dashboard (Authenticated)', () => {
  test.beforeEach(async ({ page }) => {
    // Login first
    await page.goto('/login');
    const inputs = page.locator('input');
    await inputs.nth(0).fill('jmrles');
    await inputs.nth(1).fill('123');
    await page.locator('button[type="submit"]').first().click();
    await page.waitForURL('**/home', { timeout: 10000 });
  });

  test('home page renders watchlist', async ({ page }) => {
    await expect(page.locator('.dashboard, .watchlist').first()).toBeVisible({ timeout: 10000 });
  });
});
```

**Patterns:**

**Setup (Arrange):**
- **Backend:** Constructor sets up mocks; test method sets up expectations with `.Setup()`
- **E2E:** `test.beforeEach()` performs common setup (e.g., login)

**Execution (Act):**
- **Backend:** Call the method under test: `var result = await _handler.HandleAsync(...)`
- **E2E:** Perform user actions: `await page.goto()`, `await page.locator().fill()`, `await page.locator().click()`

**Verification (Assert):**
- **Backend:** xUnit assertions: `Assert.True()`, `Assert.Equal()`, `Assert.Null()`, `Assert.Throws<T>()`
- **E2E:** Playwright expectations: `await expect(page).toHaveTitle()`, `await expect(page.url()).toContain()`

**Teardown:**
- **Backend:** Implicit (mocks cleaned up after test)
- **E2E:** `test.afterEach()` for cleanup if needed (not observed in this codebase)

## Mocking

**Framework:**
- **Backend:** Moq
  - Version: 4.20.72 (from `.csproj`)
  - Used for interface mocking

**Patterns:**

**Setup Mocks:**
```csharp
private readonly Mock<IUserCredentialValidator> _validatorMock = new();

_validatorMock
    .Setup(v => v.ValidateAsync("jmrles", "123", It.IsAny<CancellationToken>()))
    .ReturnsAsync(new UserValidationResult(1, "jmrles"));
```

**Access Mock Object:**
```csharp
var handler = new LoginCommandHandler(_validatorMock.Object, _jwtMock.Object);
```

**Verify Mock Calls (if needed):**
- Pattern not shown in test examples; Moq supports `.Verify()` but not observed here

**What to Mock:**
- External dependencies (repositories, services, validators)
- HttpClient and HTTP calls
- Logging interfaces (ILogger)
- Command dispatcher
- JWT token services

**What NOT to Mock:**
- Domain models (User, RobinhoodToken, WatchlistItem)
- Value objects
- Database (use InMemory EF Core in integration tests)
- Core business logic handlers (test them directly)

## Fixtures and Factories

**Test Data:**

**Backend Examples:**
```csharp
// Inline test data
var command = new LoginCommand("jmrles", "123");
var userValidation = new UserValidationResult(1, "jmrles");
var loginResult = new LoginResult(true, "fake.jwt.token", null);

// Mocked return values
.ReturnsAsync(new LoginResult(true, "fake.jwt.token", null));
.ReturnsAsync((UserValidationResult?)null);  // For failure cases
```

**E2E Test Data:**
```typescript
// Credentials in tests
username: 'jmrles'
password: '123'

// Stock symbols
'NVDA', 'AAPL', etc.

// API endpoints
'http://localhost:5100/api/stock/AAPL'
'http://localhost:5100/api/robinhood/portfolio'
```

**Location:**
- **Backend:** Inline in test methods; no separate fixtures file
- **E2E:** Hardcoded credentials and URLs in test file

## Coverage

**Requirements:**
- **Frontend:** No explicit coverage requirement detected; karma-coverage configured but not enforced
- **Backend:** No explicit coverage requirement; coverlet.collector included
- **E2E:** No coverage tracking (integration testing)

**View Coverage:**

**Frontend:**
```bash
cd frontend
npm test -- --code-coverage
# Coverage report at: frontend/coverage/stockr/
```

**Backend:**
```bash
cd backend
dotnet test /p:CollectCoverage=true
# Coverage output during test run
```

## Test Types

**Unit Tests:**

**Scope:** Individual classes, functions, methods in isolation
**Approach:** Mocking all external dependencies
**Examples:**
- `LoginCommandHandlerTests.cs` - Tests handler logic with mocked validator and JWT service
- `AuthControllerTests.cs` - Tests controller with mocked command dispatcher
- Backend focus: Most tests are unit tests at handler/controller level

**Files:**
- `backend/tests/Stockr.Tests/Api/AuthControllerTests.cs`
- `backend/tests/Stockr.Tests/Application/LoginCommandHandlerTests.cs`
- `backend/tests/Stockr.Tests/Application/RegisterCommandHandlerTests.cs`

**Integration Tests:**

**Scope:** Multiple components working together
**Status:** Limited in this codebase; not explicitly separated from unit tests
**Could use:** InMemory EF Core for database testing (dependency available in `.csproj`)
**Example:** WatchlistTests.cs may test repository + handler together

**E2E Tests:**

**Framework:** Playwright
**Scope:** Full application flow from UI to backend
**Coverage:**
- Landing page load
- Login flow with test credentials
- Dashboard navigation (home, portfolio, analytics, news pages)
- API endpoint health checks (robinhood portfolio, positions, stock quotes, news)
- Watchlist display on home page
- Portfolio page rendering

**File:** `tests/stockr-dashboard.spec.ts` (110 lines)

**Key Tests:**
1. Landing page loads and renders
2. Login form renders with input fields
3. User can login with test credentials and navigate to `/home`
4. Dashboard shows watchlist (NVDA stock)
5. Portfolio page displays holdings section
6. Analytics page loads
7. News page loads
8. Backend API endpoints respond (health, portfolio, positions, stock quote, news)

**Timeout:** 30 seconds per test; navigation waits up to 10 seconds

## Test Patterns

**Async Testing:**

**Backend (xUnit):**
```csharp
[Fact]
public async Task HandleAsync_ValidCredentials_ReturnsAuthenticatedWithToken()
{
    // Setup
    _validatorMock
        .Setup(v => v.ValidateAsync("jmrles", "123", It.IsAny<CancellationToken>()))
        .ReturnsAsync(new UserValidationResult(1, "jmrles"));

    // Act
    var result = await _handler.HandleAsync(new LoginCommand("jmrles", "123"));

    // Assert
    Assert.True(result.IsAuthenticated);
}
```

**E2E (Playwright):**
```typescript
test('can login with test credentials', async ({ page }) => {
  await page.goto('/login');
  const inputs = page.locator('input');
  await inputs.nth(0).fill('jmrles');
  await inputs.nth(1).fill('123');
  await page.locator('button[type="submit"]').first().click();
  await page.waitForURL('**/home', { timeout: 10000 });
  await expect(page.url()).toContain('/home');
});
```

**Error Testing:**

**Backend Pattern:**
```csharp
[Fact]
public async Task HandleAsync_InvalidCredentials_ReturnsNotAuthenticated()
{
    _validatorMock
        .Setup(v => v.ValidateAsync("wrong", "bad", It.IsAny<CancellationToken>()))
        .ReturnsAsync((UserValidationResult?)null);  // Simulate validation failure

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
```

**E2E Pattern:**
```typescript
test('portfolio page shows account summary or loading', async ({ page }) => {
  await page.goto('/portfolio');
  // Multiple valid states checked
  const target = page.getByText('Loading portfolio')
    .or(page.getByText('No positions'))
    .or(page.locator('.account-summary'))
    .or(page.getByText('Failed'));
  await expect(target.first()).toBeVisible({ timeout: 10000 });
});

test('robinhood portfolio endpoint responds', async ({ request }) => {
  const response = await request.get('http://localhost:5100/api/robinhood/portfolio');
  // Accept multiple valid responses
  expect([200, 500]).toContain(response.status());
});
```

## Test Organization Best Practices

**Naming Convention for Tests:**
- **Pattern:** `{MethodName}_{Condition}_{ExpectedResult}`
- **Examples:**
  - `HandleAsync_ValidCredentials_ReturnsAuthenticatedWithToken`
  - `HandleAsync_InvalidCredentials_ReturnsNotAuthenticated`
  - `HandleAsync_NullCommand_ThrowsArgumentNullException`
  - `Constructor_NullValidator_ThrowsArgumentNullException`

**AAA Pattern (Arrange-Act-Assert):**
- All tests follow this pattern
- Clear separation of setup, execution, verification

**Test Independence:**
- Each test sets up its own mocks (no shared state between tests)
- E2E tests use `test.beforeEach()` for per-test setup
- Tests can run in any order

**Meaningful Assertions:**
- Assertions are specific: `Assert.Equal("expected", actual)` not just `Assert.NotNull()`
- Multiple assertions per test acceptable for related checks

## Test Coverage Gaps

**Frontend:**
- **Gap:** No unit tests for components found in `frontend/src/app/`
- **Why:** Angular testing setup exists (Karma, Jasmine) but no `.spec.ts` files in source tree
- **Risk:** UI logic untested; component integration risks undetected
- **Recommendation:** Add component tests for auth flow, dashboard, settings

**Backend:**
- **Coverage:** Good for controllers and command handlers
- **Gap:** Service layer (stock price, Robinhood services) may be undertested
- **Gap:** Infrastructure layer (repositories, authentication) minimal coverage
- **Recommendation:** Add integration tests with InMemory EF Core database

**E2E:**
- **Coverage:** Happy path covered (login, navigation, page loads)
- **Gap:** No error scenarios tested (failed login, missing data)
- **Gap:** No multi-user scenarios
- **Gap:** No performance testing
- **Recommendation:** Add negative test cases, edge cases, performance benchmarks

---

*Testing analysis: 2026-11-23*
