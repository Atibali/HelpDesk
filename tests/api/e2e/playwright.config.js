import { defineConfig } from '@playwright/test';

const frontendUrl = process.env.HELPDESK_E2E_FRONTEND_URL || 'http://localhost:4200';
const apiUrl = process.env.HELPDESK_E2E_API_URL || 'http://localhost:5158';

export default defineConfig({
  testDir: './specs',
  fullyParallel: false,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 1 : 0,
  workers: process.env.CI ? 1 : undefined,
  reporter: [['list'], ['html', { outputFolder: './playwright-report', open: 'never' }]],
  outputDir: './test-results',
  use: {
    baseURL: frontendUrl,
    browserName: 'chromium',
    headless: true,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    video: 'retain-on-failure'
  },
  timeout: 90_000,
  expect: { timeout: 15_000 },
  globalSetup: './global-setup.js',
  metadata: { apiUrl }
});
