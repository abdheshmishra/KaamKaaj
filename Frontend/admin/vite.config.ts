/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The API runs on http://localhost:5080 in development. Forwarding /api through Vite keeps the admin site and the API
// on one origin, so the HttpOnly refresh cookie works without CORS (as the customer web app, D-067).
const apiTarget = process.env.WM_API_URL ?? 'http://localhost:5080'

// Cookies are shared by every port of localhost, so the customer site (5173) and this site would overwrite each
// other's sign-in cookie "rt". In development this proxy renames the admin one to "rt_admin" on the way to the browser
// and back to "rt" on the way to the API. In production the admin site has its own domain and needs none of this.
const cookieName = 'rt'
const adminCookie = 'rt_admin'

export default defineConfig({
  plugins: [react()],
  build: {
    rolldownOptions: {
      output: { codeSplitting: { groups: [{ name: 'vendor', test: /node_modules[\\/]/ }] } },
    },
  },
  server: {
    port: 5174,
    strictPort: true,
    proxy: {
      '/api': {
        target: apiTarget,
        changeOrigin: false,
        configure: (proxy) => {
          proxy.on('proxyReq', (request) => {
            const cookie = request.getHeader('cookie')
            if (typeof cookie !== 'string') return
            const kept = cookie.split(/;\s*/)
              .filter((part) => !part.startsWith(`${cookieName}=`))
              .map((part) => (part.startsWith(`${adminCookie}=`) ? cookieName + part.slice(adminCookie.length) : part))
            request.setHeader('cookie', kept.join('; '))
          })
          proxy.on('proxyRes', (response) => {
            const set = response.headers['set-cookie']
            if (set) response.headers['set-cookie'] = set.map((c) => (c.startsWith(`${cookieName}=`) ? adminCookie + c.slice(cookieName.length) : c))
          })
        },
      },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    css: true,
    restoreMocks: true,
    include: ['src/**/*.test.{ts,tsx}'],
    testTimeout: 15000,
  },
})
