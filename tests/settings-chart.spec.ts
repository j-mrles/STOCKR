// Phase 7 plan 07-10: Settings (Robinhood card) and the shared stock chart. Fully mocked, no backend needed.
// Run: PW_PORT=4210 npx playwright test tests/settings-chart.spec.ts
// Safety: the Robinhood sign-in POST is fulfilled through the mock override helper with fake credentials;
// any other non-GET, production-host or unmocked request lands in state.unexpected and is asserted empty.
// Disconnect is never clicked.
import { test, expect, Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { seedAuth, mockApi, MockOptions, MockState, THREE_RECS, DEFAULT_FIXTURES, stockPrice, priceHistory } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce', viewport: { width: 1440, height: 900 } });
// Playwright does not always reach matchMedia through test.use, so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

async function openPage(page: Page, route: string, opts: MockOptions = {}) {
  await seedAuth(page);
  const state = await mockApi(page, opts);
  await page.goto(route);
  return state;
}

// ── Settings (tracer) ──

test('settings connected shows the Connected chip and Disconnect', async ({ page }) => {
  const state = await openPage(page, '/settings');

  await expect(page.locator('h1')).toHaveText('Settings');
  const chip = page.locator('.settings-card').first().locator('.status-badge');
  await expect(chip).toHaveText('Connected');
  await expect(chip).toHaveClass(/chip--gain/);
  await expect(page.getByRole('button', { name: 'Disconnect' })).toBeVisible();
  // The Robinhood card is a 640px column.
  const box = await page.locator('.settings-card').first().boundingBox();
  expect(Math.round(box!.width)).toBe(640);

  expect(state.unexpected).toEqual([]);
});

test('settings sign-in error shows the recovery line', async ({ page }) => {
  const state = await openPage(page, '/settings', {
    fixtures: { '/api/robinhood/auth/status': { connected: false } },
    overrides: {
      // The component reads `result.message` from a success:false response (HTTP 200); a 4xx would show the
      // generic connection error instead.
      'POST /api/robinhood/auth/login': async (route) => {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({ success: false, challengeType: null, mfaType: null, message: 'Invalid credentials' }),
        });
      },
    },
  });

  await expect(page.locator('.settings-card').first().locator('.status-badge')).toHaveText('Not Connected');
  await page.getByRole('button', { name: 'Connect Robinhood' }).click();
  await page.getByLabel('Robinhood Username or Email').fill('fake.user@example.com');
  await page.getByLabel('Password').fill('not-a-real-password');
  await page.getByRole('button', { name: 'Sign In' }).click();

  const alert = page.getByRole('alert');
  await expect(alert).toContainText('Invalid credentials');
  await expect(alert).toContainText('Check your Robinhood username and password, then tap Sign In again.');
  await expect(page.getByRole('button', { name: 'Cancel Robinhood sign-in' })).toBeVisible();

  expect(state.requests).toContain('POST /api/robinhood/auth/login');
  expect(state.unexpected).toEqual([]);
});

// ── Stock chart (on /home) ──

test('chart sizes and themes @1440 and @390', async ({ page }) => {
  const state = await openPage(page, '/home');

  const container = page.locator('app-stock-chart .chart-container');
  await expect(container.locator('canvas').first()).toBeAttached();
  await expect(page.locator('app-stock-chart .chart-overlay')).toHaveCount(0);

  // 1440x900: 360px tall
  await expect.poll(async () => Math.round((await container.boundingBox())!.height)).toBe(360);

  // The chart sits on a cream card; the canvas is painted from the --card token read at init.
  const cssCard = await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--card').trim());
  expect(cssCard).not.toBe('');
  const wrapperBg = await page.locator('app-stock-chart .chart-card').evaluate((el) => getComputedStyle(el).backgroundColor);
  expect(wrapperBg).toBe('rgb(255, 248, 236)');
  const pixel = await container.locator('canvas').first().evaluate((c: HTMLCanvasElement) => {
    const ctx = c.getContext('2d');
    return ctx ? Array.from(ctx.getImageData(2, 2, 1, 1).data) : null;
  });
  expect(pixel).not.toBeNull();
  expect(pixel!.slice(0, 3)).toEqual([255, 248, 236]);

  // 390x844: 280px tall, and the chart follows its container width without overflow
  await page.setViewportSize({ width: 390, height: 844 });
  await expect.poll(async () => Math.round((await container.boundingBox())!.height)).toBe(280);
  await expect
    .poll(async () => {
      const w = (await container.boundingBox())!.width;
      const cw = (await container.locator('canvas').first().boundingBox())!.width;
      return cw <= w + 1;
    })
    .toBe(true);
  expect(await page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth)).toBe(false);

  expect(state.unexpected).toEqual([]);
});

test('chart period tabs expose selection', async ({ page }) => {
  const state = await openPage(page, '/home');

  const tabs = page.locator('.period-tabs [role="tab"]');
  await expect(tabs).toHaveCount(5);
  await expect(page.locator('.period-tabs [role="tab"][aria-selected="true"]')).toHaveCount(1);
  await expect(page.locator('.period-tabs [role="tab"][aria-selected="true"]')).toHaveText('1M');

  await tabs.filter({ hasText: '1Y' }).click();
  await expect(page.locator('.period-tabs [role="tab"][aria-selected="true"]')).toHaveText('1Y');
  await expect(page.locator('.period-tabs [role="tab"][aria-selected="true"]')).toHaveCount(1);

  expect(state.unexpected).toEqual([]);
});

// ── Chart series integrity (G-07-4) ──
// The probe attributes are synced from chart.panes()[*].getSeries(), so a duplicate series the chart still holds is visible here.

const delay = (ms: number) => new Promise<void>((resolve) => setTimeout(resolve, ms));

function batchRequests(state: MockState): number {
  return state.requests.filter((r) => r === 'GET /api/prices/batch').length;
}

async function readSeries(page: Page): Promise<{ count: number; perSymbol: Record<string, number> }> {
  const container = page.locator('app-stock-chart .chart-container');
  const count = Number((await container.getAttribute('data-series-count')) ?? '0');
  const titles = ((await container.getAttribute('data-series-titles')) ?? '').split(',').filter((t) => t.length > 0);
  const perSymbol: Record<string, number> = {};
  for (const t of titles) perSymbol[t] = (perSymbol[t] ?? 0) + 1;
  return { count, perSymbol };
}

test('chart keeps one series set when loads overlap (G-07-4)', async ({ page }) => {
  let served = 0;
  const state = await openPage(page, '/home', {
    overrides: {
      'GET /api/recommendations': async (route) => {
        await delay(300);
        try {
          await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(THREE_RECS) });
        } catch { /* page already moved on */ }
      },
      'GET /api/prices/batch': async (route) => {
        await delay(800);
        try {
          await route.fulfill({
            status: 200,
            contentType: 'application/json',
            body: JSON.stringify(DEFAULT_FIXTURES['/api/prices/batch']),
          });
        } catch { /* an aborted (cancelled) request cannot be fulfilled; expected after the fix */ }
        finally { served += 1; }
      },
    },
  });

  await expect.poll(() => served === batchRequests(state) && batchRequests(state) >= 2, { timeout: 15000 }).toBe(true);
  expect(batchRequests(state)).toBeGreaterThanOrEqual(2);
  await expect(page.locator('app-stock-chart .chart-overlay')).toHaveCount(0);
  await expect
    .poll(() => readSeries(page))
    .toEqual({ count: 8, perSymbol: { AAPL: 1, MSFT: 1, NVDA: 1, TSLA: 1 } });
  expect(state.unexpected).toEqual([]);
});

const ONE_EACH = { count: 8, perSymbol: { AAPL: 1, MSFT: 1, NVDA: 1, TSLA: 1 } };

const delayedRecs: NonNullable<MockOptions['overrides']> = {
  'GET /api/recommendations': async (route) => {
    await delay(300);
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(THREE_RECS) });
  },
};

/** Waits for the quotes and recommendations responses, then the overlay to go, then lets any stray reload show up. */
async function settle(page: Page, responses: Promise<unknown>[]) {
  await Promise.all(responses);
  await expect(page.locator('app-stock-chart .chart-overlay')).toHaveCount(0);
  await page.waitForTimeout(500);
}

test('chart loads once when inputs do not change (G-07-4)', async ({ page }) => {
  const quotes = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/stock/multiple');
  const recs = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/recommendations');
  const state = await openPage(page, '/home');
  await settle(page, [quotes, recs]);

  // Same trendSnapshots.set path the 15s quote refresh uses: a fresh equal array must not reload.
  expect(batchRequests(state)).toBe(1);
  expect(await readSeries(page)).toEqual(ONE_EACH);
  expect(state.unexpected).toEqual([]);
});

test('chart reloads on score and period changes only (G-07-4)', async ({ page }) => {
  const quotes = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/stock/multiple');
  const recs = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/recommendations');
  const state = await openPage(page, '/home', { overrides: delayedRecs });
  await settle(page, [quotes, recs]);

  // One load without scores, one with.
  expect(batchRequests(state)).toBe(2);
  expect(await readSeries(page)).toEqual(ONE_EACH);

  const periodRequest = page.waitForRequest(
    (r) => new URL(r.url()).pathname === '/api/prices/batch' && r.url().includes('period=1y'),
  );
  await page.locator('.period-tabs [role="tab"]').filter({ hasText: '1Y' }).click();
  const req = await periodRequest;
  await expect.poll(() => batchRequests(state)).toBe(3);
  expect(req.url()).toContain('period=1y');
  await expect(page.locator('app-stock-chart .chart-overlay')).toHaveCount(0);
  await expect.poll(() => readSeries(page)).toEqual(ONE_EACH);
  expect(batchRequests(state)).toBe(3);
  expect(state.unexpected).toEqual([]);
});

const EIGHT = ['NVDA', 'AAPL', 'TSLA', 'MSFT', 'AMZN', 'GOOGL', 'META', 'AMD'];

for (const [width, height] of [[1440, 900], [390, 844]] as const) {
  test(`chart with 8 symbols shows each series once (G-07-4) @${width}`, async ({ page }) => {
    await page.setViewportSize({ width, height });
    const quotes = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/stock/multiple');
    const recs = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/recommendations');
    const state = await openPage(page, '/home', {
      recs: THREE_RECS,
      fixtures: {
        '/api/watchlist': EIGHT,
        '/api/stock/multiple': EIGHT.map((s, i) => stockPrice(s, 100 + i * 10)),
        '/api/prices/batch': { results: Object.fromEntries(EIGHT.map((s) => [s, priceHistory(s)])) },
      },
    });
    await settle(page, [quotes, recs]);

    const series = await readSeries(page);
    expect(Object.keys(series.perSymbol).sort()).toEqual([...EIGHT].sort());
    for (const s of EIGHT) expect(series.perSymbol[s]).toBe(1);
    expect(series.count).toBe(16);
    expect(batchRequests(state)).toBeLessThanOrEqual(2);
    expect(state.unexpected).toEqual([]);
  });
}

// ── Chart empty input and failed-load retry (WR-01, WR-02; plan 07-16) ──

const ONE_NVDA = {
  '/api/watchlist': ['NVDA'],
  '/api/stock/multiple': [stockPrice('NVDA', 135.4)],
  '/api/prices/batch': { results: { NVDA: priceHistory('NVDA') } },
};

const DELETE_NVDA: NonNullable<MockOptions['overrides']> = {
  'DELETE /api/watchlist/NVDA': async (route) => {
    await route.fulfill({ status: 200, body: '' });
  },
};

/** Real UI path: Configure Watchlist modal, Remove, wait for the list to empty, close with Escape. */
async function removeLastSymbol(page: Page, symbol: string) {
  await page.getByRole('button', { name: 'Configure Watchlist' }).click();
  await page.getByRole('button', { name: `Remove ${symbol} from watchlist` }).click();
  await expect(page.locator('.wl-item')).toHaveCount(0);
  await page.keyboard.press('Escape');
  await expect(page.locator('[role="dialog"][aria-modal="true"]')).toHaveCount(0);
}

test('chart clears the spinner when the last symbol is removed mid-load (WR-01)', async ({ page }) => {
  let releaseBatch!: () => void;
  const gate = new Promise<void>((resolve) => { releaseBatch = resolve; });
  const overrides: NonNullable<MockOptions['overrides']> = {
    ...DELETE_NVDA,
    'GET /api/prices/batch': async (route) => {
      await gate;
      try {
        await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(ONE_NVDA['/api/prices/batch']) });
      } catch { /* the removal cancels the request; fulfilling an aborted request throws */ }
    },
  };
  const batchReq = page.waitForRequest((r) => new URL(r.url()).pathname === '/api/prices/batch');
  const state = await openPage(page, '/home', { fixtures: ONE_NVDA, overrides });
  try {
    await batchReq;
    const overlay = page.locator('app-stock-chart .chart-overlay');
    const empty = page.locator('app-stock-chart .chart-empty');
    await expect(overlay).toHaveCount(1);

    await removeLastSymbol(page, 'NVDA');
    expect(state.requests).toContain('DELETE /api/watchlist/NVDA');

    await expect(overlay).toHaveCount(0);
    await expect(empty).toBeVisible();
    await expect(empty).toHaveText('Add stocks to your watchlist to see the chart');
    expect(await readSeries(page)).toEqual({ count: 0, perSymbol: {} });

    const tab1y = page.locator('.period-tabs [role="tab"]').filter({ hasText: '1Y' });
    await tab1y.click();
    await expect(tab1y).toHaveAttribute('aria-selected', 'true');
    await expect(overlay).toHaveCount(0);
    await expect(empty).toBeVisible();
    await page.waitForTimeout(300);
    expect(batchRequests(state)).toBe(1);
  } finally {
    releaseBatch();
  }
  expect(state.unexpected).toEqual([]);
});

test('chart drops stale series when the last symbol is removed (WR-01)', async ({ page }) => {
  const quotes = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/stock/multiple');
  const recs = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/recommendations');
  const state = await openPage(page, '/home', { fixtures: ONE_NVDA, overrides: DELETE_NVDA });
  await settle(page, [quotes, recs]);
  expect(await readSeries(page)).toEqual({ count: 2, perSymbol: { NVDA: 1 } });

  await removeLastSymbol(page, 'NVDA');
  await expect.poll(() => readSeries(page)).toEqual({ count: 0, perSymbol: {} });
  await expect(page.locator('app-stock-chart .chart-empty')).toBeVisible();
  await expect(page.locator('app-stock-chart .chart-overlay')).toHaveCount(0);
  expect(batchRequests(state)).toBe(1);
  expect(state.unexpected).toEqual([]);
});

test('chart retries a failed load when equal input re-emits (WR-02)', async ({ page }) => {
  let batchCalls = 0;
  let release!: () => void;
  const gate = new Promise<void>((resolve) => { release = resolve; });
  const overrides: NonNullable<MockOptions['overrides']> = {
    'GET /api/prices/batch': async (route) => {
      batchCalls += 1;
      if (batchCalls === 1) {
        await route.fulfill({ status: 500, contentType: 'application/json', body: JSON.stringify({ error: 'mock failure' }) });
        return;
      }
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(DEFAULT_FIXTURES['/api/prices/batch']),
      });
    },
    'GET /api/stock/multiple': async (route) => {
      await gate;
      try {
        await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(DEFAULT_FIXTURES['/api/stock/multiple']) });
      } catch { /* page already moved on */ }
    },
    'GET /api/recommendations': async (route) => {
      await gate;
      try {
        await route.fulfill({ status: 200, contentType: 'application/json', body: '[]' });
      } catch { /* page already moved on */ }
    },
  };
  const failed = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/prices/batch' && r.status() === 500);
  const state = await openPage(page, '/home', { overrides });
  try {
    await failed;
    await expect(page.locator('app-stock-chart .chart-overlay')).toHaveCount(0);
    expect(await readSeries(page)).toEqual({ count: 0, perSymbol: {} });
    expect(batchRequests(state)).toBe(1);

    release();
    await expect.poll(() => batchRequests(state)).toBe(2);
    await expect(page.locator('app-stock-chart .chart-overlay')).toHaveCount(0);
    await expect.poll(() => readSeries(page)).toEqual(ONE_EACH);
    await page.waitForTimeout(500);
    expect(batchRequests(state)).toBe(2);
  } finally {
    release();
  }
  expect(state.unexpected).toEqual([]);
});

// ── Chart legend on phone (G-07-UI-3; plan 07-18) ──
// Below 768 the legend is one horizontally scrolling row of full-size chips. The 999.1 chart items (right-scale
// label clipping, TradingView logo overlap) are out of scope here.

function eightFixtures() {
  return {
    '/api/watchlist': EIGHT,
    '/api/stock/multiple': EIGHT.map((s, i) => stockPrice(s, 100 + i * 10)),
    '/api/prices/batch': { results: Object.fromEntries(EIGHT.map((s) => [s, priceHistory(s)])) },
  };
}

/** `#1D4ED8` -> `rgb(29, 78, 216)`, the format getComputedStyle returns. */
function hexToRgb(hex: string): string {
  const n = parseInt(hex.replace('#', ''), 16);
  return `rgb(${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255})`;
}

/** Symbol -> hex, from the chart's own series options (data-series-colors). Empty when the attribute is absent. */
async function readColors(page: Page): Promise<Record<string, string>> {
  const raw = (await page.locator('app-stock-chart .chart-container').getAttribute('data-series-colors')) ?? '';
  const out: Record<string, string> = {};
  for (const pair of raw.split(',').filter((p) => p.length > 0)) {
    const i = pair.indexOf(':');
    out[pair.slice(0, i)] = pair.slice(i + 1);
  }
  return out;
}

/** Symbol -> computed background of its chip dot. */
async function chipColors(page: Page): Promise<Record<string, string>> {
  return page.locator('app-stock-chart .toggle-chip').evaluateAll((chips) =>
    Object.fromEntries(
      chips.map((c) => [(c.textContent ?? '').trim(), getComputedStyle(c.querySelector('.chip-dot')!).backgroundColor]),
    ),
  );
}

async function legendGeometry(page: Page) {
  return page.evaluate(() => {
    const legend = document.querySelector('app-stock-chart .stock-toggles') as HTMLElement;
    const toolbar = document.querySelector('app-stock-chart .chart-toolbar') as HTMLElement;
    const plot = document.querySelector('app-stock-chart .chart-container') as HTMLElement;
    const card = document.querySelector('app-stock-chart .chart-card') as HTMLElement;
    const cs = getComputedStyle(legend);
    const chips = Array.from(legend.querySelectorAll('.toggle-chip')).map((c) => c.getBoundingClientRect());
    return {
      flexWrap: cs.flexWrap,
      overflowX: cs.overflowX,
      scrollWidth: legend.scrollWidth,
      clientWidth: legend.clientWidth,
      chipTops: chips.map((r) => Math.round(r.top)),
      chipMinW: Math.min(...chips.map((r) => r.width)),
      chipMinH: Math.min(...chips.map((r) => r.height)),
      legendHeight: Math.round(legend.getBoundingClientRect().height),
      toolbarToPlot: Math.round(plot.getBoundingClientRect().top - toolbar.getBoundingClientRect().bottom),
      cardHeight: Math.round(card.getBoundingClientRect().height),
      plotHeight: Math.round(plot.getBoundingClientRect().height),
      pageOverflow: document.documentElement.scrollWidth > document.documentElement.clientWidth,
    };
  });
}

async function openEight(page: Page, width: number, height: number) {
  await page.setViewportSize({ width, height });
  const quotes = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/stock/multiple');
  const recs = page.waitForResponse((r) => new URL(r.url()).pathname === '/api/recommendations');
  const state = await openPage(page, '/home', { recs: THREE_RECS, fixtures: eightFixtures() });
  await settle(page, [quotes, recs]);
  return state;
}

test('chart legend is one scrollable row on phone (G-07-UI-3) @390', async ({ page }) => {
  const state = await openEight(page, 390, 844);

  const geo = await legendGeometry(page);
  console.log('G-07-UI-3 @390 geometry', JSON.stringify(geo));
  expect(geo.flexWrap).toBe('nowrap');
  expect(geo.overflowX).toBe('auto');
  expect(geo.scrollWidth).toBeGreaterThan(geo.clientWidth);
  expect(Math.max(...geo.chipTops) - Math.min(...geo.chipTops)).toBeLessThanOrEqual(1);
  expect(geo.chipMinW).toBeGreaterThanOrEqual(44);
  expect(geo.chipMinH).toBeGreaterThanOrEqual(44);
  expect(geo.legendHeight).toBeLessThanOrEqual(68);
  expect(geo.toolbarToPlot).toBeLessThanOrEqual(84);
  await expect.poll(async () => (await legendGeometry(page)).plotHeight).toBe(280);
  expect(geo.pageOverflow).toBe(false);

  // Group name and toggle semantics.
  const legend = page.getByRole('group', { name: 'Chart symbols' });
  await expect(legend).toHaveCount(1);
  await expect(legend.locator('button[aria-pressed]')).toHaveCount(8);

  // Chip color == the color of the line the chart drew.
  await expect.poll(async () => Object.keys(await readColors(page)).length).toBe(8);
  const lines = await readColors(page);
  expect(Object.keys(lines).sort()).toEqual([...EIGHT].sort());
  const dots = await chipColors(page);
  for (const s of EIGHT) expect(dots[s], `chip dot for ${s}`).toBe(hexToRgb(lines[s]));

  // Keyboard: focusing the last (off-screen) chip scrolls it fully into the legend; Space toggles it.
  const last = legend.locator('button.toggle-chip').last();
  await last.focus();
  await expect(last).toBeFocused();
  await expect
    .poll(async () => {
      const lb = (await legend.boundingBox())!;
      const cb = (await last.boundingBox())!;
      return cb.x >= lb.x - 1 && cb.x + cb.width <= lb.x + lb.width + 1 && cb.y >= lb.y - 1 && cb.y + cb.height <= lb.y + lb.height + 1;
    })
    .toBe(true);
  await page.keyboard.press('Space');
  await expect(last).toHaveAttribute('aria-pressed', 'false');
  await expect(last).toHaveClass(/\boff\b/);
  await page.keyboard.press('Space');
  await expect(last).toHaveAttribute('aria-pressed', 'true');
  await expect(last).not.toHaveClass(/\boff\b/);

  // axe: no serious or critical violation with 8 symbols at 390 (same scan as a11y.spec.ts).
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
  const blocking = results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
  expect(blocking.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`)).toEqual([]);

  expect(state.unexpected).toEqual([]);
});

test('chart legend still wraps on desktop (G-07-UI-3) @1440', async ({ page }) => {
  const state = await openEight(page, 1440, 900);

  const geo = await legendGeometry(page);
  console.log('G-07-UI-3 @1440 geometry', JSON.stringify(geo));
  expect(geo.flexWrap).toBe('wrap');
  expect(geo.overflowX).toBe('visible');
  expect(geo.chipMinW).toBeGreaterThanOrEqual(44);
  expect(geo.chipMinH).toBeGreaterThanOrEqual(44);
  await expect.poll(async () => (await legendGeometry(page)).plotHeight).toBe(360);
  expect(geo.pageOverflow).toBe(false);

  await expect.poll(async () => Object.keys(await readColors(page)).length).toBe(8);
  const lines = await readColors(page);
  expect(Object.keys(lines).sort()).toEqual([...EIGHT].sort());
  const dots = await chipColors(page);
  for (const s of EIGHT) expect(dots[s], `chip dot for ${s}`).toBe(hexToRgb(lines[s]));

  expect(state.unexpected).toEqual([]);
});
