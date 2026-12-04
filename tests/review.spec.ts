// Phase 7 plan 07-11 (D-15, D-16): mocked review harness. Opens the signed-in app against the Playwright
// mocks so every screen can be clicked through locally with no backend and no possible real order.
// Skipped unless STOCKR_REVIEW=1, so it never runs in a normal suite pass.
//
// Run (headed, pauses so you can click around; close the Playwright Inspector to finish):
//   Git Bash:    STOCKR_REVIEW=1 PW_PORT=4211 npx playwright test tests/review.spec.ts --headed
//   PowerShell:  $env:STOCKR_REVIEW='1'; $env:PW_PORT='4211'; npx playwright test tests/review.spec.ts --headed
// Phone size: add STOCKR_REVIEW_DEVICE=phone (390x844, touch). Default is desktop 1440x900.
// Headless smoke check (no pause): add STOCKR_REVIEW_NO_PAUSE=1.
//
// Safety: this harness never contacts a real API. The mock aborts and records every unmocked non-GET and every
// request to the production host; Approve is fulfilled locally with the fake id REVIEW-ONLY-0001.
import { test, expect } from '@playwright/test';
import { seedAuth, mockApi, THREE_RECS, EXPIRED_REC } from './helpers/mock-api';

const REVIEW_ON = process.env['STOCKR_REVIEW'] === '1';
const PHONE = process.env['STOCKR_REVIEW_DEVICE'] === 'phone';
const NO_PAUSE = process.env['STOCKR_REVIEW_NO_PAUSE'] === '1';

// Normal motion on purpose: the reviewer should see the D-02 animation.
test.use(
  PHONE
    ? { viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true }
    : { viewport: { width: 1440, height: 900 } },
);

test('review signed-in app with mocks', async ({ page }) => {
  test.skip(!REVIEW_ON, 'set STOCKR_REVIEW=1 to open the mocked review browser');
  test.setTimeout(0);

  await seedAuth(page);
  const state = await mockApi(page, {
    recs: [...THREE_RECS, EXPIRED_REC],
    approve: async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ orderId: 'REVIEW-ONLY-0001' }),
      });
    },
  });

  await page.goto('/home');
  await expect(page.getByText('Signal 1 of 4')).toBeVisible();

  if (NO_PAUSE) {
    expect(state.unexpected).toEqual([]);
    return;
  }

  // Mocks stay installed while the Inspector is open: click through every route.
  await page.pause();
});
