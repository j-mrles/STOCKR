import { defineConfig } from '@playwright/test';

// Config for specs that hit the deployed site — no local dev server.
export default defineConfig({
  testDir: '.',
  testMatch: /prod-pages\.spec\.ts/,
  timeout: 120000,
  workers: 2,
  use: { headless: true, screenshot: 'only-on-failure' },
  projects: [{ name: 'chromium', use: { browserName: 'chromium' } }],
});
