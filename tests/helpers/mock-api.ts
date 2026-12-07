// Shared Playwright helper for backend-free UI tests (Phase 7, D-12/D-13/D-18).
// Not a spec file: never run directly. Specs import { seedAuth, mockApi, ... } from './helpers/mock-api'.
//
// Safety contract (threat T-07-01): a mocked test can never reach an order endpoint.
//  - every request to the production API host is aborted and recorded in state.unexpected
//  - approve / reject are fulfilled locally and counted
//  - every other non-GET that is not explicitly handled is aborted and recorded in state.unexpected
//  - specs assert state.unexpected is empty
import { Page, Route } from '@playwright/test';

export const API_HOST_GLOB = '**/localhost:5100/**';
export const PROD_API_GLOB = '**/stockr-sc3a.onrender.com/**';

export interface MockState {
  orderPosts: string[];
  rejectPosts: string[];
  analyzePosts: number;
  requests: string[];
  unexpected: string[];
}

export interface IndicatorDataFixture {
  rsi: number | null;
  macd: number | null;
  macd_histogram: number | null;
  macd_signal: number | null;
  bb_upper: number | null;
  bb_middle: number | null;
  bb_lower: number | null;
  ema_20: number | null;
  ema_50: number | null;
  sma_50: number | null;
  sma_200: number | null;
  volume_zscore: number | null;
  momentum_5d: number | null;
  momentum_20d: number | null;
  sentiment_score: number | null;
}

// Mirrors RecommendationResponse in frontend/src/app/core/recommendations/recommendations.service.ts.
export interface RecommendationFixture {
  id: number;
  symbol: string;
  action: string;
  strength: string;
  evidence: string;
  reasoning: string;
  riskLevel: string;
  compositeScore: number | null;
  generatedAt: string;
  expiresAt: string;
  indicatorData: IndicatorDataFixture | null;
}

export interface MockOptions {
  recs?: RecommendationFixture[] | (() => RecommendationFixture[]);
  recsStatus?: number;
  fixtures?: Record<string, unknown>;
  overrides?: Record<string, (route: Route) => Promise<void> | void>;
  approve?: (route: Route) => Promise<void> | void;
}

// ── Auth ──

/** authGuard only checks that a token is present; the value is a fake and never reaches a real API. */
export async function seedAuth(page: Page): Promise<void> {
  await page.addInitScript(() => {
    localStorage.setItem('stockr_token', 'test.jwt.token');
  });
}

// ── Recommendation fixtures ──

const NOW = Date.now();
const MINUTE = 60 * 1000;
const HOUR = 60 * MINUTE;

function fullIndicators(overrides: Partial<IndicatorDataFixture> = {}): IndicatorDataFixture {
  return {
    rsi: 61.2,
    macd: 1.42,
    macd_histogram: 0.38,
    macd_signal: 1.04,
    bb_upper: 142.8,
    bb_middle: 135.1,
    bb_lower: 127.4,
    ema_20: 134.6,
    ema_50: 130.2,
    sma_50: 129.8,
    sma_200: 118.5,
    volume_zscore: 1.8,
    momentum_5d: 3.4,
    momentum_20d: 8.7,
    sentiment_score: 0.42,
    ...overrides,
  };
}

export function makeRec(overrides: Partial<RecommendationFixture> = {}): RecommendationFixture {
  return {
    id: 1,
    symbol: 'NVDA',
    action: 'Buy',
    strength: 'Strong',
    evidence: 'RSI 61.2, MACD above signal, volume 1.8x average, positive news sentiment',
    reasoning:
      'Momentum just turned up and RSI sits at 61.2 with room to run. Volume is 1.8x the 20-day average and news sentiment is positive.',
    riskLevel: 'Low',
    compositeScore: 0.78,
    generatedAt: new Date(NOW - 25 * MINUTE).toISOString(),
    expiresAt: new Date(NOW + 3 * HOUR).toISOString(),
    indicatorData: fullIndicators(),
    ...overrides,
  };
}

export const THREE_RECS: RecommendationFixture[] = [
  makeRec(),
  makeRec({
    id: 2,
    symbol: 'TSLA',
    action: 'Sell',
    strength: 'Moderate',
    evidence: 'RSI 38.4, MACD below signal, volume 2.3x average, negative news sentiment',
    reasoning:
      'Momentum is fading and RSI sits at 38.4 after a failed breakout. Volume is 2.3x the 20-day average on heavy selling pressure.',
    riskLevel: 'High',
    compositeScore: -0.46,
    indicatorData: fullIndicators({
      rsi: 38.4,
      macd: -1.15,
      macd_histogram: -0.52,
      macd_signal: -0.63,
      volume_zscore: 2.3,
      momentum_5d: -4.1,
      momentum_20d: -9.2,
      sentiment_score: -0.35,
    }),
  }),
  makeRec({
    id: 3,
    symbol: 'AAPL',
    action: 'Hold',
    strength: 'Weak',
    evidence: 'RSI 49.8, MACD flat, volume 0.9x average, neutral news sentiment',
    reasoning:
      'Price is range bound and RSI sits at 49.8 near the middle of its band. Volume is 0.9x the 20-day average and news sentiment is neutral.',
    riskLevel: 'Medium',
    compositeScore: 0.05,
    indicatorData: fullIndicators({
      rsi: 49.8,
      macd: 0.02,
      macd_histogram: 0.01,
      macd_signal: 0.01,
      volume_zscore: -0.2,
      momentum_5d: 0.3,
      momentum_20d: 1.1,
      sentiment_score: 0.02,
    }),
  }),
];

export const ONE_REC: RecommendationFixture[] = [THREE_RECS[0]];

export const EXPIRED_REC: RecommendationFixture = makeRec({
  id: 9,
  symbol: 'MSFT',
  action: 'Buy',
  strength: 'Moderate',
  evidence: 'RSI 55.0, MACD above signal',
  reasoning:
    'Trend is steady and RSI sits at 55.0 above its midline. Volume is 1.1x the 20-day average and news sentiment is mildly positive.',
  riskLevel: 'Medium',
  compositeScore: 0.31,
  generatedAt: new Date(NOW - 4 * HOUR).toISOString(),
  expiresAt: new Date(NOW - 10 * MINUTE).toISOString(),
  indicatorData: null,
});

// ── Endpoint fixtures ──

const WATCHLIST = ['NVDA', 'AAPL', 'TSLA', 'MSFT'];

export function stockPrice(symbol: string, price: number) {
  return {
    symbol,
    currentPrice: price,
    openPrice: +(price * 0.99).toFixed(2),
    highPrice: +(price * 1.02).toFixed(2),
    lowPrice: +(price * 0.98).toFixed(2),
    previousClose: +(price * 0.985).toFixed(2),
    volume: 48_250_000,
    timestamp: Math.floor(NOW / 1000),
  };
}

const BASE_PRICES: Record<string, number> = { NVDA: 135.4, AAPL: 227.9, TSLA: 248.3, MSFT: 418.6 };

export function priceHistory(symbol: string, period = '1mo') {
  const base = BASE_PRICES[symbol] ?? 100;
  const day = 24 * 60 * 60;
  const start = Math.floor(NOW / 1000) - 30 * day;
  const prices = Array.from({ length: 30 }, (_, i) => {
    const wave = Math.sin(i / 4) * base * 0.02 + i * base * 0.001;
    const close = +(base + wave).toFixed(2);
    return {
      time: start + i * day,
      open: +(close * 0.995).toFixed(2),
      high: +(close * 1.01).toFixed(2),
      low: +(close * 0.99).toFixed(2),
      close,
      volume: 40_000_000 + i * 150_000,
    };
  });
  const lastTime = prices[prices.length - 1].time;
  const lastClose = prices[prices.length - 1].close;
  const prediction = Array.from({ length: 5 }, (_, i) => ({
    time: lastTime + (i + 1) * day,
    close: +(lastClose * (1 + 0.004 * (i + 1))).toFixed(2),
  }));
  return { symbol, period, prices, prediction };
}

function article(i: number, symbols: string[]) {
  const stamp = new Date(NOW - (i + 1) * 40 * MINUTE).toISOString();
  return {
    title: `Mock headline ${i + 1}: ${symbols[0] ?? 'Markets'} moves on fresh guidance`,
    summary: `Analysts weigh the latest update for ${symbols[0] ?? 'the market'}. Trading volume stayed above the recent average.`,
    source: ['Reuters', 'Bloomberg', 'CNBC', 'MarketWatch'][i % 4],
    timestamp: stamp,
    url: `https://example.com/news/article-${i + 1}`,
    scraped_at: stamp,
    relevant_symbols: symbols,
  };
}

function newsResponse() {
  const sets = [['NVDA'], ['AAPL'], ['TSLA'], ['MSFT'], ['NVDA', 'AAPL'], ['TSLA', 'MSFT']];
  const articles = sets.map((s, i) => article(i, s));
  return { status: 'ok', count: articles.length, articles };
}

export const DEFAULT_FIXTURES: Record<string, unknown> = {
  '/api/recommendations/market-summary': {
    summary:
      'Momentum is leaning bullish across the watchlist today. Two names show strong setups while one is flashing a sell signal.',
    generatedAt: new Date(NOW - 20 * MINUTE).toISOString(),
    bullishCount: 1,
    bearishCount: 1,
    holdCount: 1,
  },
  '/api/watchlist': WATCHLIST,
  '/api/stock/multiple': WATCHLIST.map((s) => stockPrice(s, BASE_PRICES[s])),
  '/api/news': newsResponse(),
  '/api/news/portfolio': newsResponse(),
  '/api/robinhood/portfolio': {
    totalValue: 48250.75,
    buyingPower: 5120.4,
    dayChange: 312.18,
    dayChangePercent: 0.65,
  },
  '/api/robinhood/positions': [
    {
      symbol: 'NVDA',
      quantity: 20,
      averageCost: 118.5,
      currentPrice: 135.4,
      totalValue: 2708,
      pnL: 338,
      pnLPercent: 14.26,
      dayChange: 24.6,
      dayChangePercent: 0.92,
    },
    {
      symbol: 'AAPL',
      quantity: 15,
      averageCost: 205.2,
      currentPrice: 227.9,
      totalValue: 3418.5,
      pnL: 340.5,
      pnLPercent: 11.06,
      dayChange: -18.3,
      dayChangePercent: -0.53,
    },
    {
      symbol: 'TSLA',
      quantity: 10,
      averageCost: 262.0,
      currentPrice: 248.3,
      totalValue: 2483,
      pnL: -137,
      pnLPercent: -5.23,
      dayChange: -41.2,
      dayChangePercent: -1.63,
    },
  ],
  '/api/robinhood/orders': [
    {
      id: 'ord-1001',
      symbol: 'NVDA',
      side: 'buy',
      quantity: 5,
      type: 'market',
      price: 134.8,
      status: 'filled',
      createdAt: new Date(NOW - 2 * 24 * HOUR).toISOString(),
    },
  ],
  '/api/robinhood/history': [
    { symbol: 'NVDA', side: 'buy', quantity: 5, price: 126.1, total: 630.5, date: new Date(NOW - 20 * 24 * HOUR).toISOString() },
    { symbol: 'AAPL', side: 'buy', quantity: 3, price: 210.4, total: 631.2, date: new Date(NOW - 12 * 24 * HOUR).toISOString() },
    { symbol: 'TSLA', side: 'sell', quantity: 4, price: 255.9, total: 1023.6, date: new Date(NOW - 5 * 24 * HOUR).toISOString() },
  ],
  '/api/robinhood/auth/status': { connected: true },
  '/api/dev/sync/status': { synced: true, syncedAt: new Date(NOW - 10 * MINUTE).toISOString(), positions: 3 },
  '/api/agent/suggestions': [
    {
      symbol: 'NVDA',
      action: 'Buy',
      reasoning: 'Momentum is building above the 50-day average. Volume confirms the move.',
      estimatedAmount: 500,
    },
    {
      symbol: 'TSLA',
      action: 'Sell',
      reasoning: 'The trend broke below support. Selling pressure is rising.',
      estimatedAmount: 400,
    },
  ],
  '/api/prices/batch': {
    results: Object.fromEntries(WATCHLIST.map((s) => [s, priceHistory(s)])),
  },
};

// ── Dispatcher ──

async function json(route: Route, body: unknown, status = 200): Promise<void> {
  await route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(body) });
}

export async function mockApi(page: Page, opts: MockOptions = {}): Promise<MockState> {
  const state: MockState = {
    orderPosts: [],
    rejectPosts: [],
    analyzePosts: 0,
    requests: [],
    unexpected: [],
  };

  const currentRecs = (): RecommendationFixture[] =>
    typeof opts.recs === 'function' ? opts.recs() : (opts.recs ?? []);

  // Production host: never reachable from a test, any method.
  await page.route(PROD_API_GLOB, async (route) => {
    const req = route.request();
    state.unexpected.push(`${req.method()} ${req.url()}`);
    await route.abort();
  });

  // One dispatcher for the local API host (avoids glob-ordering and query-string pitfalls).
  await page.route(API_HOST_GLOB, async (route) => {
    const req = route.request();
    const method = req.method();
    const pathname = new URL(req.url()).pathname;
    const key = `${method} ${pathname}`;

    // CORS preflight safety net (Playwright normally answers these itself).
    if (method === 'OPTIONS') {
      await route.fulfill({
        status: 204,
        headers: {
          'access-control-allow-origin': '*',
          'access-control-allow-headers': '*',
          'access-control-allow-methods': 'GET,POST,PUT,DELETE,OPTIONS',
        },
      });
      return;
    }

    state.requests.push(key);

    // (a) per-test overrides
    const override = opts.overrides?.[key];
    if (override) {
      await override(route);
      return;
    }

    // (b) recommendations list
    if (key === 'GET /api/recommendations') {
      if (opts.recsStatus !== undefined) {
        await json(route, { error: 'mock failure' }, opts.recsStatus);
        return;
      }
      await json(route, currentRecs());
      return;
    }

    // (c) analyze
    if (key === 'POST /api/recommendations/analyze') {
      state.analyzePosts += 1;
      await json(route, { count: currentRecs().length });
      return;
    }

    // (d) approve: the only path that models an order, fulfilled locally and counted
    if (method === 'POST' && /^\/api\/recommendations\/\d+\/approve$/.test(pathname)) {
      state.orderPosts.push(req.url());
      if (opts.approve) {
        await opts.approve(route);
        return;
      }
      await json(route, { orderId: 'ord-123' });
      return;
    }

    // (e) reject
    if (method === 'POST' && /^\/api\/recommendations\/\d+\/reject$/.test(pathname)) {
      state.rejectPosts.push(req.url());
      await route.fulfill({ status: 200, body: '' });
      return;
    }

    // (f) every other GET
    if (method === 'GET') {
      const exact = opts.fixtures?.[pathname] ?? DEFAULT_FIXTURES[pathname];
      if (exact !== undefined) {
        await json(route, exact);
        return;
      }
      if (pathname.startsWith('/api/stock/')) {
        const symbol = decodeURIComponent(pathname.split('/').pop() ?? 'NVDA').toUpperCase();
        await json(route, stockPrice(symbol, BASE_PRICES[symbol] ?? 100));
        return;
      }
      if (pathname.startsWith('/api/prices/')) {
        const segments = pathname.split('/');
        const symbol = (segments[3] ?? 'NVDA').toUpperCase();
        await json(route, priceHistory(symbol));
        return;
      }
      state.unexpected.push(key);
      await json(route, { error: 'unmocked GET' }, 404);
      return;
    }

    // (g) any other non-GET is unexpected and must never be fulfilled
    state.unexpected.push(key);
    await route.abort();
  });

  return state;
}
