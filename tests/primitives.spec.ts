// Computed-style contract tests for the global K primitives in frontend/src/styles.scss (Phase 7).
// Fully mocked, no backend. Run: PW_PORT=4201 npx playwright test tests/primitives.spec.ts
import { test, expect, Page } from '@playwright/test';
import { mockApi } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce' });
// Playwright 1.62 here does not apply the reducedMotion context option to matchMedia (measured), so emulate it explicitly.
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

const FIXTURE_HTML = `
<div id="prim-fixture" style="display:flex;flex-direction:column;align-items:flex-start;gap:16px;padding:16px">
  <button id="p-green" class="btn-primary">Green primary</button>
  <div class="card" id="p-card"><button id="p-card-btn" class="btn-primary">Card primary</button></div>
  <button id="p-sm" class="btn-primary btn-primary--sm">Small</button>
  <button id="p-dis" class="btn-primary" disabled>Disabled</button>
  <button id="p-sec" class="btn-secondary">Secondary</button>
  <button id="p-ghost" class="btn-ghost">Ghost</button>
  <button id="p-link" class="btn-link">Link</button>
  <button id="p-danger" class="btn-danger">Danger</button>
  <span id="p-chip" class="chip chip--loss">Loss</span>
  <div id="p-alert" class="alert alert--error">Error</div>
  <div class="form-field card" id="p-field"><label for="p-input">Label</label><input id="p-input" /></div>
  <button id="p-approve" class="btn-round btn-round--approve"><span class="sr-only" id="p-sr">Approve</span>A</button>
  <button id="p-reject" class="btn-round btn-round--reject"><span class="sr-only">Reject</span>R</button>
  <span id="p-spinner" class="spinner"></span>
  <div id="p-fade" class="fade-in-up">Fade</div>
  <div class="stack-wrap" id="p-wrap"><div class="card stack" id="p-stack">Stack</div></div>
</div>`;

async function setup(page: Page, width = 1440, height = 900) {
  await page.setViewportSize({ width, height });
  const state = await mockApi(page);
  await page.goto('/login');
  await page.evaluate((html) => {
    document.body.insertAdjacentHTML('beforeend', html);
  }, FIXTURE_HTML);
  return state;
}

function style(page: Page, selector: string, prop: string): Promise<string> {
  return page.evaluate(
    ([sel, p]) => getComputedStyle(document.querySelector(sel) as Element).getPropertyValue(p),
    [selector, prop] as [string, string]
  );
}

function size(page: Page, selector: string): Promise<{ width: number; height: number }> {
  return page.evaluate((sel) => {
    const r = (document.querySelector(sel) as Element).getBoundingClientRect();
    return { width: r.width, height: r.height };
  }, selector);
}

test('primitive primary button on green: yellow fill, 48px, weight 800, no inset border', async ({ page }) => {
  await setup(page);
  expect(await style(page, '#p-green', 'background-color')).toBe('rgb(253, 230, 138)');
  expect((await size(page, '#p-green')).height).toBeGreaterThanOrEqual(48);
  expect(await style(page, '#p-green', 'box-shadow')).not.toContain('inset');
  expect(await style(page, '#p-green', 'font-weight')).toBe('800');
});

test('primitive primary button on cream carries the D4 green-900 inset border', async ({ page }) => {
  await setup(page);
  const shadow = await style(page, '#p-card-btn', 'box-shadow');
  expect(shadow).toContain('inset');
  expect(shadow).toContain('rgb(11, 61, 46)');
});

test('primitive small primary is 44px', async ({ page }) => {
  await setup(page);
  expect((await size(page, '#p-sm')).height).toBe(44);
});

test('primitive disabled button is half opacity with not-allowed cursor', async ({ page }) => {
  await setup(page);
  expect(await style(page, '#p-dis', 'opacity')).toBe('0.5');
  expect(await style(page, '#p-dis', 'cursor')).toBe('not-allowed');
});

test('primitive control classes are at least 44px on both axes', async ({ page }) => {
  await setup(page);
  for (const id of ['#p-green', '#p-sm', '#p-sec', '#p-ghost', '#p-link', '#p-danger']) {
    const s = await size(page, id);
    expect(s.width, `${id} width`).toBeGreaterThanOrEqual(44);
    expect(s.height, `${id} height`).toBeGreaterThanOrEqual(44);
  }
});

test('primitive chip--loss uses the loss token', async ({ page }) => {
  await setup(page);
  expect(await style(page, '#p-chip', 'color')).toBe('rgb(159, 18, 57)');
});

test('primitive alert--error has a 2px loss border', async ({ page }) => {
  await setup(page);
  expect(await style(page, '#p-alert', 'border-top-width')).toBe('2px');
  expect(await style(page, '#p-alert', 'border-top-color')).toBe('rgb(159, 18, 57)');
});

test('primitive field input is 48px tall with a 2px border', async ({ page }) => {
  await setup(page);
  expect((await size(page, '#p-input')).height).toBe(48);
  expect(await style(page, '#p-input', 'border-top-width')).toBe('2px');
});

test('primitive round buttons are 92/76 on desktop', async ({ page }) => {
  await setup(page, 1440, 900);
  expect(await size(page, '#p-approve')).toEqual({ width: 92, height: 92 });
  expect(await size(page, '#p-reject')).toEqual({ width: 76, height: 76 });
});

test('primitive round buttons are 88/72 on phone', async ({ page }) => {
  await setup(page, 390, 844);
  expect(await size(page, '#p-approve')).toEqual({ width: 88, height: 88 });
  expect(await size(page, '#p-reject')).toEqual({ width: 72, height: 72 });
});

test('primitive sr-only is visually hidden', async ({ page }) => {
  await setup(page);
  expect(await style(page, '#p-sr', 'width')).toBe('1px');
});

test('primitive focus ring is green-900 on cream and yellow on green', async ({ page }) => {
  await setup(page);

  // Cream: the button inside .card
  await page.locator('#p-card-btn').focus();
  await page.keyboard.press('Tab');
  await page.keyboard.press('Shift+Tab');
  expect(await page.evaluate(() => document.activeElement?.id)).toBe('p-card-btn');
  expect(await style(page, '#p-card-btn', 'outline-color')).toBe('rgb(11, 61, 46)');
  expect(await style(page, '#p-card-btn', 'outline-width')).toBe('3px');

  // Green: the bare primary
  await page.locator('#p-green').focus();
  await page.keyboard.press('Tab');
  await page.keyboard.press('Shift+Tab');
  expect(await page.evaluate(() => document.activeElement?.id)).toBe('p-green');
  expect(await style(page, '#p-green', 'outline-color')).toBe('rgb(253, 230, 138)');
});

test('primitive stack layers cause no horizontal overflow at 360', async ({ page }) => {
  await setup(page, 360, 640);
  await page.evaluate(() => {
    const root = document.querySelector('app-root') as HTMLElement | null;
    if (root) root.style.display = 'none';
  });
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow).toBeLessThanOrEqual(0);
});

test('primitive spinner keeps spinning under reduced motion; fade-in does not animate', async ({ page }) => {
  await setup(page);
  expect(await style(page, '#p-spinner', 'animation-name')).toBe('spin');
  expect(await style(page, '#p-spinner', 'animation-duration')).toBe('0.8s');
  const fade = parseFloat(await style(page, '#p-fade', 'animation-duration'));
  expect(fade).toBeLessThan(0.001);
});
