# STOCKR — AI Stock Sentiment Dashboard

A full-stack platform that aggregates real-time stock news and prices, with AI-driven sentiment analysis for actionable market insights. Built with three microservices: **Angular 17** frontend, **ASP.NET Core 9** backend, and **Python FastAPI** AI service.

## Architecture

```
Angular (FE) :4200  ──>  ASP.NET Core (BE) :5100  ──>  Python AI :8000  ──>  News APIs / Yahoo Finance
```

## Tech Stack

| Layer | Stack |
|---|---|
| **Frontend** | Angular 17, TypeScript, SCSS, Signals, standalone components |
| **Backend** | ASP.NET Core 9 (C#), Clean Architecture, CQRS, JWT auth, Swagger |
| **AI Service** | Python 3.11+, FastAPI, BeautifulSoup, requests |
| **Testing** | Karma + Jasmine (FE), dotnet test (BE), pytest (AI) |

## Getting Started

### Prerequisites

- Node.js 18+
- .NET SDK 9.0+
- Python 3.11+

### Setup

```bash
# Install all dependencies
make frontend-install
make backend-restore
make install              # Python venv + pip install
```

### Run everything

```bash
make run-all              # Starts all 3 services on localhost
```

Or start individually:

```bash
make run-frontend         # http://localhost:4200
make run-backend          # http://localhost:5100 (Swagger at /swagger)
make run                  # http://localhost:8000 (Python AI service)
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
make kill-ports           # Kill processes on ports 8000, 5100, 4200
make test                 # Run Python tests
make clean                # Remove venv and caches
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
│       │   └── config/              # App configuration
│       ├── stocks/                  # Stock data services
│       └── news/                    # News data services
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
├── main.py                          # Python FastAPI service
├── ai_service/                      # Python tests
├── requirements.txt                 # Python dependencies
└── Makefile                         # Build automation
```

## API Endpoints

### ASP.NET Backend (:5100)

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/auth/login` | Authenticate user (returns JWT) |
| GET | `/api/stock/{symbol}` | Real-time quote for a single stock |
| GET | `/api/stock/multiple?symbols=AAPL,NVDA` | Batch quotes |
| GET | `/api/news?limit=20` | Latest financial news |
| GET | `/swagger` | API documentation |

### Python AI Service (:8000)

| Method | Endpoint | Description |
|---|---|---|
| GET | `/health` | Health check |
| GET | `/stock/{symbol}` | Scrape stock price (Yahoo Finance) |
| GET | `/stock-marketstack/{symbol}` | Stock price via MarketStack API |
| GET | `/news?limit=20` | News via TheNewsAPI |

## Key Features

- JWT authentication with protected routes
- Real-time stock price quotes (MarketStack + Yahoo Finance scraping)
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

# Python AI
uvicorn main:app --reload --host 127.0.0.1 --port 8000

# Run tests
cd frontend && npm test       # Angular (Karma + Jasmine)
cd backend && dotnet test     # .NET
pytest ai_service/            # Python
```

## Contributors

**Javier Morales** — Software Engineer
