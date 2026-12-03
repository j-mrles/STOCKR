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
