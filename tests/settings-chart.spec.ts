// Phase 7 plan 07-10: Settings (Robinhood card) and the shared stock chart. Fully mocked, no backend needed.
// Run: PW_PORT=4210 npx playwright test tests/settings-chart.spec.ts
// Safety: the Robinhood sign-in POST is fulfilled through the mock override helper with fake credentials;
// any other non-GET, production-host or unmocked request lands in state.unexpected and is asserted empty.
// Disconnect is never clicked.
import { test, expect, Page } from '@playwright/test';
import { seedAuth, mockApi, MockOptions } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce', viewport: { width: 1440, height: 900 } });
// Playwright does not always reach matchMedia through test.use, so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

async function openPage(page: Page, route: string, opts: MockOptions = {}) {
  await seedAuth(page);
  const state = await mockApi(page, opts);
  await page.goto(route);
  return state;
}

// ── Settings (tracer) ──

test('settings connected shows the Connected chip and Disconnect', async ({ page }) => {
  const state = await openPage(page, '/settings');

  await expect(page.locator('h1')).toHaveText('Settings');
  const chip = page.locator('.settings-card').first().locator('.status-badge');
  await expect(chip).toHaveText('Connected');
  await expect(chip).toHaveClass(/chip--gain/);
  await expect(page.getByRole('button', { name: 'Disconnect' })).toBeVisible();
  // The Robinhood card is a 640px column.
  const box = await page.locator('.settings-card').first().boundingBox();
  expect(Math.round(box!.width)).toBe(640);

  expect(state.unexpected).toEqual([]);
});

test('settings sign-in error shows the recovery line', async ({ page }) => {
  const state = await openPage(page, '/settings', {
    fixtures: { '/api/robinhood/auth/status': { connected: false } },
    overrides: {
      // The component reads `result.message` from a success:false response (HTTP 200); a 4xx would show the
      // generic connection error instead.
      'POST /api/robinhood/auth/login': async (route) => {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({ success: false, challengeType: null, mfaType: null, message: 'Invalid credentials' }),
        });
      },
    },
  });

  await expect(page.locator('.settings-card').first().locator('.status-badge')).toHaveText('Not Connected');
  await page.getByRole('button', { name: 'Connect Robinhood' }).click();
  await page.getByLabel('Robinhood Username or Email').fill('fake.user@example.com');
  await page.getByLabel('Password').fill('not-a-real-password');
  await page.getByRole('button', { name: 'Sign In' }).click();

  const alert = page.getByRole('alert');
  await expect(alert).toContainText('Invalid credentials');
  await expect(alert).toContainText('Check your Robinhood username and password, then tap Sign In again.');
  await expect(page.getByRole('button', { name: 'Cancel Robinhood sign-in' })).toBeVisible();

  expect(state.requests).toContain('POST /api/robinhood/auth/login');
  expect(state.unexpected).toEqual([]);
});
