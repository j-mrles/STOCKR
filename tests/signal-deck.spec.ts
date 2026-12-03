// Phase 7 plan 07-04 (D-12): Signal Deck flow tests. Fully mocked, no backend needed.
// Run: PW_PORT=4204 npx playwright test tests/signal-deck.spec.ts
// Safety: approve and reject are fulfilled locally and counted; any unexpected request is recorded in state.unexpected.
import { test, expect, Page } from '@playwright/test';
import { seedAuth, mockApi, THREE_RECS, ONE_REC, EXPIRED_REC } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce', viewport: { width: 1280, height: 900 } });
// Playwright 1.62 does not always reach matchMedia through test.use, so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

const confirmBtn = (page: Page) => page.getByRole('button', { name: 'Confirm', exact: true });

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

test('deck progress advances and the last card reads Finish', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await page.locator('button.btn-reject').click();
  await confirmBtn(page).click();
  await expect(page.locator('.outcome-badge')).toHaveText('Rejected');
  await page.getByRole('button', { name: 'Next signal' }).click();
  await expect(page.getByText('Signal 2 of 3')).toBeVisible();

  await page.locator('button.btn-reject').click();
  await confirmBtn(page).click();
  await expect(page.locator('.outcome-badge')).toHaveText('Rejected');
  await page.getByRole('button', { name: 'Next signal' }).click();
  await expect(page.getByText('Signal 3 of 3')).toBeVisible();

  await page.locator('button.btn-reject').click();
  await confirmBtn(page).click();
  await expect(page.getByRole('button', { name: 'Finish' })).toBeVisible();
  expect(state.rejectPosts).toHaveLength(3);
  expect(state.orderPosts).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('deck Done and Review signals', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: ONE_REC });
  await page.goto('/approvals');

  await expect(page.getByText('Signal 1 of 1')).toBeVisible();
  await page.locator('button.btn-reject').click();
  await confirmBtn(page).click();
  await page.getByRole('button', { name: 'Finish' }).click();
  await expect(page.getByText('Done.')).toBeVisible();
  await expect(page.getByText('Signal 1 of 1')).toBeVisible();

  await page.getByRole('button', { name: 'Review signals' }).click();
  await expect(page.getByText('Signal 1 of 1')).toBeVisible();
  await expect(page.locator('.outcome-badge')).toHaveText('Rejected');
  expect(state.unexpected).toEqual([]);
});

test('deck Tell me more toggles details', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  const more = page.getByRole('button', { name: 'Tell me more' });
  await expect(more).toHaveAttribute('aria-expanded', 'false');
  await more.click();
  const less = page.getByRole('button', { name: 'Show less' });
  await expect(less).toHaveAttribute('aria-expanded', 'true');
  await expect(page.locator('.signal-cell', { hasText: 'RSI' }).first()).toBeVisible();
  expect(state.unexpected).toEqual([]);
});

test('deck pitch is the first sentence (D-06)', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  const second = 'Volume is 1.8x the 20-day average and news sentiment is positive.';
  await expect(page.locator('.deck-pitch')).toHaveText('Momentum just turned up and RSI sits at 61.2 with room to run.');
  await expect(page.getByText(second)).toBeHidden();
  await page.getByRole('button', { name: 'Tell me more' }).click();
  await expect(page.locator('.deck-full-reasoning')).toBeVisible();
  await expect(page.locator('.deck-full-reasoning')).toContainText(second);
  expect(state.unexpected).toEqual([]);
});

test('deck Reject then Confirm posts once', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await page.locator('button.btn-reject').click();
  await expect(page.getByText('Reject this recommendation for NVDA?')).toBeVisible();
  expect(state.rejectPosts).toHaveLength(0);
  await confirmBtn(page).click();
  await expect(page.locator('.outcome-badge')).toHaveText('Rejected');
  expect(state.rejectPosts).toHaveLength(1);
  expect(state.orderPosts).toHaveLength(0);
  expect(state.unexpected).toEqual([]);
});

test('deck reject failure shows the deck alert', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, {
    recs: THREE_RECS,
    overrides: {
      'POST /api/recommendations/1/reject': (route) =>
        route.fulfill({ status: 500, contentType: 'application/json', body: JSON.stringify({ error: 'boom' }) }),
    },
  });
  await page.goto('/approvals');

  await page.locator('button.btn-reject').click();
  await confirmBtn(page).click();
  await expect(page.getByRole('alert').filter({ hasText: 'Rejection failed. Please try again.' })).toBeVisible();
  expect(state.orderPosts).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('deck order error shows the verbatim message and allows retry', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, {
    recs: THREE_RECS,
    approve: (route) =>
      route.fulfill({
        status: 500,
        contentType: 'application/json',
        body: JSON.stringify({ error: 'Insufficient buying power' }),
      }),
  });
  await page.goto('/approvals');

  await page.locator('button.btn-approve').click();
  await confirmBtn(page).click();
  await expect(page.getByText('Insufficient buying power')).toBeVisible();
  await expect(page.getByText('Tap Approve to try again, or Reject to skip this signal.')).toBeVisible();
  await expect(page.locator('button.btn-approve')).toBeVisible();
  expect(state.orderPosts).toHaveLength(1);
  expect(state.unexpected).toEqual([]);
});

test('deck expired card', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: [EXPIRED_REC, ...THREE_RECS] });
  await page.goto('/approvals');

  await expect(page.locator('.expiry-chip')).toHaveText('Expired');
  expect(await page.locator('[class*="expired"]').count()).toBeGreaterThanOrEqual(1);
  await expect(page.locator('button.btn-approve')).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Next signal' })).toBeVisible();
  expect(state.orderPosts).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('deck empty state', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: [] });
  await page.goto('/approvals');

  await expect(page.getByText('No pending recommendations')).toBeVisible();
  await expect(page.getByText(/^Signal \d+ of \d+$/)).toHaveCount(0);
  await expect(page.getByText('Today’s picks')).toHaveCount(0);
  await expect(page.locator('.action-row')).toHaveCount(0);
  expect(state.unexpected).toEqual([]);
});

test('deck load error', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recsStatus: 500 });
  await page.goto('/approvals');

  await expect(
    page.getByRole('alert').filter({ hasText: 'Failed to load recommendations. Please refresh the page.' }),
  ).toBeVisible();
  await expect(page.getByText('Reload the page, then tap Analyze Now.')).toBeVisible();
  expect(state.unexpected).toEqual([]);
});

test('deck focus moves to Confirm, then to the next card heading', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await page.locator('button.btn-approve').click();
  await expect(confirmBtn(page)).toBeFocused();
  await page.getByRole('button', { name: 'Go Back' }).click();

  await page.locator('button.btn-reject').click();
  await expect(confirmBtn(page)).toBeFocused();
  await confirmBtn(page).click();
  await page.getByRole('button', { name: 'Next signal' }).click();
  await expect(page.locator('#deck-ticker-2')).toBeFocused();
  expect(state.orderPosts).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('deck tally statuses', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await page.locator('button.btn-reject').click();
  await confirmBtn(page).click();
  await page.getByRole('button', { name: 'Next signal' }).click();

  await expect(page.locator('.tally-status')).toHaveText(['Rejected', 'Now showing', 'Up next']);
  await expect(page.locator('.tally-row[aria-current="true"]')).toContainText('TSLA');
  await expect(page.getByText('Nothing trades until you approve and confirm.')).toBeVisible();
  expect(state.unexpected).toEqual([]);
});

test('deck Confirm is disabled while submitting', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, {
    recs: THREE_RECS,
    approve: async (route) => {
      await new Promise((resolve) => setTimeout(resolve, 1500));
      await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ orderId: 'ord-123' }) });
    },
  });
  await page.goto('/approvals');

  await page.locator('button.btn-approve').click();
  await confirmBtn(page).click();
  await expect(page.getByText('Placing order...')).toBeVisible();
  await expect(page.locator('.submitting-row')).toHaveAttribute('aria-busy', 'true');
  await expect(confirmBtn(page)).toHaveCount(0);
  await page.locator('.submitting-row').click({ force: true });
  await expect(page.getByText('ID: ord-123')).toBeVisible();
  expect(state.orderPosts).toHaveLength(1);
  expect(state.unexpected).toEqual([]);
});
