// Application shell behavior (Phase 7, plan 07-02). Fully mocked, no backend.
// Run: PW_PORT=4202 npx playwright test tests/shell.spec.ts
import { test, expect, Page } from '@playwright/test';
import { mockApi, seedAuth, THREE_RECS } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce' });
// Playwright 1.62 here does not apply the reducedMotion context option to matchMedia (measured), so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

async function signedIn(page: Page, width: number, height: number) {
  await page.setViewportSize({ width, height });
  await seedAuth(page);
  return mockApi(page, { recs: THREE_RECS });
}

test('shell tab bar @390', async ({ page }) => {
  const state = await signedIn(page, 390, 844);
  await page.goto('/home');

  const tabBar = page.locator('nav.tab-bar');
  await expect(tabBar).toBeVisible();
  await expect(tabBar.locator('a')).toHaveText(['Home', 'Trading', 'Approvals', 'Portfolio', 'News']);
  await expect(page.locator('nav >> text=Approvals').first()).toBeVisible();
  await expect(page.locator('nav.desktop-nav')).toBeHidden();

  // Tab items are 48px tall
  for (const box of await tabBar.locator('a').evaluateAll((els) => els.map((e) => e.getBoundingClientRect().height))) {
    expect(box).toBeGreaterThanOrEqual(48);
  }

  const approvals = tabBar.locator('a', { hasText: 'Approvals' });
  await approvals.click();
  await expect(page).toHaveURL(/\/approvals$/);
  await expect(approvals).toHaveAttribute('aria-current', 'page');

  expect(state.unexpected).toEqual([]);
});

test('shell desktop nav @1440', async ({ page }) => {
  const state = await signedIn(page, 1440, 900);
  await page.goto('/home');

  const nav = page.locator('nav.desktop-nav');
  await expect(nav).toBeVisible();
  await expect(nav.locator('a')).toHaveText(['Home', 'Approvals', 'Portfolio', 'Trading', 'News', 'Analytics', 'Learn']);
  await expect(page.locator('nav.tab-bar')).toBeHidden();
  await expect(nav.locator('a', { hasText: 'Home' })).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('nav >> text=Approvals').first()).toBeVisible();

  expect(state.unexpected).toEqual([]);
});

test('shell header fits @1024', async ({ page }) => {
  const state = await signedIn(page, 1024, 768);
  await page.goto('/learn');

  const links = page.locator('nav.desktop-nav a');
  await expect(links).toHaveCount(7);
  for (let i = 0; i < 7; i++) {
    await expect(links.nth(i)).toBeVisible();
    const right = await links.nth(i).evaluate((e) => e.getBoundingClientRect().right);
    expect(right).toBeLessThanOrEqual(1024);
  }
  const fits = await page.locator('header.app-header').evaluate((h) => h.scrollWidth <= h.clientWidth);
  expect(fits).toBe(true);

  expect(state.unexpected).toEqual([]);
});

test('shell logged out @390 and @1440', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const state = await mockApi(page);
  await page.goto('/login');
  await expect(page.locator('nav.tab-bar')).toHaveCount(0);

  await page.setViewportSize({ width: 1440, height: 900 });
  await expect(page.locator('nav.tab-bar')).toHaveCount(0);
  await expect(page.locator('header.app-header a', { hasText: 'Login' })).toBeVisible();

  expect(state.unexpected).toEqual([]);
});
