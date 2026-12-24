import { test as base, expect, type BrowserContext } from '@playwright/test'

/**
 * The API rotates the refresh token on every use and ends the session if an old one is used again. So after each
 * test the browser's newest sign-in cookie is written back for the next test (tests run one at a time), as the
 * customer website's checks do.
 */
async function keepSignIn(context: BrowserContext, file: string) {
  // Let a sign-in refresh that is still on its way finish, so the saved cookie is the newest one.
  for (const page of context.pages()) await page.waitForLoadState('networkidle', { timeout: 5000 }).catch(() => undefined)
  const state = await context.storageState()
  // In development the admin site's cookie is renamed rt_admin (see vite.config.ts).
  if (state.cookies.some((c) => c.name === 'rt_admin')) await context.storageState({ path: file })
}

export const test = base.extend({
  context: async ({ context, storageState }, provide) => {
    await provide(context)
    if (typeof storageState === 'string' && storageState.startsWith('e2e/.auth/')) await keepSignIn(context, storageState)
  },
})

export { expect }
