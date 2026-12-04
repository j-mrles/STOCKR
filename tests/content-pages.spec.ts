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

// ── Trading ──

test('content trading renders suggestions and chat', async ({ page }) => {
  const state = await openPage(page, '/trading');

  await expect(page.getByRole('heading', { name: 'Trading', level: 1 })).toBeVisible();
  await expect(page.locator('.suggestion-card')).toHaveCount(2);
  await expect(page.locator('.suggestion-card .chip--solid-buy')).toHaveText('BUY');
  await expect(page.locator('.suggestion-card .chip--solid-sell')).toHaveText('SELL');
  await expect(page.getByRole('button', { name: 'Analyze' })).toHaveCount(2);
  await expect(page.getByRole('button', { name: 'Dismiss' })).toHaveCount(2);

  const messages = page.locator('.chat-messages');
  await expect(messages).toHaveAttribute('aria-live', 'polite');
  await expect(messages).toHaveAttribute('role', 'region');
  await expect(messages).toHaveAttribute('tabindex', '0');

  expect(await hasHorizontalOverflow(page)).toBe(false);
  expect(state.unexpected).toEqual([]);
});

test('content trading chat reply renders', async ({ page }) => {
  const reply = 'Here is a long reply that keeps going without spaces' + 'x'.repeat(200);
  const state = await openPage(page, '/trading', {
    overrides: {
      'POST /api/agent/chat': async (route) => {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({ message: reply, tradeProposal: null }),
        });
      },
    },
  });

  const input = page.getByPlaceholder('Ask about stocks, your portfolio, or trade ideas...');
  await input.fill('Should I buy NVDA?');
  await input.press('Enter');

  await expect(page.locator('.chat-message.user .message-bubble')).toContainText('Should I buy NVDA?');
  const bubble = page.locator('.chat-message.assistant .message-bubble');
  await expect(bubble).toBeVisible();
  await expect(bubble).toContainText('Here is a long reply');
  expect(await hasHorizontalOverflow(page)).toBe(false);
  // The bubble stays within 75% of the message list
  const box = await bubble.boundingBox();
  const listBox = await page.locator('.chat-messages').boundingBox();
  expect(box!.width).toBeLessThanOrEqual(listBox!.width * 0.75 + 1);

  // Chat reply never reaches execute-trade: nothing unexpected was requested
  expect(state.unexpected).toEqual([]);
});

test('content trading trade proposal shows chips and actions @proposal', async ({ page }) => {
  const state = await openPage(page, '/trading', {
    overrides: {
      'POST /api/agent/chat': async (route) => {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({
            message: 'Here is a proposal.',
            tradeProposal: { symbol: 'NVDA', side: 'buy', quantity: 2, estimatedCost: 270.8 },
          }),
        });
      },
    },
  });

  const input = page.getByPlaceholder('Ask about stocks, your portfolio, or trade ideas...');
  await input.fill('Buy NVDA');
  await input.press('Enter');

  const card = page.locator('.trade-card');
  await expect(card).toBeVisible();
  await expect(card).toContainText('NVDA');
  await expect(card.locator('.chip--solid-buy')).toHaveText('BUY');
  await expect(card.getByRole('button', { name: 'Approve' })).toBeVisible();
  // Reject only changes local state (no request); Approve is never clicked
  await card.getByRole('button', { name: 'Reject' }).click();
  await expect(card.locator('.trade-card-status .chip--neutral')).toContainText('REJECTED');

  expect(await hasHorizontalOverflow(page)).toBe(false);
  expect(state.unexpected).toEqual([]);
});

test('content trading stacks below 1024 @390', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const state = await openPage(page, '/trading');

  await expect(page.locator('.suggestions-panel')).toBeVisible();
  const suggestions = await page.locator('.suggestions-panel').boundingBox();
  const chat = await page.locator('.chat-panel').boundingBox();
  expect(suggestions!.y + suggestions!.height).toBeLessThanOrEqual(chat!.y + 1);
  expect(await hasHorizontalOverflow(page)).toBe(false);
  expect(state.unexpected).toEqual([]);
});
