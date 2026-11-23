# Technology Stack

**Analysis Date:** 2025-02-10

## Languages

**Primary:**
- TypeScript 5.3.3 - Frontend application (`frontend/package.json`)
- C# .NET 10.0 - Backend API (`backend/src/Stockr.Api/Stockr.Api.csproj`)
- Python 3.12 - Authentication service (`auth_service/Dockerfile`)

**Secondary:**
- HTML/CSS - Frontend templates (Angular)
- Bash - Deployment scripts (`backend/start.sh`)

## Runtime

**Environment:**
- Node.js 22 - Frontend build and development
- .NET 10.0 SDK and ASP.NET 10.0 Runtime - Backend (`backend/Dockerfile`)
- Python 3.12 slim - Auth service runtime (`auth_service/Dockerfile`)

**Package Manager:**
- npm 10+ - Node.js packages (frontend)
- NuGet - .NET packages (backend)
- pip - Python packages (auth service)
- Lockfiles: `frontend/package-lock.json`, `Cargo.lock`, `poetry.lock` (if present)

## Frameworks

**Core Frontend:**
- Angular 17.3.0 - SPA framework with reactive forms and routing

**Core Backend:**
- ASP.NET Core 10.0 - REST API framework with controllers and middleware

**Authentication Service:**
- FastAPI - Python async web framework with CORS support
- Uvicorn - ASGI server for FastAPI (`auth_service/Dockerfile` runs `uvicorn main:app --host 0.0.0.0 --port 8000`)

**Testing:**
- Jasmine 5.1.1 - Angular unit testing framework
- Karma 6.4.2 - Angular test runner
- xUnit (inferred from C# test project `Stockr.Tests.csproj`)
- Playwright 1.62.1 - E2E testing (root `package.json`)

**Build/Dev:**
- @angular/cli 17.3.3 - Angular CLI for build and serve
- @angular-devkit/build-angular 17.3.3 - Angular build tooling
- dotnet CLI - .NET build tooling
- Netlify - Frontend deployment platform (`netlify.toml` configured)
- Docker - Containerization for backend and auth services

## Key Dependencies

**Critical Frontend:**
- @angular/common 17.3.0 - Angular common utilities
- @angular/forms 17.3.0 - Reactive and template-driven forms
- @angular/platform-browser-dynamic 17.3.0 - Browser platform
- @angular/router 17.3.0 - SPA routing
- rxjs 7.8.1 - Reactive programming library
- zone.js 0.14.4 - Zone execution context

**Critical Backend:**
- Microsoft.AspNetCore.Authentication.JwtBearer 10.0.12 - JWT authentication middleware
- Microsoft.EntityFrameworkCore 9.0.0 - ORM for database access
- Microsoft.EntityFrameworkCore.Sqlite 9.0.0 - SQLite database provider
- Microsoft.SemanticKernel 1.79.0 - AI orchestration for Gemini
- Microsoft.SemanticKernel.Connectors.Google 1.79.0-alpha - Google Gemini connector
- System.IdentityModel.Tokens.Jwt 8.23.0 - JWT token handling
- BCrypt.Net-Next 4.0.3 - Password hashing
- Swashbuckle.AspNetCore 7.2.0 - Swagger/OpenAPI documentation

**Critical Auth Service:**
- fastapi - FastAPI web framework
- uvicorn - ASGI server
- robin_stocks - Robinhood API client library for handling Robinhood authentication, device approval, and MFA

**Infrastructure:**
- Microsoft.Extensions.Http 9.0.0 - HttpClient factory and configuration
- Microsoft.AspNetCore.OpenApi 9.0.3 - OpenAPI support

## Configuration

**Environment:**
- Node.js via `.nvmrc` or build config: `NODE_VERSION = "22"` in `netlify.toml`
- npm flags: `--legacy-peer-deps` in `netlify.toml` build config
- Database connection string: `appsettings.json` - SQLite at `stockr.db`
- JWT configuration: `appsettings.json` with Issuer, Audience, ExpirationHours

**Key Configuration Files:**
- `netlify.toml` - Frontend build command and publish directory
- `frontend/netlify.toml` - Additional frontend-specific config
- `backend/Dockerfile` - Multi-stage build: SDK 10.0 → publish → ASP.NET 10.0 runtime
- `auth_service/Dockerfile` - Python 3.12 slim image
- `.env*` files (not committed) - Secrets and sensitive keys

## Secrets & Environment Variables

**Backend (appsettings.json with env var fallbacks):**
- `Jwt:Secret` or `JWT__SECRET` - JWT signing key (minimum 32 chars)
- `Jwt:Issuer` - JWT issuer claim (default: "stockr-api")
- `Jwt:Audience` - JWT audience claim (default: "stockr-app")
- `ConnectionStrings:DefaultConnection` - SQLite connection string
- `FrontendUrl` or `FRONTEND_URL` - Frontend origin for CORS
- `ApiKeys:TheNewsApi` or `THENEWSAPI_KEY` - News API key
- `ApiKeys:MarketStack` or `MARKETSTACK_KEY` - MarketStack API key
- `GoogleAI:ApiKey` or `GOOGLE_AI_API_KEY` - Google Gemini API key
- `ALLOWED_ORIGINS` - Comma-separated list of additional CORS origins

**Auth Service:**
- Configured via `main.py` - Uses `robin_stocks` library which manages Robinhood session internally

**Frontend:**
- Configuration injected at runtime via `APP_CONFIG` token in `app.config.ts`
- API URL detection: defaults to `http://localhost:5100` (dev), falls back to `https://stockr-sc3a.onrender.com` (prod)
- Local network IP detection for LAN development (192.168.*, 10.*, 172.16-31.*)
- Window variable override: `window.__API_URL__`

## Build & Deployment

**Frontend Build:**
```bash
cd frontend && npm install && npm run build -- --configuration production
```
- Build output: `frontend/dist/stockr`
- Deployment: Netlify
- Node 22 required

**Backend Build & Runtime:**
- Build: `dotnet build` in Docker multi-stage
- Runtime: ASP.NET 10.0 on port 8080 (Render maps PORT env var)
- Startup: `backend/start.sh` entry point
- Database: Migrations run on startup via `DatabaseSeeder.SeedAsync()`

**Auth Service Deployment:**
- Runtime: Python 3.12 slim
- Server: Uvicorn on 0.0.0.0:8000
- Stateless - no persistent storage

## Platform Requirements

**Development:**
- Node.js 22 LTS
- .NET 10.0 SDK
- Python 3.12
- SQLite (bundled)

**Production:**
- Frontend: Netlify (Node 22, legacy peer deps)
- Backend: Render (Docker, .NET 10.0 runtime, port 8080)
- Auth Service: Containerized (Docker, Python 3.12)
- Database: SQLite file-based (embedded, no external DB needed)

---

*Stack analysis: 2025-02-10*
