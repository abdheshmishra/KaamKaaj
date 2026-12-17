import { defineConfig, devices } from '@playwright/test'

// End-to-end checks in a real browser against the real API and the dev database (D-067, step 5.8).
// They need SQL Server running with the dev sample data (`seed-dev-data`). Playwright starts the API and the web
// app if they are not already running. Run with: npm run e2e
const webUrl = 'http://localhost:5173'
const apiHealth = 'http://localhost:5080/health/ready'

export default defineConfig({
  testDir: './e2e',
  outputDir: './e2e/.results',
  fullyParallel: false,
  workers: 1, // one dev database and per-number code limits: run one test at a time
  retries: 0,
  timeout: 60_000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { outputFolder: 'e2e/.report', open: 'never' }]],
  use: {
    baseURL: webUrl,
    locale: 'en-US',
    timezoneId: 'Asia/Kathmandu',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'setup', testMatch: /auth\.setup\.ts/ },
    {
      name: 'desktop',
      dependencies: ['setup'],
      testIgnore: /auth\.setup\.ts/,
      use: { ...devices['Desktop Chrome'], storageState: 'e2e/.auth/customer.json' },
    },
  ],
  webServer: [
    {
      command: 'dotnet run --project ../../Backend/src/WorkerMarketplace.API --launch-profile http',
      url: apiHealth,
      reuseExistingServer: true,
      timeout: 180_000,
    },
    {
      command: 'node node_modules/vite/bin/vite.js',
      url: webUrl,
      reuseExistingServer: true,
      timeout: 60_000,
    },
  ],
})
