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

const TRIGGER = 'button[aria-label="Account menu"]';

test('shell account menu @390', async ({ page }) => {
  const state = await signedIn(page, 390, 844);
  await page.goto('/home');

  const trigger = page.locator(TRIGGER);
  const menu = page.locator('[role="menu"]');
  await expect(trigger).toHaveAttribute('aria-haspopup', 'menu');
  await expect(trigger).toHaveAttribute('aria-expanded', 'false');
  const box = await trigger.boundingBox();
  expect(box!.width).toBeGreaterThanOrEqual(44);
  expect(box!.height).toBeGreaterThanOrEqual(44);

  // Opens with Analytics, Learn, Settings and Logout
  await trigger.click();
  await expect(trigger).toHaveAttribute('aria-expanded', 'true');
  await expect(menu).toBeVisible();
  await expect(menu.locator('[role="menuitem"]')).toContainText(['Analytics', 'Learn', 'Settings', 'Logout']);

  // Escape closes it and returns focus to the trigger
  await page.keyboard.press('Escape');
  await expect(menu).toHaveCount(0);
  await expect(trigger).toHaveAttribute('aria-expanded', 'false');
  await expect(trigger).toBeFocused();

  // Outside click closes it
  await trigger.click();
  await expect(menu).toBeVisible();
  await page.locator('header.app-header').click({ position: { x: 200, y: 6 } });
  await expect(menu).toHaveCount(0);
  await expect(trigger).toHaveAttribute('aria-expanded', 'false');

  // Navigating closes it
  await trigger.click();
  await menu.locator('a', { hasText: 'Settings' }).click();
  await expect(page).toHaveURL(/\/settings$/);
  await expect(menu).toHaveCount(0);
  await expect(trigger).toHaveAttribute('aria-expanded', 'false');

  expect(state.unexpected).toEqual([]);
});

test('shell account menu @1440', async ({ page }) => {
  const state = await signedIn(page, 1440, 900);
  await page.goto('/home');

  const trigger = page.locator(TRIGGER);
  const menu = page.locator('[role="menu"]');
  await trigger.click();
  await expect(menu).toBeVisible();
  await expect(menu.locator('[role="menuitem"]')).toHaveText(['Settings', 'Logout']);
  await expect(menu.getByText('Analytics')).toHaveCount(0);
  await expect(menu.getByText('Learn')).toHaveCount(0);

  await menu.locator('button', { hasText: 'Logout' }).click();
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.locator('nav.tab-bar')).toHaveCount(0);

  expect(state.unexpected).toEqual([]);
});

test('shell search no-match @1440', async ({ page }) => {
  const state = await signedIn(page, 1440, 900);
  await page.goto('/home');

  const input = page.locator('.header-search input');
  await input.fill('ZZZZ');
  const empty = page.locator('.header-search [role="status"]');
  await expect(empty).toBeVisible();
  await expect(empty).toHaveText('No stocks match “ZZZZ”.');

  await input.fill('');
  await expect(empty).toHaveCount(0);
  await input.fill('NV');
  await expect(page.locator('.header-search .search-item', { hasText: 'NVDA' })).toBeVisible();
  await expect(empty).toHaveCount(0);

  expect(state.unexpected).toEqual([]);
});

test('shell footer', async ({ page }) => {
  const state = await signedIn(page, 1440, 900);
  await page.goto('/home');

  const footer = page.locator('footer.app-footer');
  const credit = footer.locator('a', { hasText: 'GalaxyLabs' });
  await expect(credit).toHaveAttribute('href', 'https://galaxylabs.net');
  await expect(credit).toHaveAttribute('target', '_blank');
  expect(await credit.getAttribute('rel')).toContain('noopener');
  for (const name of ['Privacy Policy', 'Terms of Service', 'Disclaimer']) {
    await expect(footer.locator('a', { hasText: name })).toBeVisible();
  }

  expect(state.unexpected).toEqual([]);
});

// G-07-2: the Approvals center tab is a 56x56 circle raised above the bar (UI-SPEC line 288), on the route that embeds the deck.
for (const [w, h] of [
  [360, 640],
  [390, 844],
] as const) {
  test(`shell raised Approvals tab @${w}x${h}`, async ({ page }) => {
    const state = await signedIn(page, w, h);
    await page.goto('/home');
    await expect(page.locator('nav.tab-bar')).toBeVisible();
    await page.evaluate(() => document.fonts.ready);

    const icon = (await page.locator('.tab-bar__center .tab-bar__icon').boundingBox())!;
    const bar = (await page.locator('nav.tab-bar').boundingBox())!;
    expect(icon).not.toBeNull();
    expect(bar).not.toBeNull();
    expect(icon.width).toBeCloseTo(56, 0);
    expect(icon.height).toBeCloseTo(56, 0);
    // 15px above the bar's outer border edge (16px above its padding edge).
    expect(icon.y).toBeLessThanOrEqual(bar.y - 14.5);

    // The raised part of the circle is tappable and resolves to the Approvals link.
    const hit = await page.evaluate(
      ({ x, y }) => document.elementFromPoint(x, y)?.closest('a')?.getAttribute('href') ?? null,
      { x: icon.x + icon.width / 2, y: icon.y + 4 },
    );
    expect(hit).toBe('/approvals');

    // Labels still share one top, and every tab link keeps its 48px height.
    const tops = await page.locator('nav.tab-bar .tab-bar__label').evaluateAll((els) => els.map((e) => e.getBoundingClientRect().top));
    expect(tops).toHaveLength(5);
    expect(Math.max(...tops) - Math.min(...tops)).toBeLessThanOrEqual(1);
    for (const height of await page.locator('nav.tab-bar a').evaluateAll((els) => els.map((e) => e.getBoundingClientRect().height))) {
      expect(height).toBeGreaterThanOrEqual(48);
    }

    // When the embedded deck's row is on screen it clears the raised circle (the Home row is in flow on phone since G-07-UI-1).
    const rowLoc = page.locator('.action-row').first();
    if (await rowLoc.isVisible()) {
      const row = (await rowLoc.boundingBox())!;
      const innerHeight = await page.evaluate(() => window.innerHeight);
      if (row.y + row.height <= innerHeight) {
        expect(row.y + row.height).toBeLessThanOrEqual(icon.y);
      }
    }

    expect(state.unexpected).toEqual([]);
  });
}

// G-07-UI-2: the raised center tab shows a deck glyph, so the in-deck Approve holds the only check on screen (plan 07-17).
for (const [w, h] of [
  [360, 640],
  [390, 844],
] as const) {
  test(`shell center tab shows a deck glyph, not the Approve check @${w}x${h} (G-07-UI-2)`, async ({ page }) => {
    const state = await signedIn(page, w, h);
    await page.goto('/approvals');
    await expect(page.locator('.deck-eyebrow')).toHaveText('Signal 1 of 3');
    await page.evaluate(() => document.fonts.ready);

    // Read the Approve check path at runtime; never hard-code it.
    const checkD = await page.locator('button.btn-approve svg path').getAttribute('d');
    expect(checkD).not.toBeNull();

    // The center tab icon is one svg with a rect (the front card), and none of its paths is the check.
    const tabSvg = page.locator('.tab-bar__center .tab-bar__icon svg');
    await expect(tabSvg).toHaveCount(1);
    expect(await tabSvg.locator('rect').count()).toBeGreaterThanOrEqual(1);
    const tabPathDs = await tabSvg.locator('path').evaluateAll((els) => els.map((e) => e.getAttribute('d')));
    expect(tabPathDs).not.toContain(checkD);

    // Exactly one check glyph is on screen, and it belongs to Approve.
    const owners = await page.evaluate((d) => {
      return Array.from(document.querySelectorAll('svg path'))
        .filter((p) => p.getAttribute('d') === d)
        .filter((p) => {
          const r = p.getBoundingClientRect();
          return r.width > 0 && r.right > 0 && r.bottom > 0 && r.left < window.innerWidth && r.top < window.innerHeight;
        })
        .map((p) => (p.closest('button.btn-approve') ? 'approve' : (p.closest('a')?.getAttribute('href') ?? 'other')));
    }, checkD);
    expect(owners).toEqual(['approve']);

    // The tab is still the current page link, and its circle is still 56x56.
    const link = page.locator('nav.tab-bar').getByRole('link', { name: 'Approvals' });
    await expect(link).toBeVisible();
    await expect(link).toHaveAttribute('aria-current', 'page');
    const icon = (await page.locator('.tab-bar__center .tab-bar__icon').boundingBox())!;
    expect(icon.width).toBeCloseTo(56, 0);
    expect(icon.height).toBeCloseTo(56, 0);

    // D-01: Approve only opens the confirmation and sends nothing.
    await page.locator('button.btn-approve').click();
    await expect(page.getByText(/You are about to place|Reject this recommendation for/)).toBeVisible();
    expect(state.orderPosts).toEqual([]);
    expect(state.rejectPosts).toEqual([]);
    expect(state.unexpected).toEqual([]);
  });
}
