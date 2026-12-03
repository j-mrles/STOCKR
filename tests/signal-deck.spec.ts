// Phase 7 plan 07-04 (D-12): Signal Deck flow tests. Fully mocked, no backend needed.
// Run: PW_PORT=4204 npx playwright test tests/signal-deck.spec.ts
// Safety: approve and reject are fulfilled locally and counted; any unexpected request is recorded in state.unexpected.
import { test, expect } from '@playwright/test';
import { seedAuth, mockApi, THREE_RECS, ONE_REC } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce', viewport: { width: 1280, height: 900 } });
// Playwright 1.62 does not always reach matchMedia through test.use, so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

test('deck approve happy path: no order before Confirm, one after', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await expect(page.getByText('Signal 1 of 3')).toBeVisible();
  await page.locator('button:has-text("Approve")').first().click();
  await expect(page.getByText('You are about to place a market buy order for NVDA. Confirm?')).toBeVisible();
  expect(state.orderPosts).toHaveLength(0);

  await page.locator('button:has-text("Confirm")').click();
  await expect(page.getByText('ID: ord-123')).toBeVisible();
  await expect(page.getByText('Order placed')).toBeVisible();
  expect(state.orderPosts).toHaveLength(1);
  expect(state.unexpected).toEqual([]);
});

test('deck Go Back after Approve sends nothing', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await page.locator('button:has-text("Approve")').first().click();
  await page.locator('button:has-text("Go Back")').click();
  await expect(page.locator('button:has-text("Approve")').first()).toBeVisible();
  expect(state.orderPosts).toEqual([]);
  expect(state.rejectPosts).toEqual([]);
  expect(state.unexpected).toEqual([]);
});
