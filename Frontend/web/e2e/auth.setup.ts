import { existsSync } from 'node:fs'
import { test as setup, expect } from '@playwright/test'
import { customerState } from './fixtures'
import { customerPhone, signInOnPage } from './helpers'

// Signs the dev customer in once and keeps the refresh cookie for the other tests. A saved sign-in from an earlier
// run is reused while it still works, so repeated runs don't hit the "5 codes per number per hour" limit.
setup('customer signs in', async ({ browser }) => {
  if (existsSync(customerState)) {
    const context = await browser.newContext({ storageState: customerState })
    const page = await context.newPage()
    await page.goto('/account')
    const stillSignedIn = await page.getByRole('link', { name: 'My cases' }).waitFor({ timeout: 10_000 })
      .then(() => true, () => false)
    if (stillSignedIn) await context.storageState({ path: customerState })
    await context.close()
    if (stillSignedIn) return
  }

  const context = await browser.newContext()
  const page = await context.newPage()
  await signInOnPage(page, customerPhone)
  await page.goto('/account')
  await expect(page.getByRole('link', { name: 'My cases' })).toBeVisible()
  await context.storageState({ path: customerState })
  await context.close()
})
