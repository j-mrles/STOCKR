// Phase 7 plan 07-06: Home dashboard, the embedded Signal Deck, Latest news and the Configure Watchlist modal.
// Fully mocked, no backend needed. Run: PW_PORT=4206 npx playwright test tests/home.spec.ts
// Safety: approve and reject are fulfilled locally and counted; any unexpected request lands in state.unexpected.
import { test, expect, Page } from '@playwright/test';
import { seedAuth, mockApi, THREE_RECS, ONE_REC, EXPIRED_REC, MockOptions } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce', viewport: { width: 1440, height: 900 } });
// Playwright 1.62 does not always reach matchMedia through test.use, so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

async function openHome(page: Page, opts: MockOptions = {}) {
  await seedAuth(page);
  const state = await mockApi(page, opts);
  await page.goto('/home');
  await expect(page.getByRole('heading', { name: 'Dashboard', level: 1 })).toBeVisible();
  return state;
}

// ── Deck embed (tracer) ──

test('home shows the deck above the KPI row when signals are pending', async ({ page }) => {
  const state = await openHome(page, { recs: THREE_RECS });

  const deck = page.locator('app-signal-deck');
  await expect(deck).toBeVisible();
  await expect(deck.getByText('Signal 1 of 3')).toBeVisible();
  await expect(deck.getByRole('link', { name: 'Go to Approvals' })).toBeVisible();

  await expect(page.locator('.kpi-card').first()).toBeVisible();
  const deckFirst = await page.evaluate(() => {
    const d = document.querySelector('app-signal-deck');
    const k = document.querySelector('.kpi-card');
    return !!d && !!k && (d.compareDocumentPosition(k) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0;
  });
  expect(deckFirst).toBe(true);
  expect(state.unexpected).toEqual([]);
});

test('home without pending signals has no deck and the KPI row leads', async ({ page }) => {
  for (const recs of [[], [EXPIRED_REC]]) {
    await page.unrouteAll({ behavior: 'ignoreErrors' });
    const state = await openHome(page, { recs });
    await expect(page.locator('.kpi-card').first()).toBeVisible();
    await expect(page.locator('app-signal-deck')).toHaveCount(0);

    const leads = await page.evaluate(() => {
      const next = document.querySelector('.page-header')?.nextElementSibling;
      return !!next && next.classList.contains('account-grid') && !!next.querySelector('.kpi-card');
    });
    expect(leads).toBe(true);
    expect(state.unexpected).toEqual([]);
  }
});

test('home approve on the last pending card keeps Done visible', async ({ page }) => {
  const state = await openHome(page, { recs: ONE_REC });

  await expect(page.getByText('Signal 1 of 1')).toBeVisible();
  await page.locator('button:has-text("Approve")').first().click();
  await expect(page.getByText('You are about to place a market buy order for NVDA. Confirm?')).toBeVisible();
  expect(state.orderPosts).toHaveLength(0);

  await page.locator('button:has-text("Confirm")').click();
  await expect(page.getByText('ID: ord-123')).toBeVisible();
  expect(state.orderPosts).toHaveLength(1);

  await page.getByRole('button', { name: 'Finish' }).click();
  await expect(page.getByText('Done.')).toBeVisible();
  await page.waitForTimeout(1000);
  await expect(page.getByText('Done.')).toBeVisible();
  expect(state.orderPosts).toHaveLength(1);
  expect(state.unexpected).toEqual([]);
});

test('home Go to Approvals link navigates', async ({ page }) => {
  const state = await openHome(page, { recs: THREE_RECS });
  await page.getByRole('link', { name: 'Go to Approvals' }).click();
  await expect(page).toHaveURL(/\/approvals$/);
  expect(state.unexpected).toEqual([]);
});

test('home root keeps the dashboard selector', async ({ page }) => {
  const state = await openHome(page, { recs: [] });
  expect(await page.locator('.dashboard, .watchlist, [class*="dash"]').count()).toBeGreaterThanOrEqual(1);
  expect(state.unexpected).toEqual([]);
});

// ── Latest news ──

test('home latest news shows up to 3 cards linking safely', async ({ page }) => {
  const state = await openHome(page, { recs: [] });

  await expect(page.getByRole('heading', { name: 'Latest news' })).toBeVisible();
  const cards = page.locator('.news-card');
  await expect(cards).toHaveCount(3);
  for (let i = 0; i < 3; i++) {
    await expect(cards.nth(i)).toHaveAttribute('target', '_blank');
    await expect(cards.nth(i)).toHaveAttribute('rel', /noopener/);
    await expect(cards.nth(i)).toHaveAttribute('href', /^https:\/\/example\.com\/news\//);
  }

  await page.getByRole('link', { name: 'See all news' }).click();
  await expect(page).toHaveURL(/\/news$/);
  expect(state.unexpected).toEqual([]);
});

test('home hides latest news when the news call fails', async ({ page }) => {
  const state = await openHome(page, {
    recs: [],
    overrides: {
      'GET /api/news': (route) => route.fulfill({ status: 500, contentType: 'application/json', body: '{"error":"boom"}' }),
    },
  });
  await expect(page.locator('.kpi-card').first()).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Latest news' })).toHaveCount(0);
  await expect(page.locator('.news-card')).toHaveCount(0);
  expect(state.unexpected).toEqual([]);
});

// ── Configure Watchlist modal ──

test('home modal is an accessible dialog', async ({ page }) => {
  const state = await openHome(page, { recs: [] });
  const configure = page.getByRole('button', { name: 'Configure Watchlist' });

  await configure.click();
  const dialog = page.locator('[role="dialog"][aria-modal="true"]');
  await expect(dialog).toBeVisible();
  await expect(dialog).toHaveAttribute('aria-labelledby', 'wl-modal-title');
  await expect(page.locator('#wl-modal-title')).toHaveText('Configure Watchlist');
  await expect(page.locator('button[aria-label="Close"]')).toBeFocused();
  const box = await page.locator('button[aria-label="Close"]').boundingBox();
  expect(box!.width).toBeGreaterThanOrEqual(44);
  expect(box!.height).toBeGreaterThanOrEqual(44);

  await page.keyboard.press('Escape');
  await expect(dialog).toHaveCount(0);
  await expect(configure).toBeFocused();
  expect(state.unexpected).toEqual([]);
});

test('home modal search shows no-match status', async ({ page }) => {
  const state = await openHome(page, { recs: [] });
  await page.getByRole('button', { name: 'Configure Watchlist' }).click();

  // "ZZ99" is not a valid ticker shape, so no custom-ticker hit is offered and the list is empty.
  await page.getByPlaceholder('Search by ticker or company name...').fill('ZZ99');
  await expect(page.getByRole('status').filter({ hasText: 'No stocks match “ZZ99”.' })).toBeVisible();

  await page.getByPlaceholder('Search by ticker or company name...').fill('apple');
  await expect(page.getByRole('status')).toHaveCount(0);
  await expect(page.locator('.search-hit', { hasText: 'AAPL' })).toBeVisible();
  expect(state.unexpected).toEqual([]);
});

test('home empty watchlist line', async ({ page }) => {
  const state = await openHome(page, { recs: [], fixtures: { '/api/watchlist': [] } });
  await expect(page.getByText('Your watchlist is empty. Use Configure Watchlist to add stocks.')).toBeVisible();
  await expect(page.getByText('0 stocks')).toBeVisible();
  expect(state.unexpected).toEqual([]);
});
