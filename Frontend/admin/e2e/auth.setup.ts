import { existsSync } from 'node:fs'
import { test as setup, expect } from '@playwright/test'
import { smsLineCount, waitForCode } from './helpers'

const file = 'e2e/.auth/staff.json'

/**
 * Signs the staff account in once, through the sign-in page (password, then the text-message code). A saved sign-in
 * that still works is kept instead: codes are limited per minute and per hour.
 */
setup('staff signs in', async ({ browser }) => {
  if (existsSync(file)) {
    const saved = await browser.newContext({ storageState: file })
    const page = await saved.newPage()
    await page.goto('/')
    const signedIn = await page.getByRole('heading', { level: 1, name: 'Dashboard' })
      .or(page.getByRole('heading', { name: 'Staff sign in' })).first().textContent()
    if (signedIn === 'Dashboard') {
      await saved.storageState({ path: file }) // the refresh just rotated the cookie
      await saved.close()
      return
    }
    await saved.close()
  }

  const email = process.env.WM_ADMIN_EMAIL
  const password = process.env.WM_ADMIN_PASSWORD
  if (!email || !password) throw new Error('Set WM_ADMIN_EMAIL and WM_ADMIN_PASSWORD for a staff account with every permission.')
  const context = await browser.newContext()
  const page = await context.newPage()
  await page.goto('/sign-in')
  await page.getByLabel('Work email').fill(email)
  await page.getByLabel('Password', { exact: true }).fill(password)
  const before = smsLineCount()
  await page.getByRole('button', { name: 'Continue' }).click()
  await expect(page.getByRole('heading', { name: 'Enter the code' })).toBeVisible()
  await page.getByLabel('Code').fill(await waitForCode(before))
  await page.getByRole('button', { name: 'Sign in' }).click()
  await page.waitForURL((url) => !url.pathname.startsWith('/sign-in'))
  await context.storageState({ path: file })
  await context.close()
})
