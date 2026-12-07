// Phase 7 plan 07-15 (gap G-07-1): the Bricolage Grotesque web font swap must not visibly move the
// hero tickers or the desktop nav. The fallback stack carries metric-matched local faces
// ('Bricolage Fallback' for text, 'Bricolage Fallback Display' for the 800 hero tickers).
//
// Run: PW_PORT=4215 npx playwright test tests/font-fallback.spec.ts
// Network: needs fonts.googleapis.com (CSS) and fonts.gstatic.com (woff2), the same hosts the app
// already loads Bricolage from. fonts.gstatic.com requests are held until the fallback state has been
// measured, then released. The test skips with a stated reason when the font host is unreachable or
// local Arial is missing; on the Windows dev machine a skip counts as a failure of the plan.
// Tolerances (5% width, 2px baseline, 0.5px box height, 2px nav) were measured on Chromium / Windows only.
import { test, expect, Page } from '@playwright/test';
import { seedAuth, mockApi, THREE_RECS } from './helpers/mock-api';

test.use({ reducedMotion: 'reduce' });
test.beforeEach(async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

interface Snapshot {
  textW: number;
  baseline: number;
  boxH: number;
  navLeft: number | null;
}

interface SwapOptions {
  route: string;
  tickerSel: string;
  navSel?: string;
  signedIn: boolean;
}

interface SwapResult {
  widthPct: number;
  baselineDelta: number;
  boxHDelta: number;
  navDx: number | null;
  fb: Snapshot;
  br: Snapshot;
  unexpected: string[];
}

/** Measures the ticker (text width, baseline, box height) and the nav left edge in the current font state. */
async function snapshot(page: Page, tickerSel: string, navSel: string | undefined): Promise<Snapshot> {
  return page.evaluate(
    ({ tickerSel, navSel }) => {
      const el = document.querySelector(tickerSel) as HTMLElement;
      let probe = el.querySelector('[data-baseline-probe]') as HTMLElement | null;
      if (!probe) {
        probe = document.createElement('span');
        probe.setAttribute('data-baseline-probe', '');
        probe.style.cssText = 'display:inline-block;width:0;height:0;vertical-align:baseline;';
        el.appendChild(probe);
      }
      const range = document.createRange();
      range.selectNodeContents(el);
      const box = el.getBoundingClientRect();
      let navLeft: number | null = null;
      if (navSel) {
        const nav = document.querySelector(navSel) as HTMLElement | null;
        if (nav) {
          const r = nav.getBoundingClientRect();
          if (r.width > 0 && getComputedStyle(nav).display !== 'none') navLeft = r.left;
        }
      }
      return {
        textW: range.getBoundingClientRect().width,
        baseline: probe.getBoundingClientRect().top - box.top,
        boxH: box.height,
        navLeft,
      };
    },
    { tickerSel, navSel },
  );
}

/** Statuses of the FontFace objects whose family (quotes stripped) satisfies the predicate. */
async function faceStatuses(page: Page, family: 'bricolage' | 'fallback'): Promise<string[]> {
  return page.evaluate((family) => {
    const strip = (s: string) => s.replace(/["']/g, '');
    return Array.from(document.fonts)
      .filter((f) => {
        const name = strip(f.family);
        return family === 'bricolage' ? name === 'Bricolage Grotesque' : name.startsWith('Bricolage Fallback');
      })
      .map((f) => f.status);
  }, family);
}

async function rafTicks(page: Page, n: number): Promise<void> {
  await page.evaluate(
    (n) =>
      new Promise<void>((resolve) => {
        const step = (left: number) => (left <= 0 ? resolve() : requestAnimationFrame(() => step(left - 1)));
        step(n);
      }),
    n,
  );
}

/**
 * Holds fonts.gstatic.com, measures the fallback state (proving Bricolage is still loading), releases
 * the hold, waits for Bricolage to load, measures again and returns the deltas.
 */
async function measureSwap(page: Page, opts: SwapOptions): Promise<SwapResult> {
  if (opts.signedIn) await seedAuth(page);
  const state = await mockApi(page, { recs: THREE_RECS });

  let release!: () => void;
  const gate = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route('**/fonts.gstatic.com/**', async (route) => {
    await gate;
    try {
      await route.continue();
    } catch {
      // page closed or request already aborted
    }
  });

  try {
    await page.goto(opts.route, { waitUntil: 'domcontentloaded' });
    const ticker = page.locator(opts.tickerSel).first();
    await expect(ticker).toBeVisible();
    await expect(ticker).toHaveText(/NVDA/);

    // Non-vacuous guard: Bricolage must still be loading, so what we measure next is the fallback.
    await expect
      .poll(async () => (await faceStatuses(page, 'bricolage')).includes('loading'), { timeout: 10000 })
      .toBe(true);
    expect(await faceStatuses(page, 'bricolage')).not.toContain('loaded');

    // Arial guard: local() fallback faces that cannot load mean there is nothing to measure here.
    await expect
      .poll(async () => (await faceStatuses(page, 'fallback')).includes('loading'), { timeout: 5000 })
      .toBe(false);
    if ((await faceStatuses(page, 'fallback')).includes('error')) {
      test.skip(true, 'local Arial / Arial Bold is not installed; Bricolage Fallback faces cannot load here');
    }

    await rafTicks(page, 2);
    const fb = await snapshot(page, opts.tickerSel, opts.navSel);

    release();
    try {
      await page.waitForFunction(
        () => {
          const faces = Array.from(document.fonts).filter(
            (f) => f.family.replace(/["']/g, '') === 'Bricolage Grotesque',
          );
          return faces.length > 0 && faces.every((f) => f.status !== 'loading');
        },
        undefined,
        { timeout: 20000 },
      );
    } catch {
      test.skip(true, 'fonts.gstatic.com unreachable; swap cannot be measured');
    }
    if (!(await faceStatuses(page, 'bricolage')).includes('loaded')) {
      test.skip(true, 'fonts.gstatic.com unreachable; swap cannot be measured');
    }
    expect(await page.evaluate(() => document.fonts.check('800 16px "Bricolage Grotesque"', 'NVDA'))).toBe(true);
    await page.evaluate(() => document.fonts.ready.then(() => undefined));
    await rafTicks(page, 2);
    const br = await snapshot(page, opts.tickerSel, opts.navSel);

    const result: SwapResult = {
      widthPct: ((fb.textW - br.textW) / br.textW) * 100,
      baselineDelta: br.baseline - fb.baseline,
      boxHDelta: br.boxH - fb.boxH,
      navDx: fb.navLeft !== null && br.navLeft !== null ? br.navLeft - fb.navLeft : null,
      fb,
      br,
      unexpected: state.unexpected,
    };
    test.info().annotations.push({
      type: 'swap-metrics',
      description: JSON.stringify({
        widthPct: +result.widthPct.toFixed(2),
        baselineDelta: +result.baselineDelta.toFixed(2),
        boxHDelta: +result.boxHDelta.toFixed(2),
        navDx: result.navDx === null ? null : +result.navDx.toFixed(2),
        fbW: +fb.textW.toFixed(2),
        brW: +br.textW.toFixed(2),
      }),
    });
    return result;
  } finally {
    release();
  }
}

test('font swap keeps the deck ticker and nav still @1440 (G-07-1)', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const r = await measureSwap(page, {
    route: '/approvals',
    tickerSel: '.deck-ticker',
    navSel: 'nav.nav-links.desktop-nav',
    signedIn: true,
  });
  expect(Math.abs(r.widthPct), `ticker width change ${r.widthPct.toFixed(2)}%`).toBeLessThanOrEqual(5);
  expect(Math.abs(r.baselineDelta), `baseline moved ${r.baselineDelta.toFixed(2)}px`).toBeLessThanOrEqual(2);
  expect(Math.abs(r.boxHDelta), `box height moved ${r.boxHDelta.toFixed(2)}px`).toBeLessThanOrEqual(0.5);
  expect(r.navDx, 'desktop nav must be measurable at 1440').not.toBeNull();
  expect(Math.abs(r.navDx as number), `nav moved ${(r.navDx ?? 0).toFixed(2)}px`).toBeLessThanOrEqual(2);
  expect(r.unexpected).toEqual([]);
});

test('font swap keeps the deck ticker still @390 (G-07-1)', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const r = await measureSwap(page, { route: '/approvals', tickerSel: '.deck-ticker', signedIn: true });
  expect(Math.abs(r.widthPct), `ticker width change ${r.widthPct.toFixed(2)}%`).toBeLessThanOrEqual(5);
  expect(Math.abs(r.baselineDelta), `baseline moved ${r.baselineDelta.toFixed(2)}px`).toBeLessThanOrEqual(2);
  expect(Math.abs(r.boxHDelta), `box height moved ${r.boxHDelta.toFixed(2)}px`).toBeLessThanOrEqual(0.5);
  expect(r.unexpected).toEqual([]);
});

test('font swap keeps the landing sample ticker still @1440 (G-07-1)', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  const r = await measureSwap(page, {
    route: '/',
    tickerSel: '.sample-ticker',
    navSel: 'nav.nav-links.desktop-nav',
    signedIn: false,
  });
  expect(Math.abs(r.widthPct), `ticker width change ${r.widthPct.toFixed(2)}%`).toBeLessThanOrEqual(5);
  expect(Math.abs(r.baselineDelta), `baseline moved ${r.baselineDelta.toFixed(2)}px`).toBeLessThanOrEqual(2);
  expect(Math.abs(r.boxHDelta), `box height moved ${r.boxHDelta.toFixed(2)}px`).toBeLessThanOrEqual(0.5);
  if (r.navDx !== null) {
    expect(Math.abs(r.navDx), `nav moved ${r.navDx.toFixed(2)}px`).toBeLessThanOrEqual(2);
  }
  expect(r.unexpected).toEqual([]);
});
