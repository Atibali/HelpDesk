import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './specs',
  fullyParallel: true,
  reporter: 'list',
  use: {
    baseURL: process.env.HELPDESK_API_URL || 'http://localhost:5158',
    extraHTTPHeaders: {
      Accept: 'application/json'
    }
  }
});
