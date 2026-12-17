import { test as base, expect } from '@playwright/test'

export const customerState = 'e2e/.auth/customer.json'

/**
 * The API rotates the refresh token on every use and ends the session if an old one is used again. So after each
 * test the browser's newest sign-in cookie is written back for the next test (tests run one at a time).
 */
export const test = base.extend({
  context: async ({ context }, provide, testInfo) => {
    await provide(context)
    // Let a sign-in refresh that is still on its way finish, so the saved cookie is the newest one.
    for (const page of context.pages()) await page.waitForLoadState('networkidle', { timeout: 5000 }).catch(() => undefined)
    // Only a context that holds the customer's sign-in cookie may replace the saved one (not signed-out tests).
    const state = await context.storageState()
    if (testInfo.project.use.storageState === customerState && state.cookies.some((c) => c.name === 'rt')) {
      await context.storageState({ path: customerState })
    }
  },
})

export { expect }
