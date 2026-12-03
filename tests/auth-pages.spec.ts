// Phase 7 plan 07: logged-out pages (Login, Register, Landing). Fully mocked, no backend, fake credentials only.
// Run: PW_PORT=4207 npx playwright test tests/auth-pages.spec.ts
import { test, expect } from '@playwright/test';
import { mockApi } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce' });
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

for (const width of [390, 1440]) {
  test(`auth login card renders @${width}`, async ({ page }) => {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    const state = await mockApi(page);
    await page.goto('/login');
    await expect(page.locator('h1')).toHaveText('Welcome to STOCKR');
    await expect(page.locator('input:not([type="checkbox"])')).toHaveCount(2);
    await expect(page.locator('button[type="submit"]')).toBeVisible();
    await expect(
      page.locator('button[type="submit"], button:has-text("Login"), button:has-text("Sign")').first(),
    ).toBeVisible();
    expect(state.unexpected).toEqual([]);
  });
}

test('auth login error shows the recovery line', async ({ page }) => {
  const state = await mockApi(page, {
    overrides: {
      'POST /api/auth/login': async (route) => {
        await route.fulfill({
          status: 401,
          contentType: 'application/json',
          body: JSON.stringify({ message: 'Invalid username or password' }),
        });
      },
    },
  });
  await page.goto('/login');
  await page.locator('input[type="text"]').fill('tester');
  await page.locator('input[type="password"]').fill('not-a-real-password');
  await page.locator('button[type="submit"]').click();
  const alert = page.locator('[role="alert"]');
  await expect(alert).toBeVisible();
  await expect(alert).toContainText('Check your username and password, then try again.');
  expect(state.unexpected).toEqual([]);
});
