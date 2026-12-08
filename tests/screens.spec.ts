// Phase 7 screenshot, overflow and foundation-token pass (D-13). Fully mocked: no backend needed.
// Run: PW_PORT=4201 npx playwright test tests/screens.spec.ts
import { test, expect } from '@playwright/test';
import { seedAuth, mockApi, THREE_RECS } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce' });
// Playwright 1.62 here does not apply the reducedMotion context option to matchMedia (measured), so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

const PUBLIC_ROUTES = ['/', '/features', '/ai-engine', '/metrics', '/login', '/register'];
const AUTHED_ROUTES = ['/home', '/approvals', '/analytics', '/news', '/trading', '/portfolio', '/settings', '/learn'];
const ROUTES = [...PUBLIC_ROUTES, ...AUTHED_ROUTES];

test('foundation tokens on a signed-in page', async ({ page }) => {
  await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto('/home');
  await page.evaluate(() => document.fonts.ready);

  const body = await page.evaluate(() => {
    const cs = getComputedStyle(document.body);
    return { bg: cs.backgroundColor, color: cs.color, font: cs.fontFamily };
  });
  expect(body.bg).toBe('rgb(11, 61, 46)');
  expect(body.color).toBe('rgb(255, 248, 236)');
  expect(body.font).toMatch(/^"?Bricolage Grotesque"?/);

  const accent = await page.evaluate(() =>
    getComputedStyle(document.documentElement).getPropertyValue('--accent').trim().toLowerCase()
  );
  expect(accent).toBe('#fde68a');
  expect(state.unexpected).toEqual([]);
});

test('foundation tokens on a public page', async ({ page }) => {
  const state = await mockApi(page);
  await page.goto('/login');
  const bg = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);
  expect(bg).toBe('rgb(11, 61, 46)');
  await expect(page).toHaveTitle(/stockr/i);
  expect(state.unexpected).toEqual([]);
});

function slugFor(route: string): string {
  return route === '/' ? 'landing' : route.replace(/^\//, '');
}

async function openRoute(page: import('@playwright/test').Page, route: string, width: number, height: number) {
  await page.setViewportSize({ width, height });
  if (AUTHED_ROUTES.includes(route)) await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });
  await page.goto(route);
  await page.waitForLoadState('networkidle');
  await page.evaluate(() => document.fonts.ready);
  return state;
}

async function horizontalOverflow(page: import('@playwright/test').Page): Promise<number> {
  return page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
}

// Screenshots at the two review widths. Route tests turn green as later plans restyle each page.
for (const width of [390, 1440]) {
  const height = width === 390 ? 844 : 900;
  for (const route of ROUTES) {
    test(`screens ${route} @${width}`, async ({ page }) => {
      const state = await openRoute(page, route, width, height);
      await page.screenshot({
        path: `tests/screenshots/phase-07/${slugFor(route)}-${width}.png`,
        fullPage: true,
      });
      expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0);
      expect(state.unexpected).toEqual([]);
    });
  }
}

// Overflow-only sweep at the remaining UI-SPEC widths.
const OVERFLOW_VIEWPORTS: Array<[number, number]> = [
  [360, 640],
  [768, 1024],
  [1024, 768],
];
for (const [width, height] of OVERFLOW_VIEWPORTS) {
  for (const route of ROUTES) {
    test(`overflow ${route} @${width}`, async ({ page }) => {
      const state = await openRoute(page, route, width, height);
      expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0);
      expect(state.unexpected).toEqual([]);
    });
  }
}
