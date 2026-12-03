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
