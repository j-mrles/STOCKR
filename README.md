# STOCKR — AI Stock Sentiment Dashboard

A full-stack platform that aggregates real-time stock news and prices, with AI-driven sentiment analysis for actionable market insights. Built with **Angular 17** frontend and **ASP.NET Core 9** backend.

## Architecture

```
Angular (FE) :4200  ──>  ASP.NET Core (BE) :5100  ──>  MarketStack API / TheNewsAPI
```

## Tech Stack

| Layer | Stack |
|---|---|
| **Frontend** | Angular 17, TypeScript, SCSS, Signals, standalone components |
| **Backend** | ASP.NET Core 9 (C#), Clean Architecture, CQRS, JWT auth, Swagger |
| **Testing** | Karma + Jasmine (FE), dotnet test (BE) |

## Getting Started

### Prerequisites

- Node.js 18+
- .NET SDK 9.0+

### Setup

```bash
# Install all dependencies
make frontend-install
make backend-restore
```

### Run everything

```bash
make run-all              # Starts both services on localhost
```

Or start individually:

```bash
make run-frontend         # http://localhost:4200
make run-backend          # http://localhost:5100 (Swagger at /swagger)
```

### Test credentials

- **Username:** `jmrles`
- **Password:** `123`

### Network access (test on phone)

```bash
make run-network          # Binds all services to 0.0.0.0
make get-ip               # Shows your local IP
```

### Other commands

```bash
make kill-ports           # Kill processes on ports 5100, 4200
```

## Project Structure

```
STOCKR/
├── frontend/                        # Angular 17 app
│   └── src/app/
│       ├── pages/
│       │   ├── home/                # Dashboard — watchlist & stock quotes
│       │   ├── login/               # Authentication page
│       │   ├── analytics/           # Stock analytics view
│       │   ├── news/                # News feed page
│       │   └── portfolio/           # Portfolio tracker
│       ├── core/
│       │   ├── auth/                # Auth service & route guard
│       │   ├── config/              # App configuration
│       │   ├── news/                # News data service
│       │   └── stocks/              # Stock data services
│       └── app.component.ts
│
├── backend/src/                     # ASP.NET Core 9 API
│   ├── Stockr.Api/                  # API layer
│   │   └── Controllers/
│   │       ├── AuthController.cs    # JWT login
│   │       ├── StockController.cs   # Stock quotes (single + batch)
│   │       └── NewsController.cs    # News aggregation
│   ├── Stockr.Application/         # Business logic (CQRS)
│   ├── Stockr.Domain/              # Domain models
│   └── Stockr.Infrastructure/      # External service integrations
│
├── docs/                            # Documentation
│   └── DEPLOYMENT.md               # Deployment guide
└── Makefile                         # Build automation
```

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/auth/login` | Authenticate user (returns JWT) |
| GET | `/api/stock/{symbol}` | Real-time quote for a single stock |
| GET | `/api/stock/multiple?symbols=AAPL,NVDA` | Batch quotes |
| GET | `/api/news?limit=20` | Latest financial news |
| GET | `/swagger` | API documentation |

## Key Features

- JWT authentication with protected routes
- Real-time stock price quotes (MarketStack API)
- Auto-refreshing watchlist (15-second intervals)
- News aggregation from TheNewsAPI
- Analytics and portfolio tracking pages
- Dark theme UI
- Network mode for mobile testing
- Swagger API docs

## Development

```bash
# Frontend
cd frontend && ng serve

# Backend
cd backend/src/Stockr.Api && dotnet run --urls http://localhost:5100

# Run tests
cd frontend && npm test       # Angular (Karma + Jasmine)
cd backend && dotnet test     # .NET
```

## Contributors

**Javier Morales** — Software Engineer
