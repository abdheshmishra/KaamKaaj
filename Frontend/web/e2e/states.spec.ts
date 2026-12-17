import type { Page, Route } from '@playwright/test'
import { test, expect } from './fixtures'
import { customerScreens, type Screen } from './screens'

// Phase 5 exit rule "loading / empty / error / offline states": the real app against the real API, with the
// network slowed, broken, emptied or switched off by the browser. Only the sign-in refresh is left alone, so the
// customer stays signed in (the account itself, /auth/me, is data like any other).
const dataCalls = (url: URL) => url.pathname.startsWith('/api/v1/') && url.pathname !== '/api/v1/auth/refresh'

let screens: Screen[] = []
test.beforeEach(async ({ page }) => {
  if (screens.length === 0) screens = await customerScreens(page)
})

test('every screen shows a loading state while its data is on the way', async ({ page }) => {
  test.setTimeout(180_000)
  const problems: string[] = []
  await page.route(dataCalls, async (route: Route) => {
    await new Promise((r) => setTimeout(r, 1500))
    await route.fallback()
  })
  for (const screen of screens.filter((s) => !s.noData)) {
    await page.goto(screen.path)
    const loading = page.getByRole('status').filter({ hasText: 'Loading' }).first()
    const shown = await loading.waitFor({ timeout: 1400 }).then(() => true, () => false)
    if (!shown) problems.push(`${screen.name}: no loading state`)
    await expect(page.getByRole('heading', { level: 1 }).first(), screen.name).toBeVisible()
  }
  expect(problems).toEqual([])
})

test('every screen shows an error with a reference and a way out when the server fails', async ({ page }) => {
  test.setTimeout(420_000)
  const problems: string[] = []
  for (const screen of screens.filter((s) => !s.noData)) {
    await page.unrouteAll()
    await page.route(dataCalls, (route: Route) => route.fulfill({
      status: 500,
      contentType: 'application/problem+json',
      body: JSON.stringify({ title: 'Test failure', status: 500, code: 'INTERNAL', traceId: 'e2e-trace-500' }),
    }))
    await page.goto(screen.path)
    const error = page.getByRole('alert').filter({ hasText: /Something went wrong|couldn't reach|Please try again/ }).first()
    const shown = await error.waitFor({ timeout: 15_000 }).then(() => true, () => false)
    if (!shown) { problems.push(`${screen.name}: no error shown`); continue }
    if (!(await page.getByText('e2e-trace-500').first().isVisible())) problems.push(`${screen.name}: no reference`)

    // "Try again" works once the server is back. A page with several parts has one per part.
    await page.unrouteAll()
    const retry = page.getByRole('button', { name: 'Try again' })
    if (await retry.count() === 0) { problems.push(`${screen.name}: no Try again button`); continue }
    for (let i = 0; i < 5 && await retry.count() > 0; i++) {
      await retry.first().click({ timeout: 3000 }).catch(() => undefined) // it may vanish as its part reloads
      await page.waitForLoadState('networkidle', { timeout: 5000 }).catch(() => undefined)
    }
    await expect(page.getByText('e2e-trace-500'), `${screen.name}: error gone after Try again`).toHaveCount(0)
  }
  expect(problems).toEqual([])
})

test('every screen tells the customer when they are offline', async ({ page, context }) => {
  test.setTimeout(180_000)
  const problems: string[] = []
  for (const screen of screens) {
    await page.goto(screen.path)
    await expect(page.getByRole('heading', { level: 1 }).first(), screen.name).toBeVisible()
    await context.setOffline(true)
    const banner = page.getByRole('status').filter({ hasText: "You're offline" })
    if (!(await banner.waitFor({ timeout: 5000 }).then(() => true, () => false))) problems.push(`${screen.name}: no offline notice`)
    await context.setOffline(false)
    await expect(banner).toHaveCount(0)
  }
  expect(problems).toEqual([])
})

test('offline: actions that need the server are switched off and come back', async ({ page, context }) => {
  const service = screens.find((s) => s.name === 'where-when')!
  await page.goto(service.path)
  const next = page.getByRole('button', { name: 'See available providers' })
  await expect(next).toBeEnabled()
  await context.setOffline(true)
  await expect(next).toBeDisabled()
  await expect(page.getByText("You're offline. Connect to the internet to continue.")).toBeVisible()
  await context.setOffline(false)
  await expect(next).toBeEnabled()

  // A failed request while the network is down gives the "couldn't reach the server" message, not a blank page.
  await page.goto('/bookings')
  await expect(page.getByRole('tab', { name: 'Past' })).toBeVisible()
  await page.route(dataCalls, (route) => route.abort('internetdisconnected'))
  await page.getByRole('tab', { name: 'Past' }).click()
  await expect(page.getByRole('alert').first()).toBeVisible()
})

test('lists show a helpful message when they are empty', async ({ page }) => {
  const empty = (route: Route) => route.fulfill({ json: { items: [], nextCursor: null } })
  await page.route(/\/api\/v1\/bookings\?/, empty)
  await page.route(/\/api\/v1\/job-requests\?/, empty)
  await page.route(/\/api\/v1\/cases\?/, empty)
  await page.route(/\/api\/v1\/me\/reviews(\?|$)/, empty)
  await page.route(/\/api\/v1\/me\/reviews\/pending/, (route) => route.fulfill({ json: { items: [] } }))
  await page.route(/\/api\/v1\/me\/addresses$/, (route) => route.fulfill({ json: { items: [] } }))

  await check(page, '/bookings', 'No upcoming bookings.')
  await page.getByRole('tab', { name: 'Past' }).click()
  await expect(page.getByText('No past bookings yet.')).toBeVisible()
  await page.getByRole('tab', { name: 'Cancelled' }).click()
  await expect(page.getByText('No cancelled bookings.')).toBeVisible()
  await check(page, '/quotes', 'You haven’t asked for quotes yet.')
  await check(page, '/account/cases', 'You have no open cases.')
  await page.getByRole('tab', { name: 'Closed' }).click()
  await expect(page.getByText('You have no closed cases.')).toBeVisible()
  await check(page, '/account/reviews', "You haven't written any reviews yet.")
  await check(page, '/account/addresses', 'No saved addresses yet.')
  const where = screens.find((s) => s.name === 'where-when')!
  await check(page, where.path, 'Add an address to continue.')
})

async function check(page: Page, path: string, message: string) {
  await page.goto(path)
  await expect(page.getByText(message)).toBeVisible()
}
