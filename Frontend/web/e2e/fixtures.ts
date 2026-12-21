import { test as base, expect, type BrowserContext } from '@playwright/test'

export const customerState = 'e2e/.auth/customer.json'
/** Sita S. (sample), individual worker, in provider mode. */
export const workerState = 'e2e/.auth/worker.json'
/** Ramesh, admin of "Sample Cleaners (sample)", in company admin mode. */
export const adminState = 'e2e/.auth/company-admin.json'

/**
 * The API rotates the refresh token on every use and ends the session if an old one is used again. So after each
 * test the browser's newest sign-in cookie is written back for the next test (tests run one at a time).
 */
export async function keepSignIn(context: BrowserContext, file: string) {
  // Let a sign-in refresh that is still on its way finish, so the saved cookie is the newest one.
  for (const page of context.pages()) await page.waitForLoadState('networkidle', { timeout: 5000 }).catch(() => undefined)
  // Only a context that holds a sign-in cookie may replace the saved one (not signed-out tests).
  const state = await context.storageState()
  if (state.cookies.some((c) => c.name === 'rt')) await context.storageState({ path: file })
}

export const test = base.extend({
  context: async ({ context, storageState }, provide) => {
    await provide(context)
    if (typeof storageState === 'string' && storageState.startsWith('e2e/.auth/')) await keepSignIn(context, storageState)
  },
})

export { expect }
