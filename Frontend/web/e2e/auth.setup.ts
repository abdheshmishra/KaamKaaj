import { existsSync } from 'node:fs'
import { test as setup, expect, type Browser, type Page } from '@playwright/test'
import { adminState, customerState, workerState } from './fixtures'
import { companyAdminPhone, customerPhone, signInAsProvider, signInOnPage, sitaPhone } from './helpers'

// Signs each test account in once and keeps the refresh cookie for the other tests. A saved sign-in from an earlier
// run is reused while it still works, so repeated runs don't hit the "5 codes per number per hour" limit.

/** Reuses the saved sign-in if `check` passes with it; otherwise signs in again with `signIn`. */
async function ensure(browser: Browser, file: string, check: (page: Page) => Promise<boolean>,
  signIn: (page: Page) => Promise<void>) {
  if (existsSync(file)) {
    const context = await browser.newContext({ storageState: file })
    const page = await context.newPage()
    const stillSignedIn = await check(page)
    if (stillSignedIn) await context.storageState({ path: file })
    await context.close()
    if (stillSignedIn) return
  }

  const context = await browser.newContext()
  const page = await context.newPage()
  await signIn(page)
  expect(await check(page), `signed in for ${file}`).toBe(true)
  await context.storageState({ path: file })
  await context.close()
}

/** The account page shows this phone in provider mode (the right person, the right mode). */
const providerAccount = (phoneText: string, role: string) => async (page: Page) => {
  await page.goto('/work/account')
  return page.getByText(`${role} · ${phoneText}`).waitFor({ timeout: 10_000 }).then(() => true, () => false)
}

setup('customer signs in', async ({ browser }) => {
  await ensure(browser, customerState,
    async (page) => {
      await page.goto('/account')
      return page.getByRole('link', { name: 'My cases' }).waitFor({ timeout: 10_000 }).then(() => true, () => false)
    },
    (page) => signInOnPage(page, customerPhone))
})

setup('sample worker signs in, provider mode', async ({ browser }) => {
  await ensure(browser, workerState, providerAccount('+977 9800-000-101', 'Provider — individual'),
    (page) => signInAsProvider(page, sitaPhone, 'Provider — individual'))
})

setup('sample company admin signs in, admin mode', async ({ browser }) => {
  await ensure(browser, adminState, providerAccount('+977 9800-000-111', 'Company admin'),
    (page) => signInAsProvider(page, companyAdminPhone, 'Company admin'))
})
