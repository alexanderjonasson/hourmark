import { defineConfig } from '@playwright/test'

export default defineConfig({
  testDir: 'e2e',
  forbidOnly: !!process.env.CI,
  // The installed Chrome, which GitHub's machines also have. So no extra browser has to be downloaded.
  use: { channel: 'chrome', baseURL: 'http://localhost:5278', trace: 'retain-on-failure' },
  // The real API with the real database. Build the page and start the database first.
  webServer: {
    command: 'dotnet run --project ../src/Api',
    url: 'http://localhost:5278/health',
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
  },
})
