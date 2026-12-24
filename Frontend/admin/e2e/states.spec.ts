import { test, expect } from './fixtures'

/** Loading, error, offline and no-access states, made by holding back or changing the API's answers. */
test.describe('page states', () => {
  test('a slow list shows the loading skeleton and the top progress bar, then the rows', async ({ page }) => {
    await page.goto('/')
    await expect(page.getByRole('heading', { level: 1, name: 'Dashboard' })).toBeVisible()
    let release!: () => void
    const held = new Promise<void>((r) => { release = r })
    await page.route('**/api/v1/admin/bookings?**', async (route) => { await held; await route.continue() })
    await page.getByRole('link', { name: 'Bookings' }).click()
    await expect(page.getByRole('status').filter({ hasText: 'Loading' })).toBeVisible()
    release()
    await expect(page.getByRole('status').filter({ hasText: 'Loading' })).toHaveCount(0)
    await expect(page.getByRole('table')).toBeVisible()
  })

  test('a failed load explains itself with a reference and Retry works', async ({ page }) => {
    let fail = true
    await page.route('**/api/v1/admin/cases?**', async (route) => {
      if (!fail) return route.continue()
      await route.fulfill({
        status: 500, contentType: 'application/problem+json',
        body: JSON.stringify({ title: 'Server error', status: 500, code: 'INTERNAL', traceId: 'e2e-trace-500' }),
      })
    })
    await page.goto('/cases')
    await expect(page.getByRole('heading', { name: 'Something went wrong' })).toBeVisible()
    await expect(page.getByText('Reference: e2e-trace-500')).toBeVisible()
    fail = false
    await page.getByRole('button', { name: 'Retry' }).click()
    await expect(page.getByRole('heading', { name: 'Something went wrong' })).toHaveCount(0)
    await expect(page.getByRole('table').or(page.getByText(/No cases/))).toBeVisible()
  })

  test('offline keeps the last information, says so and disables actions', async ({ page, context }) => {
    await page.goto('/money/payouts')
    await expect(page.getByRole('heading', { level: 1, name: 'Payouts' })).toBeVisible()
    await expect(page.getByRole('status').filter({ hasText: 'Loading' })).toHaveCount(0)
    await context.setOffline(true)
    await expect(page.getByText("You're offline. Showing the last loaded information. Actions need a connection.")).toBeVisible()
    await expect(page.getByRole('heading', { level: 1, name: 'Payouts' })).toBeVisible()
    const prepare = page.getByRole('button', { name: /Prepare/ })
    if (await prepare.count()) await expect(prepare.first()).toBeDisabled()
    await context.setOffline(false)
    await expect(page.getByText("You're offline.", { exact: false })).toHaveCount(0)
  })

  test('a screen the staff member may not open says so, and its menu entry is hidden', async ({ page }) => {
    // The same account, told by the server that it holds only the dashboard permission.
    await page.route('**/api/v1/auth/me', async (route) => {
      const response = await route.fetch()
      const me = await response.json()
      await route.fulfill({ response, json: { ...me, permissions: ['dashboard.view'] } })
    })
    await page.goto('/audit')
    await expect(page.getByRole('heading', { name: "You don't have access to this" })).toBeVisible()
    await expect(page.getByRole('link', { name: 'Audit log' })).toHaveCount(0)
    await page.getByRole('link', { name: 'Go to dashboard' }).click()
    await expect(page.getByRole('heading', { level: 1, name: 'Dashboard' })).toBeVisible()
  })
})
