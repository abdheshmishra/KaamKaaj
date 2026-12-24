import type { Page } from '@playwright/test'
import { test, expect } from './fixtures'
import { withoutConsoleErrors } from './helpers'

/**
 * Every admin screen opens for a staff member with every permission, at desktop and tablet size: a heading, no
 * failed load, no console error and no sideways scrolling of the whole page. Lists open their first record too.
 */
const screens: { path: string; heading: string | RegExp; detail?: RegExp }[] = [
  { path: '/', heading: 'Dashboard' },
  { path: '/kyc', heading: 'Verification queue', detail: /\/kyc\/[0-9a-f-]{36}$/ },
  { path: '/people/users', heading: 'Users', detail: /\/people\/users\/[0-9a-f-]{36}$/ },
  { path: '/people/providers', heading: 'Providers & companies', detail: /\/people\/providers\/[0-9a-f-]{36}$/ },
  { path: '/bookings', heading: 'Bookings', detail: /\/bookings\/[0-9a-f-]{36}$/ },
  { path: '/cases', heading: 'Cases', detail: /\/cases\/[0-9a-f-]{36}$/ },
  { path: '/trust/flags', heading: 'Fraud flags', detail: /\/trust\/flags\/[0-9a-f-]{36}$/ },
  { path: '/trust/reviews', heading: 'Reviews' },
  { path: '/catalog/categories', heading: 'Categories' },
  { path: '/catalog/services', heading: 'Services' },
  { path: '/catalog/pricing', heading: /Pricing/ },
  { path: '/money/payments', heading: 'Payments', detail: /\/money\/payments\/[0-9a-f-]{36}$/ },
  { path: '/money/payments?tab=differences', heading: 'Payments' },
  { path: '/money/payments?tab=refunds', heading: 'Payments', detail: /\/money\/refunds\/[0-9a-f-]{36}$/ },
  { path: '/money/payouts', heading: 'Payouts', detail: /\/money\/payouts\/runs\/[0-9a-f-]{36}$/ },
  { path: '/money/payouts?tab=balances', heading: 'Payouts', detail: /\/money\/payouts\/providers\/[0-9a-f-]{36}$/ },
  { path: '/money/payouts?tab=commission', heading: 'Payouts' },
  { path: '/money/payouts?tab=accounts', heading: 'Payouts' },
  { path: '/reports', heading: 'Reports' },
  { path: '/audit', heading: 'Audit log' },
  { path: '/settings', heading: 'Settings' },
  { path: '/settings?tab=areas', heading: 'Settings' },
  { path: '/settings?tab=reasons', heading: 'Settings' },
  { path: '/staff', heading: 'Staff', detail: /\/staff\/[0-9a-f-]{36}$/ },
]

async function expectHealthy(page: Page) {
  await expect(page.getByRole('status').filter({ hasText: 'Loading' })).toHaveCount(0, { timeout: 15_000 })
  await expect(page.getByText(/Something went wrong|Couldn't reach the server|You don't have access to this|We couldn't find this/))
    .toHaveCount(0)
  const sideways = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)
  expect(sideways, 'page scrolls sideways').toBeLessThanOrEqual(1)
}

for (const screen of screens) {
  test(`opens ${screen.path}`, async ({ page }) => {
    await withoutConsoleErrors(page, async () => {
      await page.goto(screen.path)
      await expect(page.getByRole('heading', { level: 1, name: screen.heading })).toBeVisible()
      await expectHealthy(page)
      if (!screen.detail) return
      const firstRow = page.locator('tbody tr[tabindex="0"]').first()
      if (await firstRow.count() === 0) return // nothing to open in the dev data
      await firstRow.click()
      await page.waitForURL(screen.detail)
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
      await expectHealthy(page)
    })
  })
}

test('opens /support/cases (the support agent view of assigned cases)', async ({ page }) => {
  await withoutConsoleErrors(page, async () => {
    await page.goto('/support/cases')
    await expect(page.getByRole('heading', { level: 1, name: 'My cases' })).toBeVisible()
    await expectHealthy(page)
  })
})
