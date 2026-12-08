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

test('deck focus moves to the confirm sentence (never the Confirm button), then to the next card heading', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await page.locator('button.btn-approve').click();
  await expect(page.locator('.confirm-text')).toBeFocused();
  await expect(confirmBtn(page)).not.toBeFocused();
  await page.getByRole('button', { name: 'Go Back' }).click();

  await page.locator('button.btn-reject').click();
  await expect(page.locator('.confirm-text')).toBeFocused();
  await expect(confirmBtn(page)).not.toBeFocused();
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

// ── 07-05: phone layout, no-shortcut and no-swipe rules (D-01, D-03), motion (D-02), Analyze ──

const eyebrow = (page: Page) => page.locator('.deck-eyebrow');
const CONFIRM_TEXT = /You are about to place|Reject this recommendation for/;

for (const [width, height] of [
  [360, 640],
  [390, 844],
] as const) {
  test(`deck sticky action row clears the raised tab @${width}x${height}`, async ({ page }) => {
    await page.setViewportSize({ width, height });
    await seedAuth(page);
    const state = await mockApi(page, { recs: THREE_RECS });
    await page.goto('/approvals');
    await expect(eyebrow(page)).toHaveText('Signal 1 of 3');
    await page.evaluate(() => document.fonts.ready);

    const row = await page.locator('.action-row').boundingBox();
    const tab = await page.locator('.tab-bar__center .tab-bar__icon').boundingBox();
    const bar = await page.locator('nav.tab-bar').boundingBox();
    expect(row).not.toBeNull();
    expect(tab).not.toBeNull();
    expect(bar).not.toBeNull();
    // G-07-2: the center tab is a 56x56 circle, not a flex-shrunk pill.
    expect(tab!.width).toBeCloseTo(56, 0);
    expect(tab!.height).toBeCloseTo(56, 0);
    // The debug-measured lift is 15px above the bar's outer border edge, which is 16px above its padding edge.
    expect(tab!.y).toBeLessThanOrEqual(bar!.y - 14.5);
    // With the lift this is a real 8px clearance check, not a vacuous one.
    expect(row!.y + row!.height).toBeLessThanOrEqual(tab!.y);

    // Hit tests: the raised part of the circle is tappable, and Reject / Approve receive their own taps.
    const circleHit = await page.evaluate(
      ({ x, y }) => document.elementFromPoint(x, y)?.closest('a')?.getAttribute('href') ?? null,
      { x: tab!.x + tab!.width / 2, y: tab!.y + 4 },
    );
    expect(circleHit).toBe('/approvals');
    for (const sel of ['button.btn-reject', 'button.btn-approve']) {
      const box = (await page.locator(sel).boundingBox())!;
      const own = await page.evaluate(
        ({ sel, x, y }) => {
          const hit = document.elementFromPoint(x, y);
          const target = document.querySelector(sel);
          return !!hit && !!target && (hit === target || target.contains(hit));
        },
        { sel, x: box.x + box.width / 2, y: box.y + box.height / 2 },
      );
      expect(own, `${sel} center hit`).toBe(true);
    }

    for (const sel of ['button.btn-reject', 'button.btn-approve']) {
      const box = await page.locator(sel).boundingBox();
      expect(box!.x).toBeGreaterThanOrEqual(0);
      expect(box!.x + box!.width).toBeLessThanOrEqual(width);
    }

    // Header is visually hidden but the h1 stays in the DOM.
    await expect(page.locator('h1', { hasText: 'Approvals' })).toBeAttached();
    const header = await page.locator('.approvals-header').boundingBox();
    expect(header!.width).toBeLessThanOrEqual(1);
    expect(header!.height).toBeLessThanOrEqual(1);

    // Pressing the pinned Approve only opens the confirmation; nothing is sent.
    await page.locator('button.btn-approve').click();
    await expect(page.getByText(CONFIRM_TEXT)).toBeVisible();
    expect(state.orderPosts).toEqual([]);
    expect(state.rejectPosts).toEqual([]);
    expect(state.unexpected).toEqual([]);
  });
}

// ── G-07-UI-1: the deck card is never covered by the action row (plan 07-17) ──

// True when the point 4px above the card's bottom edge resolves to the card (or a child), not to the row band.
async function cardBottomHit(page: Page): Promise<boolean> {
  const box = (await page.locator('.deck-card').boundingBox())!;
  return page.evaluate(
    ({ x, y }) => !!document.elementFromPoint(x, y)?.closest('.deck-card'),
    { x: box.x + box.width / 2, y: box.y + box.height - 4 },
  );
}

test('deck card sits fully above the sticky row on /approvals @390x844 (G-07-UI-1)', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');
  await expect(eyebrow(page)).toHaveText('Signal 1 of 3');
  await page.evaluate(() => document.fonts.ready);

  const card = (await page.locator('.deck-card').boundingBox())!;
  const row = (await page.locator('.action-row').boundingBox())!;
  const position = await page.locator('.action-row').evaluate((el) => getComputedStyle(el).position);
  expect(position).toBe('sticky');
  expect(row.y).toBeGreaterThanOrEqual(card.y + card.height + 8);
  expect(await cardBottomHit(page)).toBe(true);

  const chip = (await page.locator('.deck-chips li').nth(2).boundingBox())!;
  const chipText = await page.evaluate(
    ({ x, y }) => document.elementFromPoint(x, y)?.closest('li')?.textContent?.trim() ?? '',
    { x: chip.x + chip.width / 2, y: chip.y + chip.height / 2 },
  );
  expect(chipText.startsWith('Sentiment')).toBe(true);
  expect(state.unexpected).toEqual([]);
});

for (const [w, h] of [
  [360, 640],
  [390, 844],
] as const) {
  test(`deck card clears the row once the deck column is scrolled into place @${w}x${h} (G-07-UI-1)`, async ({
    page,
  }) => {
    await page.setViewportSize({ width: w, height: h });
    await seedAuth(page);
    const state = await mockApi(page, { recs: THREE_RECS });
    await page.goto('/approvals');
    await expect(eyebrow(page)).toHaveText('Signal 1 of 3');
    await page.evaluate(() => document.fonts.ready);

    // 88 is the sticky offset (64 tab bar + 24); the safe-area inset is 0 in Chromium.
    await page.evaluate(() => {
      const rect = document.querySelector('.deck-column')!.getBoundingClientRect();
      window.scrollBy(0, Math.max(0, rect.bottom - (window.innerHeight - 88)));
    });

    const card = (await page.locator('.deck-card').boundingBox())!;
    const row = (await page.locator('.action-row').boundingBox())!;
    const icon = (await page.locator('.tab-bar__center .tab-bar__icon').boundingBox())!;
    expect(card.y + card.height).toBeLessThanOrEqual(row.y);
    expect(row.y + row.height).toBeLessThanOrEqual(icon.y);
    expect(await cardBottomHit(page)).toBe(true);
    expect(state.unexpected).toEqual([]);
  });
}

for (const [w, h] of [
  [360, 640],
  [390, 844],
] as const) {
  test(`deck on /home keeps its action row in flow under the card @${w}x${h} (G-07-UI-1)`, async ({ page }) => {
    await page.setViewportSize({ width: w, height: h });
    await seedAuth(page);
    const state = await mockApi(page, { recs: THREE_RECS });
    await page.goto('/home');
    await expect(eyebrow(page)).toHaveText('Signal 1 of 3');
    await page.evaluate(() => document.fonts.ready);

    // 1. The row is in normal flow, under the card.
    const card = (await page.locator('.deck-card').boundingBox())!;
    const row = (await page.locator('.action-row').boundingBox())!;
    const position = await page.locator('.action-row').evaluate((el) => getComputedStyle(el).position);
    expect(position).toBe('static');
    expect(row.y).toBeGreaterThanOrEqual(card.y + card.height);

    // 2. At 390x844 the whole card is on screen above the tab bar on first paint.
    if (h === 844) {
      const bar = (await page.locator('nav.tab-bar').boundingBox())!;
      expect(card.y + card.height).toBeLessThanOrEqual(bar.y);
      const chip = (await page.locator('.deck-chips li').nth(2).boundingBox())!;
      const chipText = await page.evaluate(
        ({ x, y }) => document.elementFromPoint(x, y)?.closest('li')?.textContent?.trim() ?? '',
        { x: chip.x + chip.width / 2, y: chip.y + chip.height / 2 },
      );
      expect(chipText.startsWith('Sentiment')).toBe(true);
    }

    // 3. Mis-tap: with Approve scrolled 10px under the bar top, the tab bar owns the tap.
    await page.evaluate(() => {
      const approve = document.querySelector('button.btn-approve')!.getBoundingClientRect();
      const bar = document.querySelector('nav.tab-bar')!.getBoundingClientRect();
      window.scrollBy(0, approve.top + approve.height / 2 - (bar.top + 10));
    });
    const approve = (await page.locator('button.btn-approve').boundingBox())!;
    const bar = (await page.locator('nav.tab-bar').boundingBox())!;
    const overlap = await page.evaluate(
      ({ x, y }) => {
        const hit = document.elementFromPoint(x, y);
        return { inBar: !!hit?.closest('nav.tab-bar'), inApprove: !!hit?.closest('button.btn-approve') };
      },
      { x: approve.x + approve.width / 2, y: bar.y + 10 },
    );
    expect(overlap).toEqual({ inBar: true, inApprove: false });
    const icon = (await page.locator('.tab-bar__center .tab-bar__icon').boundingBox())!;
    const circleHit = await page.evaluate(
      ({ x, y }) => document.elementFromPoint(x, y)?.closest('a')?.getAttribute('href') ?? null,
      { x: icon.x + icon.width / 2, y: icon.y + 4 },
    );
    expect(circleHit).toBe('/approvals');

    // 4. Reachable: one short scroll brings the row to the middle, Reject and Approve own their taps, and Approve only confirms.
    await page.locator('.action-row').evaluate((el) => el.scrollIntoView({ block: 'center' }));
    for (const sel of ['button.btn-reject', 'button.btn-approve']) {
      const box = (await page.locator(sel).boundingBox())!;
      const own = await page.evaluate(
        ({ sel, x, y }) => {
          const hit = document.elementFromPoint(x, y);
          const target = document.querySelector(sel);
          return !!hit && !!target && (hit === target || target.contains(hit));
        },
        { sel, x: box.x + box.width / 2, y: box.y + box.height / 2 },
      );
      expect(own, `${sel} center hit`).toBe(true);
    }
    await page.locator('button.btn-approve').click();
    await expect(page.getByText(CONFIRM_TEXT)).toBeVisible();
    expect(state.orderPosts).toEqual([]);
    expect(state.rejectPosts).toEqual([]);
    expect(state.unexpected).toEqual([]);
  });
}

test('deck keyboard shortcuts do nothing (D-03)', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');
  await expect(eyebrow(page)).toHaveText('Signal 1 of 3');

  await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur());
  for (const key of ['ArrowRight', 'ArrowLeft', 'Enter', 'Space', 'a', 'y', 'n']) {
    await page.keyboard.press(key);
  }

  await expect(eyebrow(page)).toHaveText('Signal 1 of 3');
  await expect(page.getByText(CONFIRM_TEXT)).toHaveCount(0);
  expect(state.orderPosts).toEqual([]);
  expect(state.rejectPosts).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test.describe('deck touch drag', () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true });

  test('deck drag across the card does nothing (D-01)', async ({ page }) => {
    await seedAuth(page);
    const state = await mockApi(page, { recs: THREE_RECS });
    await page.goto('/approvals');
    await expect(eyebrow(page)).toHaveText('Signal 1 of 3');

    const box = await page.locator('.deck-card').boundingBox();
    const cx = box!.x + box!.width / 2;
    const cy = box!.y + Math.min(box!.height / 2, 200);
    for (const dx of [200, -200]) {
      await page.mouse.move(cx, cy);
      await page.mouse.down();
      await page.mouse.move(cx + dx, cy, { steps: 12 });
      await page.mouse.up();
    }

    await expect(eyebrow(page)).toHaveText('Signal 1 of 3');
    await expect(page.getByText(CONFIRM_TEXT)).toHaveCount(0);
    expect(state.orderPosts).toEqual([]);
    expect(state.rejectPosts).toEqual([]);
    expect(state.unexpected).toEqual([]);
  });
});

// D-02 leave path: every other deck test runs under reduced motion (instant swap), so this
// describe runs the real 250ms exit and proves the advance still lands and sends nothing itself.
test.describe('deck motion allowed', () => {
  test.use({ reducedMotion: 'no-preference' });
  test.beforeEach(async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'no-preference' });
  });

  type LeavingProbe = { seen: boolean; animation: string };

  async function watchLeaving(page: Page) {
    await page.evaluate(() => {
      const w = window as unknown as { __leaving: LeavingProbe };
      w.__leaving = { seen: false, animation: '' };
      new MutationObserver(() => {
        const card = document.querySelector('article.deck-card--leaving');
        if (card && !w.__leaving.seen) {
          w.__leaving.seen = true;
          w.__leaving.animation = getComputedStyle(card.parentElement as Element).animationName;
        }
      }).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['class'] });
    });
  }
  const leavingInfo = (page: Page) =>
    page.evaluate(() => (window as unknown as { __leaving: LeavingProbe }).__leaving);

  test('deck advance animates when motion is allowed (D-02)', async ({ page }) => {
    await seedAuth(page);
    const state = await mockApi(page, { recs: THREE_RECS });
    await page.goto('/approvals');
    await expect(eyebrow(page)).toHaveText('Signal 1 of 3');

    await page.locator('button.btn-reject').click();
    await confirmBtn(page).click();
    await expect(page.locator('.outcome-badge')).toHaveText('Rejected');
    expect(state.rejectPosts).toHaveLength(1);

    await watchLeaving(page);
    await page.getByRole('button', { name: 'Next signal' }).click();
    await expect(eyebrow(page)).toHaveText('Signal 2 of 3');
    await expect(page.locator('.deck-card--leaving')).toHaveCount(0);

    const info = await leavingInfo(page);
    expect(info.seen).toBe(true);
    // Angular scopes keyframe names (_ngcontent-xxx_deckLeave).
    expect(info.animation).toMatch(/deckLeave$/);
    // The animation sent nothing: still exactly the one explicit, confirmed reject.
    expect(state.rejectPosts).toHaveLength(1);
    expect(state.orderPosts).toEqual([]);
    expect(state.unexpected).toEqual([]);
  });

  test('deck leave animation on an expired card sends no request at all (D-02)', async ({ page }) => {
    await seedAuth(page);
    const state = await mockApi(page, { recs: [EXPIRED_REC, ...THREE_RECS] });
    await page.goto('/approvals');
    await expect(eyebrow(page)).toHaveText('Signal 1 of 4');
    const before = state.requests.length;

    await watchLeaving(page);
    await page.getByRole('button', { name: 'Next signal' }).click();
    await expect(eyebrow(page)).toHaveText('Signal 2 of 4');
    await expect(page.locator('.deck-card--leaving')).toHaveCount(0);

    expect((await leavingInfo(page)).seen).toBe(true);
    expect(state.requests.slice(before)).toEqual([]);
    expect(state.orderPosts).toEqual([]);
    expect(state.rejectPosts).toEqual([]);
    expect(state.unexpected).toEqual([]);
  });
});

test('deck Analyze Now reloads and resets to Signal 1', async ({ page }) => {
  let calls = 0;
  await seedAuth(page);
  const state = await mockApi(page, {
    // The analyze mock also reads the fixture once, so only the first GET returns three recs.
    recs: () => (++calls === 1 ? THREE_RECS : THREE_RECS.slice(0, 2)),
  });
  await page.goto('/approvals');
  await expect(eyebrow(page)).toHaveText('Signal 1 of 3');

  await page.locator('button.btn-reject').click();
  await confirmBtn(page).click();
  await page.getByRole('button', { name: 'Next signal' }).click();
  await expect(eyebrow(page)).toHaveText('Signal 2 of 3');

  await page.locator('button:has-text("Analyze Now")').click();
  await expect(eyebrow(page)).toHaveText('Signal 1 of 2');
  expect(state.analyzePosts).toBe(1);
  expect(state.orderPosts).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('deck analyze error shows the recovery line', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, {
    recs: THREE_RECS,
    overrides: {
      'POST /api/recommendations/analyze': (route) =>
        route.fulfill({ status: 500, contentType: 'application/json', body: JSON.stringify({ error: 'boom' }) }),
    },
  });
  await page.goto('/approvals');
  await expect(eyebrow(page)).toHaveText('Signal 1 of 3');

  await page.locator('button:has-text("Analyze Now")').click();
  const alert = page.getByRole('alert').filter({ hasText: 'Analysis failed. Please try again.' });
  await expect(alert).toBeVisible();
  await expect(alert).toContainText('Tap Analyze Now to try again.');
  expect(state.orderPosts).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

// Hotfix CR-01: a held Enter key (keyboard auto-repeat) on Approve must never fall through into Confirm.
test('deck held Enter on Approve cannot confirm an order (CR-01)', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await page.locator('button.btn-approve').focus();
  // First press opens the confirm step; the repeats model keyboard auto-repeat while the key is held.
  await page.keyboard.press('Enter');
  await expect(page.getByText('You are about to place a market buy order for NVDA. Confirm?')).toBeVisible();
  for (let i = 0; i < 5; i++) {
    await page.keyboard.press('Enter');
  }
  await expect(page.locator('.confirm-text')).toBeFocused();
  expect(state.orderPosts).toHaveLength(0);
  await expect(confirmBtn(page)).toBeVisible();

  // A deliberate press on Confirm still works and places exactly one order.
  await confirmBtn(page).click();
  await expect(page.getByText('ID: ord-123')).toBeVisible();
  expect(state.orderPosts).toHaveLength(1);
  expect(state.unexpected).toEqual([]);
});

// Hotfix WR-02: a recommendation without reasoning must not crash the deck.
test('deck renders a recommendation with null reasoning (WR-02)', async ({ page }) => {
  await seedAuth(page);
  const recs = [{ ...THREE_RECS[0], reasoning: null as unknown as string }, THREE_RECS[1]];
  const state = await mockApi(page, { recs });
  await page.goto('/approvals');

  await expect(page.getByText('Signal 1 of 2')).toBeVisible();
  await expect(page.locator('button.btn-approve')).toBeVisible();
  await page.getByRole('button', { name: 'Tell me more' }).click();
  await expect(page.getByRole('button', { name: 'Show less' })).toBeVisible();
  expect(state.unexpected).toEqual([]);
});

// Hotfix WR-01: a fast double press on Confirm for a reject sends exactly one reject.
test('deck double Confirm on Reject sends one reject (WR-01)', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');

  await page.locator('button.btn-reject').click();
  await confirmBtn(page).dblclick();
  await expect(page.getByRole('button', { name: 'Next signal' })).toBeVisible();
  expect(state.rejectPosts).toHaveLength(1);
  expect(state.orderPosts).toHaveLength(0);
  expect(state.unexpected).toEqual([]);
});
