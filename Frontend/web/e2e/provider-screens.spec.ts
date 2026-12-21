import type { Page, Route } from '@playwright/test'
import { adminState, expect, test, workerState } from './fixtures'
import { checkErrors, checkLoading, checkOffline, checkSizes } from './screen-checks'
import { adminScreens, workerScreens, type Screen } from './screens'

// Phase 6 exit rule: every provider screen at phone, tablet and desktop size, with loading / empty / error / offline
// states. Two people: Sita S. (sample) as an individual worker, and Ramesh as admin of "Sample Cleaners (sample)".
const people = [
  { who: 'worker', state: workerState, list: workerScreens },
  { who: 'company admin', state: adminState, list: adminScreens },
]

for (const person of people) {
  test.describe(person.who, () => {
    test.use({ storageState: person.state })

    let screens: Screen[] = []
    test.beforeEach(async ({ page }) => {
      if (screens.length === 0) screens = await person.list(page)
    })

    test(`every ${person.who} screen fits phone, tablet and desktop`, async ({ page }) => {
      test.setTimeout(240_000)
      expect(await checkSizes(page, screens)).toEqual([])
    })

    test(`every ${person.who} screen shows a loading state`, async ({ page }) => {
      test.setTimeout(180_000)
      expect(await checkLoading(page, screens)).toEqual([])
    })

    test(`every ${person.who} screen shows an error with a reference and Try again`, async ({ page }) => {
      test.setTimeout(420_000)
      expect(await checkErrors(page, screens)).toEqual([])
    })

    test(`every ${person.who} screen tells them when they are offline`, async ({ page, context }) => {
      test.setTimeout(180_000)
      expect(await checkOffline(page, context, screens)).toEqual([])
    })
  })
}

/** Keeps the real answer but with an empty list, so the rest of the page (titles, summaries) stays real. */
const emptied = async (route: Route) => {
  const response = await route.fetch()
  const body = await response.json() as Record<string, unknown>
  await route.fulfill({ response, json: { ...body, items: [], nextCursor: null } })
}

test.describe('worker, empty lists', () => {
  test.use({ storageState: workerState })

  test('the worker\'s lists say what to do when they are empty', async ({ page }) => {
    await page.route(/\/api\/v1\/provider\/jobs\?/, emptied)
    await page.route(/\/api\/v1\/provider\/reviews(\?|$)/, emptied)
    await page.route(/\/api\/v1\/provider\/days-off\?/, (route) => route.fulfill({ json: { items: [] } }))

    for (const [tab, message] of [['Today', 'No jobs today.'], ['Upcoming', 'No upcoming jobs.'], ['Past', 'No past jobs yet.']]) {
      await page.goto('/work/jobs')
      await page.getByRole('tab', { name: tab }).click()
      await expect(page.getByText(message), tab).toBeVisible()
    }
    await check(page, '/work/reviews', /No reviews yet\./)
    await check(page, '/work/profile/days-off', 'No days off planned.')
  })
})

test.describe('company admin, empty lists', () => {
  test.use({ storageState: adminState })

  test('the company\'s lists say what to do when they are empty', async ({ page }) => {
    await page.route(/\/api\/v1\/company\/jobs\?/, emptied)
    await page.route(/\/api\/v1\/provider\/reviews(\?|$)/, emptied)
    await page.route(/\/api\/v1\/company\/members$/, (route) => route.fulfill({ json: { members: [], invitations: [] } }))

    for (const [tab, message] of [['New', 'No new requests.'], ['Needs action', 'Nothing needs your action.'],
      ['Active', 'No active jobs.'], ['Past', 'No past jobs yet.']]) {
      await page.goto('/work/jobs')
      await page.getByRole('tab', { name: tab }).click()
      await expect(page.getByText(message), tab).toBeVisible()
    }
    await check(page, '/work/reviews', /No reviews yet\./)
    await check(page, '/work/team', 'No members yet. Invite your staff.')
    await expect(page.getByRole('link', { name: 'Invite' }).first()).toBeVisible()
  })
})

async function check(page: Page, path: string, message: string | RegExp) {
  await page.goto(path)
  await expect(page.getByText(message)).toBeVisible()
}
