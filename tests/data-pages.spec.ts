// Phase 7 plan 07-08: Portfolio and Analytics (data pages). Fully mocked, no backend needed.
// Run: PW_PORT=4208 npx playwright test tests/data-pages.spec.ts
// Safety: any unexpected request (non-GET, production host, unmocked GET) lands in state.unexpected.
import { test, expect, Page } from '@playwright/test';
import { seedAuth, mockApi, MockOptions } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce', viewport: { width: 1440, height: 900 } });
// Playwright 1.62 does not always reach matchMedia through test.use, so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

const ACTIVE_ORDERS = [
  { id: 'ord-2001', symbol: 'NVDA', side: 'buy', quantity: 2, type: 'market', price: 135.4, status: 'queued', createdAt: new Date().toISOString() },
  { id: 'ord-2002', symbol: 'TSLA', side: 'sell', quantity: 1, type: 'limit', price: 250, status: 'partially_filled', createdAt: new Date().toISOString() },
];

async function openPage(page: Page, route: string, opts: MockOptions = {}) {
  await seedAuth(page);
  const state = await mockApi(page, opts);
  await page.goto(route);
  return state;
}

async function firstHoldingSymbol(page: Page): Promise<string> {
  const text = await page.locator('.holdings-table .tbl-row').first().locator('.col-symbol').innerText();
  return text.trim();
}

// ── Portfolio (tracer) ──

test('data portfolio renders holdings', async ({ page }) => {
  const state = await openPage(page, '/portfolio', { fixtures: { '/api/robinhood/orders': ACTIVE_ORDERS } });

  await expect(page.getByRole('heading', { name: 'Portfolio', level: 1 })).toBeVisible();
  await expect(page.locator('h2:has-text("Holdings")')).toBeVisible();
  await expect(page.locator('.account-summary')).toBeVisible();
  await expect(page.locator('.account-summary .kpi-card')).toHaveCount(3);
  await expect(page.locator('.account-summary')).toContainText('+$312.18');
  await expect(page.locator('.holdings-table .tbl-row')).toHaveCount(3);

  // Active orders: solid side chips and neutral status chips
  await expect(page.locator('h2:has-text("Active Orders")')).toBeVisible();
  await expect(page.locator('.orders-table .tbl-row')).toHaveCount(2);
  await expect(page.locator('.orders-table .chip--solid-buy')).toHaveText('BUY');
  await expect(page.locator('.orders-table .chip--solid-sell')).toHaveText('SELL');
  await expect(page.locator('.orders-table .chip--neutral').first()).toBeVisible();

  expect(state.unexpected).toEqual([]);
});

test('data portfolio header sorts by keyboard', async ({ page }) => {
  const state = await openPage(page, '/portfolio');
  await expect(page.locator('.holdings-table .tbl-row')).toHaveCount(3);

  // Default order is totalValue descending: AAPL (3418.5) first
  expect(await firstHoldingSymbol(page)).toBe('AAPL');

  // Symbol sorting is a no-op in the existing sortedPositions() (string subtraction gives NaN, deferred).
  // The Shares column is numeric, so it proves the keyboard path changes the order.
  const header = page.locator('.holdings-table .tbl-head .sort', { hasText: 'Shares' });
  await expect(header).toHaveAttribute('role', 'button');
  await expect(header).not.toHaveAttribute('aria-sort', /.*/);
  await header.focus();
  await expect(header).toBeFocused();

  // Enter sorts shares descending (a new field starts desc): NVDA (20) first
  await page.keyboard.press('Enter');
  expect(await firstHoldingSymbol(page)).toBe('NVDA');
  await expect(header.locator('.sr-only')).toHaveText(/sorted descending/);

  // Space toggles to ascending without scrolling the page: TSLA (10) first
  const scrollBefore = await page.evaluate(() => window.scrollY);
  await page.keyboard.press('Space');
  expect(await firstHoldingSymbol(page)).toBe('TSLA');
  await expect(header.locator('.sr-only')).toHaveText(/sorted ascending/);
  expect(await page.evaluate(() => window.scrollY)).toBe(scrollBefore);

  // Only the sorted header carries the sort text
  await expect(page.locator('.holdings-table .tbl-head .sr-only')).toHaveCount(1);
  expect(state.unexpected).toEqual([]);
});

test('data portfolio empty state', async ({ page }) => {
  const state = await openPage(page, '/portfolio', { fixtures: { '/api/robinhood/positions': [] } });

  const empty = page.locator('.empty-state');
  await expect(empty).toBeVisible();
  const lines = (await empty.locator('p').allInnerTexts()).map((t) => t.trim());
  expect(lines).toEqual(['No positions found.', 'Approve a trade to open your first position.']);

  await empty.getByRole('link', { name: 'Go to Approvals' }).click();
  await expect(page).toHaveURL(/\/approvals$/);
  expect(state.unexpected).toEqual([]);
});

test('data portfolio error state', async ({ page }) => {
  const fail = (route: import('@playwright/test').Route) =>
    route.fulfill({ status: 500, contentType: 'application/json', body: JSON.stringify({ error: 'mock failure' }) });
  const state = await openPage(page, '/portfolio', {
    overrides: { 'GET /api/robinhood/positions': fail, 'GET /api/robinhood/portfolio': fail },
  });

  const alert = page.locator('.error-state[role="alert"]');
  await expect(alert).toBeVisible();
  await expect(alert).toContainText('Failed');
  await expect(alert).toContainText('Check your connection and reload the page.');
  await expect(alert).toContainText('reconnect Robinhood in Settings.');
  expect(state.unexpected).toEqual([]);
});

// ── Analytics ──

test('data analytics renders allocation and trades', async ({ page }) => {
  const state = await openPage(page, '/analytics');

  await expect(page.getByRole('heading', { name: 'Analytics', level: 1 })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Portfolio Allocation' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Trade History' })).toBeVisible();
  await expect(page.locator('.alloc-row')).toHaveCount(3);

  const rows = page.locator('.trades-table .tbl-row');
  await expect(rows).toHaveCount(3);
  for (let i = 0; i < 3; i++) {
    await expect(rows.nth(i).locator('.chip--action')).toHaveText(/^(BUY|SELL)$/);
  }
  await expect(page.locator('.trades-table .chip--solid-buy')).toHaveCount(2);
  await expect(page.locator('.trades-table .chip--solid-sell')).toHaveCount(1);
  expect(state.unexpected).toEqual([]);
});

test('data analytics empty state', async ({ page }) => {
  const state = await openPage(page, '/analytics', { fixtures: { '/api/robinhood/history': [] } });

  const empty = page.locator('.empty-state');
  await expect(empty).toBeVisible();
  const lines = (await empty.locator('p').allInnerTexts()).map((t) => t.trim());
  expect(lines).toEqual(['No trade history found.', 'Approve a recommendation to place your first trade.']);

  await empty.getByRole('link', { name: 'Go to Approvals' }).click();
  await expect(page).toHaveURL(/\/approvals$/);
  expect(state.unexpected).toEqual([]);
});

test('data tables scroll inside their region @390', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const state = await mockedOpen(page);

  for (const route of ['/portfolio', '/analytics']) {
    await page.goto(route);
    const regions = page.locator('.table-card[role="region"]');
    await expect(regions.first()).toBeVisible();
    const count = await regions.count();
    expect(count).toBeGreaterThan(0);
    for (let i = 0; i < count; i++) {
      const m = await regions.nth(i).evaluate((el) => ({ sw: el.scrollWidth, cw: el.clientWidth, tab: el.getAttribute('tabindex') }));
      expect(m.sw).toBeGreaterThan(m.cw);
      expect(m.tab).toBe('0');
    }
    const pageOverflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    expect(pageOverflow).toBeLessThanOrEqual(0);
  }
  expect(state.unexpected).toEqual([]);
});

async function mockedOpen(page: Page) {
  await seedAuth(page);
  return mockApi(page, { fixtures: { '/api/robinhood/orders': ACTIVE_ORDERS } });
}
