import { defineConfig, devices } from '@playwright/test'

// Browser checks of the admin website against the real API and the dev database (Phase 10 exit, D-114, step 10.9).
// They need SQL Server with the dev sample data and an active staff account with every permission; give its sign-in
// in WM_ADMIN_EMAIL and WM_ADMIN_PASSWORD (never in a file in Git). Playwright starts the API and this site if they are
// not already running. Run with: npm run e2e
const adminUrl = 'http://localhost:5174'
const apiHealth = 'http://localhost:5080/health/ready'
const signedIn = 'e2e/.auth/staff.json'

export default defineConfig({
  testDir: './e2e',
  outputDir: './e2e/.results',
  fullyParallel: false,
  workers: 1, // one dev database and per-number code limits: run one test at a time
  retries: 0,
  timeout: 90_000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { outputFolder: 'e2e/.report', open: 'never' }]],
  use: {
    baseURL: adminUrl,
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
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 }, storageState: signedIn },
    },
    {
      // Tablet: every screen only; the flows and states run once, on desktop.
      name: 'tablet',
      dependencies: ['setup'],
      testMatch: /screens\.spec\.ts/,
      use: { ...devices['Desktop Chrome'], viewport: { width: 820, height: 1180 }, hasTouch: true, storageState: signedIn },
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
      url: adminUrl,
      reuseExistingServer: true,
      timeout: 60_000,
    },
  ],
})
