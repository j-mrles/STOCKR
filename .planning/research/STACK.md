# Stack Additions: ML + LLM Trading Signals

**Project:** STOCKR — v1.0 AI Trading Intelligence milestone
**Researched:** 2026-11-23
**Confidence:** HIGH (all additions verified against PyPI, official docs, or current web sources)

---

## Python (Auth Service additions)

The auth service (`auth_service/main.py`) currently has only three dependencies: `fastapi`, `uvicorn`, `robin_stocks`. All ML signal work lives here because it already has Robinhood access via `robin_stocks` and is the natural home for Python-native computation.

### Technical Indicators

**Use: `ta` 0.11.0** (bukosabino/ta on PyPI)

```
ta==0.11.0
```

**Why `ta` over `pandas-ta`:** pandas-ta (the original) is in maintenance-only mode as of 2024-2025 — the maintainer explicitly stated releases are limited to yearly updates due to unsustainable funding. `ta` 0.11.0 was released November 2023, is pure Python + pandas/numpy, requires no C library compilation, and covers every indicator needed: RSI, MACD, Bollinger Bands, EMA, SMA, ATR, volume indicators. It installs cleanly in a Docker container without system-level dependencies.

**Why not TA-Lib:** Requires compiling C code at Docker build time. Adds complexity to the Dockerfile and can fail on slim images. Performance advantage is irrelevant at the volume of this app (< 50 symbols daily).

**Indicators available:**
- RSI: `ta.momentum.RSIIndicator(close=df['close'], window=14).rsi()`
- MACD: `ta.trend.MACD(close=df['close']).macd_diff()`
- Bollinger Bands: `ta.volatility.BollingerBands(close=df['close']).bollinger_hband()` / `lband()`
- EMA/SMA: `ta.trend.EMAIndicator` / `ta.trend.SMAIndicator`
- Volume anomaly: `ta.volume.OnBalanceVolumeIndicator` or z-score on `ta.volume.MFIIndicator`

Requires `pandas` and `numpy` as dependencies (both already pulled transitively by `robin_stocks`; pin explicitly).

```
pandas>=2.0.0
numpy>=1.26.0
ta==0.11.0
```

---

### News Sentiment Scoring

**Use: `vaderSentiment` 3.3.2**

```
vaderSentiment==3.3.2
```

**Why VADER over FinBERT/transformers:** This app already has Gemini 2.5 Flash doing the deep reasoning layer. VADER's job is to produce a numeric score per headline that feeds into the signal vector — it does not need to understand nuanced financial language. VADER is zero-dependency, runs in < 1ms per headline, requires no GPU, no model download, and no inference latency. The score (compound -1.0 to +1.0) is exactly what the signal aggregation layer needs.

**Why not transformers/FinBERT:** FinBERT would add a ~400MB model download to the Docker image, significant cold-start time on Render's free tier, and GPU pressure where none exists. FinBERT accuracy benefits are wasted when Gemini is re-reasoning over the signals anyway. A 2024 benchmark study confirmed "domain match mattered more than model size" — meaning cheap scoring plus a good LLM reasoning layer outperforms heavy NLP + no LLM.

**Usage pattern:**
```python
from vaderSentiment.vaderSentiment import SentimentIntensityAnalyzer

analyzer = SentimentIntensityAnalyzer()
scores = [analyzer.polarity_scores(headline)["compound"] for headline in headlines]
sentiment_score = sum(scores) / len(scores) if scores else 0.0
```

---

### Scheduled Job Execution

**Use: `APScheduler` 3.11.3**

```
APScheduler>=3.10.0,<4.0
```

**Why APScheduler 3.x not 4.x:** APScheduler 4.0 is still in alpha (4.0.0a6 as of April 2025, not yet stable as of November 2026). The 3.x API is proven, well-documented, and directly supports FastAPI via `AsyncIOScheduler`. Use `<4.0` pin to avoid accidental upgrade to unstable alpha.

**Why not Celery:** Celery requires a message broker (Redis or RabbitMQ) — a third infrastructure component that doesn't exist in this stack. APScheduler runs in-process alongside Uvicorn with zero additional infrastructure.

**Integration with FastAPI lifespan:**
```python
from contextlib import asynccontextmanager
from apscheduler.schedulers.asyncio import AsyncIOScheduler
from apscheduler.triggers.cron import CronTrigger

@asynccontextmanager
async def lifespan(app: FastAPI):
    scheduler = AsyncIOScheduler()
    scheduler.add_job(run_daily_analysis, CronTrigger(hour=8, minute=30))  # 8:30 AM UTC = pre-market EST
    scheduler.start()
    yield
    scheduler.shutdown()

app = FastAPI(lifespan=lifespan)
```

The manual "Analyze now" button in the Angular dashboard calls a POST endpoint on the auth service that fires the same job function immediately outside the schedule.

---

### Async HTTP Client (for fetching MarketStack price history)

**Use: `httpx` 0.28.x**

```
httpx>=0.27.0
```

**Why httpx:** The auth service uses `async def` endpoints (FastAPI async). Using `requests` inside an async endpoint blocks the entire event loop. `httpx` has an `AsyncClient` that integrates cleanly with `asyncio` / FastAPI. It is a near-drop-in replacement for `requests` syntax. The MarketStack price history calls that feed technical indicator computation should be async to avoid blocking the Uvicorn event loop during the daily analysis job.

---

### Complete additions to `requirements.txt`

```
fastapi
uvicorn
robin_stocks
pandas>=2.0.0
numpy>=1.26.0
ta==0.11.0
vaderSentiment==3.3.2
APScheduler>=3.10.0,<4.0
httpx>=0.27.0
```

---

## Backend (.NET additions)

**Minimal additions needed.** The existing Semantic Kernel 1.79.0 + Gemini connector is already wired. The new work is extending `TradingAgentService` to accept a structured signal payload and prompt Gemini differently — no new NuGet packages required for that.

**One addition: Entity Framework migration for new tables**

No new NuGet package — EF Core 9.0.0 is already present. New tables needed:

- `SignalSnapshots` — stores computed ML signals per symbol per run (for display in approval dashboard)
- `TradeRecommendations` — stores Gemini's structured Buy/Hold/Sell output with reasoning, approval status

These are EF Core model additions + `dotnet ef migrations add` — no library change.

**No other .NET additions are needed.** The backend's role in this milestone is:
1. Expose a `POST /api/analysis/trigger` endpoint that calls the Python service
2. Store incoming signal results + Gemini reasoning in SQLite
3. Serve the approval dashboard data to Angular

All of this uses existing ASP.NET Core HttpClient, EF Core, and Semantic Kernel.

---

## Frontend (Angular additions)

**One targeted addition: TradingView Lightweight Charts**

```bash
npm install --save lightweight-charts
```

**Current version:** v5.x (actively maintained by TradingView, open source under Apache 2.0)

**Why Lightweight Charts over ngx-charts:** The approval dashboard will show price history with signal overlays (Bollinger Bands, moving averages). ngx-charts renders SVG — 1 DOM node per data point — which causes layout thrashing above 100 points and the library is not actively maintained. Lightweight Charts renders on HTML5 Canvas, is purpose-built for financial time-series, and handles 5,000+ data points without performance issues. For daily OHLCV data with indicator overlays, it is the correct tool.

**Angular 17 compatibility:** The Angular wrapper `ngx-lightweight-charts` documents version 17.x.x for Angular 17 compatibility. However, using the raw `lightweight-charts` npm package directly in a component is simpler: instantiate the chart in `ngAfterViewInit`, update data via `series.setData()`. This avoids a wrapper dependency.

**What to build with it:**
- Price chart with Bollinger Band overlay in the recommendation card
- Volume histogram below the price chart

**No other Angular additions needed.** The approval dashboard (pending recommendations, approve/reject) uses standard Angular components, `HttpClient`, and reactive forms — all already present. No new state management library (NgRx etc.) is warranted for this scope.

---

## What NOT to Add

### No FinBERT / HuggingFace Transformers
~400MB model in a Docker image on Render's free tier is a cold-start disaster. Gemini is already doing the deep NLP reasoning. VADER produces a good-enough numeric score for the signal vector.

### No Celery / Redis
Celery requires a message broker. APScheduler in-process is sufficient for a single daily job + manual trigger. Adding Redis would be a third deployed service with no other purpose.

### No scikit-learn or ML model training
The PROJECT.md explicitly scopes out training a custom ML model: "not enough data per user; use computed indicators instead." `ta` computes deterministic indicators from price data — no model fitting, no training data, no serialization of model weights.

### No pandas-ta
Maintenance-only status since 2024. `ta` 0.11.0 covers identical indicators with an actively maintained (if infrequent) release cadence and no C dependency.

### No APScheduler 4.x
Still in alpha as of November 2026. Breaking API changes (add_job → add_schedule, pytz → zoneinfo, complete data store redesign). Pin to `<4.0`.

### No NgRx / state management
The approval dashboard is a simple list of pending recommendations. Angular's built-in service + BehaviorSubject pattern handles this. NgRx is appropriate at much larger scale.

### No WebSockets / real-time streaming
Out of scope per PROJECT.md. Daily pre-market analysis batch is the model. Polling the recommendations endpoint from Angular is sufficient.

### No separate ML microservice
The temptation to split ML computation into its own service should be resisted. The auth service already has Robinhood access and is the right place for signal computation. A fourth deployed service on Render's free tier adds cold-start latency, inter-service auth complexity, and deployment overhead for no meaningful benefit at this scale.

---

## Integration Points with Existing Services

| New Capability | Implemented In | Calls | Called By |
|---------------|----------------|-------|-----------|
| Technical indicator computation | Python auth service (new `/signals/compute` endpoint) | MarketStack via httpx | .NET backend |
| News sentiment scoring | Python auth service (same endpoint) | TheNewsAPI via httpx | .NET backend |
| Volume anomaly detection | Python auth service (same endpoint) | Computed from price data | .NET backend |
| Daily schedule trigger | Python auth service (APScheduler lifespan) | Calls own compute function | Self (cron) |
| Manual "Analyze now" trigger | .NET backend (`POST /api/analysis/trigger`) | Calls Python `/signals/compute` | Angular frontend |
| Gemini structured reasoning | .NET backend (extend TradingAgentService) | Semantic Kernel → Gemini | .NET backend |
| Approval dashboard display | Angular (new RecommendationsComponent) | Calls .NET `/api/recommendations` | User |

---

## Sources

- [ta on PyPI](https://pypi.org/project/ta/) — version 0.11.0, November 2023
- [vaderSentiment on PyPI](https://pypi.org/project/vaderSentiment/) — version 3.3.2
- [pandas-ta maintenance status (Snyk)](https://security.snyk.io/package/pip/pandas-ta) — inactive classification
- [APScheduler 4.0 alpha status (GitHub)](https://github.com/agronholm/apscheduler/issues/465) — 4.0.0a6 latest pre-release
- [APScheduler migration guide](https://apscheduler.readthedocs.io/en/master/migration.html) — breaking changes documented
- [httpx 0.28.1 release (December 2024)](https://www.python-httpx.org/async/) — current stable
- [TradingView Lightweight Charts v5](https://tradingview.github.io/lightweight-charts/docs) — official docs
- [ngx-lightweight-charts Angular 17 compatibility](https://github.com/jamesbrobb/ngx-lightweight-charts) — version 17.x.x
- [Comparing TA-Lib to pandas-ta (Sling Academy)](https://www.slingacademy.com/article/comparing-ta-lib-to-pandas-ta-which-one-to-choose/) — installation tradeoffs
- [FastAPI + APScheduler integration pattern](https://encore.dev/articles/add-cron-jobs-to-fastapi) — lifespan hook approach
- [VADER vs transformers for financial news (2024 benchmark)](https://github.com/dragon28/PythonSentimentAnalysis) — domain match vs model size analysis
