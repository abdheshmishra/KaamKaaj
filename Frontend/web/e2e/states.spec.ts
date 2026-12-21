import type { Page, Route } from '@playwright/test'
import { test, expect } from './fixtures'
import { checkErrors, checkLoading, checkOffline, dataCalls } from './screen-checks'
import { customerScreens, type Screen } from './screens'

// Phase 5 exit rule "loading / empty / error / offline states": the real app against the real API, with the
// network slowed, broken, emptied or switched off by the browser (the checks are in screen-checks.ts).

let screens: Screen[] = []
test.beforeEach(async ({ page }) => {
  if (screens.length === 0) screens = await customerScreens(page)
})

test('every screen shows a loading state while its data is on the way', async ({ page }) => {
  test.setTimeout(180_000)
  expect(await checkLoading(page, screens)).toEqual([])
})

test('every screen shows an error with a reference and a way out when the server fails', async ({ page }) => {
  test.setTimeout(420_000)
  expect(await checkErrors(page, screens)).toEqual([])
})

test('every screen tells the customer when they are offline', async ({ page, context }) => {
  test.setTimeout(180_000)
  expect(await checkOffline(page, context, screens)).toEqual([])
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
