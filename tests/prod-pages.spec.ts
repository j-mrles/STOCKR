import { test, expect, Page } from '@playwright/test';

// Production smoke: every authenticated page must load its data without API errors.
// Run with: npx playwright test tests/prod-pages.spec.ts --config tests/prod.config.ts
const BASE = process.env['PROD_URL'] ?? 'https://stockr.trade';
const USERNAME = process.env['PROD_USER'] ?? 'admin';
const PASSWORD = process.env['PROD_PASS'] ?? 'admin123';

const PAGES = ['home', 'approvals', 'analytics', 'news', 'trading', 'portfolio', 'settings', 'learn'];

// Empty-state copy that means a page did not populate. Portfolio/Analytics are excluded:
// they need a connected Robinhood account, and their empty state is the correct render.
const EMPTY_STATE: Record<string, RegExp> = {
  home: /Your watchlist is empty|No active recommendations yet/i,
  approvals: /No pending recommendations/i,
  news: /No news available/i,
  trading: /No suggestions right now/i,
};

// Visible text that means a page failed to populate.
const ERROR_TEXT = /something went wrong|failed to load|unable to load|error loading|could not load|\bNaN\b|undefined|\[object Object\]/i;

async function login(page: Page) {
  await page.goto(`${BASE}/login`);
  await page.fill('input[formcontrolname="username"]', USERNAME);
  await page.fill('input[formcontrolname="password"]', PASSWORD);
  await page.click('button[type="submit"]');
  await page.waitForURL(`${BASE}/home`, { timeout: 30000 });
}

for (const name of PAGES) {
  test(`${name} populates without errors`, async ({ page }) => {
    const apiFailures: string[] = [];
    const consoleErrors: string[] = [];

    page.on('response', (res) => {
      const url = res.url();
      if (url.includes('/api/') && res.status() >= 400) {
        apiFailures.push(`${res.status()} ${res.request().method()} ${url.replace(/^https?:\/\/[^/]+/, '')}`);
      }
    });
    page.on('requestfailed', (req) => {
      if (req.url().includes('/api/')) apiFailures.push(`FAILED ${req.method()} ${req.url()} ${req.failure()?.errorText}`);
    });
    page.on('console', (msg) => {
      if (msg.type() === 'error') consoleErrors.push(msg.text().slice(0, 300));
    });

    await login(page);
    await page.goto(`${BASE}/${name}`);
    await page.waitForLoadState('networkidle', { timeout: 45000 }).catch(() => {});
    await page.waitForTimeout(3000);
    // AI-backed widgets (suggestions, summaries) can take a while; wait for empty states to clear.
    if (EMPTY_STATE[name]) {
      await expect(page.locator('body')).not.toContainText(EMPTY_STATE[name], { timeout: 60000 }).catch(() => {});
    }
    await page.screenshot({ path: `test-results/prod-${name}.png`, fullPage: true });

    if (name === 'news') {
      await page.getByRole('tab', { name: /My Portfolio/ }).click();
      await expect(page.getByText('Finding news for your stocks')).toBeHidden({ timeout: 90000 });
      await page.screenshot({ path: `test-results/prod-news-portfolio.png`, fullPage: true });
      const portfolioText = await page.locator('body').innerText();
      expect.soft(portfolioText, 'portfolio news tab is empty').not.toMatch(/No news available/i);
      expect.soft(await page.locator('article').count(), 'portfolio news article count').toBeGreaterThan(0);
      await page.getByRole('tab', { name: 'Market News' }).click();
    }

    const bodyText = await page.locator('body').innerText();
    const errorMatches = bodyText.split('\n').filter((l) => ERROR_TEXT.test(l)).slice(0, 10);

    console.log(`\n=== ${name} ===\nAPI failures: ${JSON.stringify(apiFailures, null, 1)}\nConsole errors: ${JSON.stringify(consoleErrors, null, 1)}\nError text: ${JSON.stringify(errorMatches)}`);

    expect(page.url()).toContain(`/${name}`);
    expect.soft(apiFailures, 'API calls failed').toEqual([]);
    expect.soft(errorMatches, 'error text on page').toEqual([]);
    if (EMPTY_STATE[name]) {
      expect.soft(bodyText, 'page shows its empty state').not.toMatch(EMPTY_STATE[name]);
    }
  });
}

test('expired session redirects to login instead of failing to load', async ({ page }) => {
  // A well-formed JWT whose exp is in the past (signature is irrelevant client-side).
  const b64 = (o: object) => Buffer.from(JSON.stringify(o)).toString('base64url');
  const expired = `${b64({ alg: 'HS256', typ: 'JWT' })}.${b64({ sub: '1', exp: 1_000_000_000 })}.sig`;
  await page.goto(`${BASE}/login`);
  await page.evaluate((t) => localStorage.setItem('stockr_token', t), expired);
  await page.goto(`${BASE}/home`);
  await page.waitForURL(/\/login/, { timeout: 30000 });
  await expect(page.locator('body')).not.toContainText(/Failed to load recommendations/i);
});
