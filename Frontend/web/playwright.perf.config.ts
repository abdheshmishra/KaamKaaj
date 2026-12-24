import { defineConfig, devices } from '@playwright/test'

// First-screen speed check (step 11.4, NFR-PERF-002, D-127): the built website (not the development server), opened
// by a new visitor on a mid-range phone over 4G. Needs the API with the sample data on :5080, like `npm run e2e`.
// Run with: npm run perf
export default defineConfig({
  testDir: './e2e',
  testMatch: /\.perf\.ts$/,
  outputDir: './e2e/.results',
  workers: 1,
  retries: 0,
  timeout: 120_000,
  reporter: [['list']],
  use: { ...devices['Pixel 7'], browserName: 'chromium', baseURL: 'http://localhost:4173', locale: 'en-US' },
  webServer: [
    {
      command: 'dotnet run --project ../../Backend/src/WorkerMarketplace.API --launch-profile http',
      url: 'http://localhost:5080/health/ready',
      reuseExistingServer: true,
      timeout: 180_000,
    },
    {
      // `vite preview` serves the production build and forwards /api like the development server does.
      command: 'npm run build && npx vite preview --port 4173 --strictPort',
      url: 'http://localhost:4173',
      reuseExistingServer: true,
      timeout: 240_000,
    },
  ],
})
