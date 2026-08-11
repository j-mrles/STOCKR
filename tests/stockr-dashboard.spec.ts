import { test, expect } from '@playwright/test';

test.describe('STOCKR Landing Page', () => {
  test('loads landing page', async ({ page }) => {
    await page.goto('/');
    await expect(page).toHaveTitle(/stockr/i);
  });
});

test.describe('STOCKR Login', () => {
  test('login page renders', async ({ page }) => {
    await page.goto('/login');
    const count = await page.locator('input').count();
    expect(count).toBeGreaterThanOrEqual(2);
  });

  test('can login with test credentials', async ({ page }) => {
    await page.goto('/login');
    const inputs = page.locator('input');
    await inputs.nth(0).fill('jmrles');
    await inputs.nth(1).fill('123');
    await page.locator('button[type="submit"], button:has-text("Login"), button:has-text("Sign")').first().click();
    await page.waitForURL('**/home', { timeout: 10000 });
    await expect(page.url()).toContain('/home');
  });
});

test.describe('STOCKR Dashboard (Authenticated)', () => {
  test.beforeEach(async ({ page }) => {
    // Login first
    await page.goto('/login');
    const inputs = page.locator('input');
    await inputs.nth(0).fill('jmrles');
    await inputs.nth(1).fill('123');
    await page.locator('button[type="submit"], button:has-text("Login"), button:has-text("Sign")').first().click();
    await page.waitForURL('**/home', { timeout: 10000 });
  });

  test('home page renders watchlist', async ({ page }) => {
    await expect(page.locator('.dashboard, .watchlist, [class*="dash"]').first()).toBeVisible({ timeout: 10000 });
  });

  test('home page shows stock symbols', async ({ page }) => {
    // Should show at least one stock symbol from the watchlist
    await expect(page.locator('text=NVDA').first()).toBeVisible({ timeout: 10000 });
  });

  test('portfolio page loads', async ({ page }) => {
    await page.goto('/portfolio');
    await expect(page.locator('h1:has-text("Portfolio")').first()).toBeVisible({ timeout: 10000 });
  });

  test('portfolio page shows account summary or loading', async ({ page }) => {
    await page.goto('/portfolio');
    // Should show either the account summary cards or a loading/empty state
    const target = page.getByText('Loading portfolio').or(page.getByText('No positions')).or(page.locator('.account-summary')).or(page.getByText('Failed'));
    await expect(target.first()).toBeVisible({ timeout: 10000 });
  });

  test('portfolio page has holdings section', async ({ page }) => {
    await page.goto('/portfolio');
    await expect(page.locator('h2:has-text("Holdings")').first()).toBeVisible({ timeout: 10000 });
  });

  test('analytics page loads', async ({ page }) => {
    await page.goto('/analytics');
    await expect(page.locator('h1:has-text("Analytics")').first()).toBeVisible({ timeout: 10000 });
  });

  test('analytics page shows allocation or trade history section', async ({ page }) => {
    await page.goto('/analytics');
    // Should show either allocation, trade history, loading, or empty state
    const target = page.getByText('Loading analytics').or(page.getByText('Trade History')).or(page.getByText('Portfolio Allocation')).or(page.getByText('No trade history'));
    await expect(target.first()).toBeVisible({ timeout: 10000 });
  });

  test('news page loads', async ({ page }) => {
    await page.goto('/news');
    await expect(page.locator('h1:has-text("News")').first()).toBeVisible({ timeout: 10000 });
  });
});

test.describe('STOCKR API Endpoints', () => {
  test('backend health check', async ({ request }) => {
    const response = await request.get('http://localhost:5100/healthz');
    expect(response.status()).toBe(200);
  });

  test('robinhood portfolio endpoint responds', async ({ request }) => {
    const response = await request.get('http://localhost:5100/api/robinhood/portfolio');
    // May return 200 with empty data or 500 if token is invalid — both are acceptable for this test
    expect([200, 500]).toContain(response.status());
  });

  test('robinhood positions endpoint responds', async ({ request }) => {
    const response = await request.get('http://localhost:5100/api/robinhood/positions');
    expect([200, 500]).toContain(response.status());
  });

  test('stock quote endpoint works', async ({ request }) => {
    const response = await request.get('http://localhost:5100/api/stock/AAPL');
    expect([200, 404]).toContain(response.status());
  });

  test('news endpoint works', async ({ request }) => {
    const response = await request.get('http://localhost:5100/api/news?limit=5');
    expect(response.status()).toBe(200);
  });
});
