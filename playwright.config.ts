import { defineConfig } from '@playwright/test';

// PW_PORT lets parallel runs use distinct dev-server ports; 4200 stays the default
// so the live-backend specs (stockr-dashboard, v1-uat) are unaffected.
const PORT = Number(process.env['PW_PORT'] ?? 4200);

export default defineConfig({
  testDir: './tests',
  timeout: 30000,
  use: {
    baseURL: `http://localhost:${PORT}`,
    headless: true,
    screenshot: 'only-on-failure',
  },
  webServer: {
    command: `npm --prefix frontend start -- --port ${PORT}`,
    url: `http://localhost:${PORT}`,
    reuseExistingServer: true,
    timeout: 180000,
  },
  projects: [
    { name: 'chromium', use: { browserName: 'chromium' } },
  ],
});
