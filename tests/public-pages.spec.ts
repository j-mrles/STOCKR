// Logged-out marketing pages: Features, AI Engine, Metrics. Fully mocked, no backend.
// Run: PW_PORT=4208 npx playwright test tests/public-pages.spec.ts
import { test, expect } from '@playwright/test';
import { mockApi } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce' });
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

const PAGES = [
  { path: '/features', nav: 'Features', h1: 'Everything in the deck.' },
  { path: '/ai-engine', nav: 'AI Engine', h1: 'Numbers first, then reasons.' },
  { path: '/metrics', nav: 'Metrics', h1: 'The numbers behind the deck.' },
];

for (const width of [390, 1440]) {
  for (const p of PAGES) {
    test(`public ${p.path} renders in K chrome @${width}`, async ({ page }) => {
      await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
      const state = await mockApi(page);
      await page.goto(p.path);
      await expect(page.locator('h1')).toHaveText(p.h1);

      // Public chrome, not the signed-in app shell.
      await expect(page.locator('.lp-header')).toBeVisible();
      await expect(page.locator('.lp-footer')).toBeVisible();
      await expect(page.locator('.app-header')).toHaveCount(0);
      await expect(page.locator('.tab-bar')).toHaveCount(0);

      // Same green page as Landing.
      const bg = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);
      expect(bg).toBe('rgb(11, 61, 46)');

      // No sideways scroll.
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
      expect(overflow).toBeLessThanOrEqual(0);

      expect(state.unexpected).toEqual([]);
    });
  }
}

// Regression: main compared the URL to exactly '/', so '/#features' (the "See a sample deck" link)
// or any '?query' showed the app header and footer on top of the public ones.
for (const url of ['/', '/#features', '/?utm_source=x', '/features#guardrails-title', '/metrics?ref=x']) {
  test(`public chrome only, no app shell, at ${url}`, async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    const state = await mockApi(page);
    await page.goto(url);
    await expect(page.locator('.lp-header')).toHaveCount(1);
    await expect(page.locator('.lp-footer')).toHaveCount(1);
    await expect(page.locator('.app-header')).toHaveCount(0);
    await expect(page.locator('.app-footer')).toHaveCount(0);
    await expect(page.locator('.tab-bar')).toHaveCount(0);
    expect(state.unexpected).toEqual([]);
  });
}

test('in-page anchor click keeps a single header and footer', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const state = await mockApi(page);
  await page.goto('/');
  await page.getByRole('link', { name: 'See a sample deck' }).click();
  await expect(page).toHaveURL(/#features$/);
  await expect(page.locator('.app-header')).toHaveCount(0);
  await expect(page.locator('.app-footer')).toHaveCount(0);
  expect(state.unexpected).toEqual([]);
});

test('public desktop nav routes to each page and marks it current @1440', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const state = await mockApi(page);
  await page.goto('/');
  const nav = page.getByRole('navigation', { name: 'Landing' });
  for (const p of PAGES) {
    await nav.getByRole('link', { name: p.nav }).click();
    await expect(page).toHaveURL(new RegExp(`${p.path}$`));
    await expect(page.locator('h1')).toHaveText(p.h1);
    await expect(nav.getByRole('link', { name: p.nav })).toHaveAttribute('aria-current', 'page');
  }
  await page.getByRole('link', { name: 'stockr' }).first().click();
  await expect(page).toHaveURL(/\/$/);
  expect(state.unexpected).toEqual([]);
});

test('public mobile menu routes to a page and closes @390', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const state = await mockApi(page);
  await page.goto('/');
  await page.locator('button[aria-label="Toggle menu"]').click();
  await page.locator('.lp-mobile-menu').getByRole('link', { name: 'AI Engine' }).click();
  await expect(page).toHaveURL(/\/ai-engine$/);
  await expect(page.locator('.lp-mobile-menu')).toHaveCount(0);
  await expect(page.locator('button[aria-label="Toggle menu"]')).toHaveAttribute('aria-expanded', 'false');
  expect(state.unexpected).toEqual([]);
});

test('public pages open at the top after scrolling the landing page @1440', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const state = await mockApi(page);
  await page.goto('/');
  await page.mouse.wheel(0, 2000);
  await page.getByRole('link', { name: 'See all the numbers →' }).click();
  await expect(page).toHaveURL(/\/metrics$/);
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
  expect(state.unexpected).toEqual([]);
});

test('AI Engine weights match the locked composite score (sum to 100%)', async ({ page }) => {
  const state = await mockApi(page);
  await page.goto('/ai-engine');
  const pcts = await page.locator('.weight-pct').allTextContents();
  expect(pcts).toEqual(['25%', '25%', '20%', '20%', '10%']);
  expect(state.unexpected).toEqual([]);
});
