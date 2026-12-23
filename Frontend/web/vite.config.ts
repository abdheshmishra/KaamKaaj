/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The API runs on http://localhost:5080 in development (Backend launchSettings).
// Forwarding /api through Vite keeps the web app and the API on one origin, so the
// HttpOnly refresh cookie works and no CORS set-up is needed (D-067).
const apiTarget = process.env.WM_API_URL ?? 'http://localhost:5080'

export default defineConfig({
  plugins: [react()],
  build: {
    rolldownOptions: {
      output: {
        // Libraries change rarely, so they get their own file that browsers keep cached between app releases.
        // The Nepali date converter stays out: it loads with the booking pages only. So does the live-update client
        // (@microsoft/signalr), which loads once someone is signed in, and the map (Leaflet), which loads with a map.
        codeSplitting: { groups: [{ name: 'vendor', test: /node_modules[\\/](?!nepali-date-converter|@microsoft[\\/]signalr|leaflet[\\/])/ }] },
      },
    },
  },
  server: {
    port: 5173,
    strictPort: true,
    // /hubs carries the live-update connection (WebSockets, step 8.3).
    proxy: { '/api': { target: apiTarget, changeOrigin: false }, '/hubs': { target: apiTarget, changeOrigin: false, ws: true } },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    css: true,
    restoreMocks: true,
    include: ['src/**/*.test.{ts,tsx}'],
    // Whole-screen tests can pass 5 s when the full suite runs beside the dev servers on this laptop.
    testTimeout: 15000,
  },
})
