// Phase 7 (D-14): automated accessibility gate. axe-core runs against every route and overlay state.
// The harness self-tests are green now; route and overlay scans go green as later plans restyle each screen.
// No axe rule is disabled and no app markup is excluded from any scan.
import { test, expect, Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { seedAuth, mockApi, THREE_RECS, ONE_REC } from './helpers/mock-api';

// Reduced motion plus fonts-ready keep mid-animation blended colors from producing false contrast results.
// (Playwright 1.62 does not always reach matchMedia through test.use, so each test also calls emulateMedia.)
test.use({ reducedMotion: 'reduce' });

/** Run axe with WCAG 2.0/2.1 A and AA tags; return serious and critical violations as `${id}:${nodeCount}`. */
async function scan(page: Page): Promise<string[]> {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.waitForLoadState('networkidle');
  await page.evaluate(() => document.fonts.ready.then(() => undefined));
  const results = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
    .analyze();
  return results.violations
    .filter((v) => v.impact === 'serious' || v.impact === 'critical')
    .map((v) => `${v.id}:${v.nodes.length}`);
}

async function open(page: Page, width: number, height: number): Promise<void> {
  await page.setViewportSize({ width, height });
  await page.emulateMedia({ reducedMotion: 'reduce' });
}

// ── Harness self-tests ──

test('a11y harness self-test: detects violations', async ({ page }) => {
  await page.setContent(
    '<html lang="en"><head><title>bad</title></head><body><main><h1>bad</h1><button></button><img src="x.png"></main></body></html>',
  );
  const found = await scan(page);
  expect(found.some((f) => f.startsWith('button-name'))).toBe(true);
  expect(found.some((f) => f.startsWith('image-alt'))).toBe(true);
});

test('a11y harness self-test: clean page passes', async ({ page }) => {
  await page.setContent(
    '<html lang="en"><head><title>ok</title></head><body><main><h1>ok</h1><button>Go</button></main></body></html>',
  );
  expect(await scan(page)).toEqual([]);
});

// ── Route scans: every route at 390 and 1440 ──

const PUBLIC_ROUTES = ['/', '/features', '/ai-engine', '/metrics', '/login', '/register'];
const AUTH_ROUTES = ['/home', '/approvals', '/analytics', '/news', '/trading', '/portfolio', '/settings', '/learn'];
const VIEWPORTS = [
  { width: 390, height: 844 },
  { width: 1440, height: 900 },
];

for (const { width, height } of VIEWPORTS) {
  for (const route of [...PUBLIC_ROUTES, ...AUTH_ROUTES]) {
    test(`a11y ${route} @${width}`, async ({ page }) => {
      await open(page, width, height);
      if (AUTH_ROUTES.includes(route)) await seedAuth(page);
      const state = await mockApi(page, { recs: THREE_RECS });
      await page.goto(route);
      expect(await scan(page)).toEqual([]);
      expect(state.unexpected).toEqual([]);
    });
  }
}

// ── Overlay scans (selectors come from the UI-SPEC contract that later plans implement) ──

test('a11y overlay account-menu', async ({ page }) => {
  await open(page, 390, 844);
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/home');
  await page.locator('button[aria-label="Account menu"]').click();
  await page.locator('[role="menu"]').waitFor();
  expect(await scan(page)).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('a11y overlay watchlist-modal', async ({ page }) => {
  await open(page, 1440, 900);
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/home');
  await page.locator('button:has-text("Configure Watchlist")').click();
  await page.locator('[role="dialog"]').waitFor();
  expect(await scan(page)).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('a11y overlay deck-expanded', async ({ page }) => {
  await open(page, 1440, 900);
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');
  await page.locator('button:has-text("Tell me more")').first().click();
  await page.locator('button:has-text("Show less")').first().waitFor();
  expect(await scan(page)).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('a11y overlay deck-confirming', async ({ page }) => {
  await open(page, 1440, 900);
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/approvals');
  await page.locator('button.btn-approve').first().click();
  await page.locator('button:has-text("Confirm")').first().waitFor();
  // Confirm is deliberately NOT clicked: an approve is never sent from an a11y scan.
  expect(await scan(page)).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('a11y overlay deck-done', async ({ page }) => {
  await open(page, 1440, 900);
  await seedAuth(page);
  const state = await mockApi(page, { recs: ONE_REC });
  await page.goto('/approvals');
  await page.locator('button.btn-reject').first().click();
  await page.locator('button:has-text("Confirm")').first().click(); // mocked reject only
  await page.locator('button:has-text("Finish")').first().click();
  await page.locator('text=Done.').first().waitFor();
  expect(await scan(page)).toEqual([]);
  expect(state.unexpected).toEqual([]);
});

test('a11y overlay landing-menu', async ({ page }) => {
  await open(page, 390, 844);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/');
  await page.locator('button[aria-label="Toggle menu"]').click();
  // Opened menu: the current .lp-mobile-menu, or the UI-SPEC popover card once the landing plan restyles it.
  await page.locator('.lp-mobile-menu, [role="menu"]').first().waitFor();
  expect(await scan(page)).toEqual([]);
  expect(state.unexpected).toEqual([]);
});
