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

for (const width of [390, 1440]) {
  test(`auth register card renders @${width}`, async ({ page }) => {
    await page.setViewportSize({ width, height: width === 390 ? 844 : 900 });
    const state = await mockApi(page);
    await page.goto('/register');
    await expect(page.locator('h1')).toHaveText('Create account');
    await expect(page.locator('input')).toHaveCount(3);
    await expect(page.locator('button[type="submit"]')).toBeVisible();
    expect(state.unexpected).toEqual([]);
  });
}

test('auth register error shows the recovery line', async ({ page }) => {
  const state = await mockApi(page, {
    overrides: {
      'POST /api/auth/register': async (route) => {
        await route.fulfill({
          status: 400,
          contentType: 'application/json',
          body: JSON.stringify({ message: 'Username already exists' }),
        });
      },
    },
  });
  await page.goto('/register');
  await page.locator('input#username').fill('tester');
  await page.locator('input#email').fill('tester@example.com');
  await page.locator('input#password').fill('not-a-real-password');
  await page.locator('button[type="submit"]').click();
  const alert = page.locator('[role="alert"]');
  await expect(alert).toBeVisible();
  await expect(alert).toContainText('Username already exists');
  await expect(alert).toContainText('Fix the highlighted fields, then tap Create account again.');
  expect(state.unexpected).toEqual([]);
});

test('auth landing anchors and CTAs', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const state = await mockApi(page);
  await page.goto('/');
  await expect(page).toHaveTitle(/stockr/i);
  await expect(page.locator('h1')).toHaveText('Trading, one card at a time.');
  for (const id of ['features', 'showcase', 'metrics']) {
    await expect(page.locator(`#${id}`)).toHaveCount(1);
  }
  for (const name of ['Get started free', 'Deal me in', 'Enter Dashboard']) {
    const href = await page.getByRole('link', { name, exact: true }).first().getAttribute('href');
    expect(href).toMatch(/\/login$/);
  }
  await expect(page.getByRole('figure', { name: 'Example signal card' })).toBeVisible();
  await expect(page.getByText('Sample card for illustration. Not a recommendation.')).toBeVisible();
  expect(state.unexpected).toEqual([]);
});

test('auth landing menu @390', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const state = await mockApi(page);
  await page.goto('/');
  const toggle = page.locator('button[aria-label="Toggle menu"]');
  await expect(toggle).toHaveAttribute('aria-expanded', 'false');
  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-expanded', 'true');
  const menu = page.locator('.lp-mobile-menu');
  await expect(menu.getByRole('link', { name: 'Features' })).toBeVisible();
  await expect(menu.getByRole('link', { name: 'Sign in' })).toBeVisible();
  expect(state.unexpected).toEqual([]);
});
