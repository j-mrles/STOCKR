// Phase 7 plan 07-09: News and Trading (content pages). Fully mocked, no backend needed.
// Run: PW_PORT=4209 npx playwright test tests/content-pages.spec.ts
// Safety: any unexpected request (non-GET, production host, unmocked GET) lands in state.unexpected.
// The Trading proposal Approve button is never clicked here (it would POST /api/agent/execute-trade).
import { test, expect, Page } from '@playwright/test';
import { seedAuth, mockApi, MockOptions } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce', viewport: { width: 1440, height: 900 } });
// Playwright 1.62 does not always reach matchMedia through test.use, so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

async function openPage(page: Page, route: string, opts: MockOptions = {}) {
  await seedAuth(page);
  const state = await mockApi(page, opts);
  await page.goto(route);
  return state;
}

async function hasHorizontalOverflow(page: Page): Promise<boolean> {
  return page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth);
}

// ── News (tracer) ──

test('content news renders articles and tabs', async ({ page }) => {
  const state = await openPage(page, '/news');

  await expect(page.locator('h1')).toContainText('News');
  const tablist = page.locator('[role="tablist"]');
  await expect(tablist).toBeVisible();
  const tabs = tablist.locator('[role="tab"]');
  await expect(tabs).toHaveCount(2);

  await expect(tabs.nth(0)).toHaveAttribute('aria-selected', 'true');
  await expect(tabs.nth(1)).toHaveAttribute('aria-selected', 'false');

  await expect(page.locator('.article-card').first()).toBeVisible();
  const links = page.locator('.article-link');
  const count = await links.count();
  expect(count).toBeGreaterThan(0);
  for (let i = 0; i < count; i++) {
    await expect(links.nth(i)).toHaveAttribute('rel', /noopener/);
    await expect(links.nth(i)).toHaveAttribute('target', '_blank');
  }

  await tabs.nth(1).click();
  await expect(tabs.nth(1)).toHaveAttribute('aria-selected', 'true');
  await expect(tabs.nth(0)).toHaveAttribute('aria-selected', 'false');

  expect(await hasHorizontalOverflow(page)).toBe(false);
  expect(state.unexpected).toEqual([]);
});

test('content news error offers Try Again', async ({ page }) => {
  const state = await openPage(page, '/news', {
    overrides: {
      'GET /api/news': async (route) => {
        await route.fulfill({ status: 500, contentType: 'application/json', body: JSON.stringify({ error: 'mock failure' }) });
      },
    },
  });

  await expect(page.getByRole('alert')).toBeVisible();
  await expect(page.getByRole('alert')).toContainText('Failed to load news');
  await expect(page.getByRole('button', { name: 'Try Again' })).toBeVisible();

  expect(state.unexpected).toEqual([]);
});

test('content news empty shows the next step', async ({ page }) => {
  const state = await openPage(page, '/news', {
    fixtures: { '/api/news': { status: 'ok', count: 0, articles: [] } },
  });

  await expect(page.getByText('No news available at the moment.')).toBeVisible();
  await expect(page.getByText('Tap Refresh to check again.')).toBeVisible();

  expect(state.unexpected).toEqual([]);
});
