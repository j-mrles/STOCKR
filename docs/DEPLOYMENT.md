# STOCKR Deployment Guide

STOCKR runs as two services: an Angular frontend on Netlify and an ASP.NET Core backend on Render.

```
                        Production
                        ----------
Angular (FE)  ──>  Netlify (static)
                        |
                        v
ASP.NET (BE)  ──>  Render (Docker)  ──>  MarketStack API / TheNewsAPI
```

---

## 1. Frontend — Netlify

| Item | Value |
|------|-------|
| Framework | Angular 17 |
| Host | [Netlify](https://netlify.com) |
| Build command | `npm install && npm run build -- --configuration production` |
| Publish directory | `frontend/dist/stockr` |
| Base directory | `frontend` |
| Node version | 20 |

**Config file:** `netlify.toml` (repo root)

The root `netlify.toml` sets the base to `frontend` and configures a catch-all redirect (`/* -> /index.html`) for Angular's client-side routing.

**API connection:** The frontend resolves the backend URL at runtime in `frontend/src/app/core/config/app.config.ts`:
- **Production:** `https://stockr-sc3a.onrender.com`
- **Local dev:** `http://localhost:5100`
- **Network/mobile:** `http://<local-ip>:5100`

**Deploy:** Push to `main` triggers an automatic build on Netlify.

---

## 2. Backend — Render

| Item | Value |
|------|-------|
| Framework | ASP.NET Core 9 (C#) |
| Host | [Render](https://render.com) |
| Runtime | Docker (`backend/Dockerfile`) |
| Production URL | `https://stockr-sc3a.onrender.com` |
| Plan | Free tier |

**Config files:**
- `backend/Dockerfile` — multi-stage build (SDK 9.0 build, ASP.NET 9.0 runtime)
- `backend/render.yaml` — Render service definition
- `backend/start.sh` — entrypoint that reads the `PORT` env var from Render

**Environment variables** (set in Render dashboard):

| Variable | Purpose |
|----------|---------|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `PORT` | Set automatically by Render |
| `ConnectionStrings__DefaultConnection` | Database connection string (if using external DB) |

**Docker build flow:**
1. Restore NuGet packages from `Stockr.sln`
2. Build `Stockr.Api` in Release mode
3. Publish to `/app/publish`
4. Runtime image runs `start.sh` which sets `ASPNETCORE_URLS=http://0.0.0.0:$PORT` and starts the app

**External APIs called directly by the backend:**
- **MarketStack** — stock price quotes (`FinnhubStockPriceService.cs`)
- **TheNewsAPI** — financial news articles (`NewsController.cs`)

**Deploy:** Push to `main` triggers an automatic build on Render.

---

## CI/CD

**GitHub Actions** (`.github/workflows/ci.yml`):
- Triggers on push/PR to `main`

**Auto-deploy pipeline:**

| Service | Trigger | Host |
|---------|---------|------|
| Frontend | Push to `main` | Netlify |
| Backend | Push to `main` | Render |

---

## Local Development

Start both services:
```bash
make run-all
```

Or individually:
```bash
make run-frontend     # http://localhost:4200
make run-backend      # http://localhost:5100
```

Test on phone (same WiFi):
```bash
make run-network      # binds all to 0.0.0.0
make get-ip           # shows your local IP
```

Kill everything:
```bash
make kill-ports
```
