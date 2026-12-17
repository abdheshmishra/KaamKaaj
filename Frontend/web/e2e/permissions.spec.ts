import { randomUUID } from 'node:crypto'
import { test, expect } from './fixtures'
import { ApiUser, anonymous, workers } from './helpers'

// Phase 5 exit rule "backend enforces permissions": the web hides what a person may not do, but the API must refuse
// it too. These calls go straight to the API, the way someone skipping the web pages would.
test.describe('the API refuses what a person may not do', () => {
  test('signed-out callers get 401 for private data', async () => {
    const http = await anonymous()
    for (const path of ['bookings?group=upcoming', 'cases?status=open', 'job-requests', 'me/addresses', 'me/reviews']) {
      expect((await http.get(path)).status(), path).toBe(401)
    }
    // Public pages stay public.
    expect((await http.get('catalog/categories')).status()).toBe(200)
    await http.dispose()
  })

  test("a customer can't use provider actions, and a provider can't see other people's bookings and cases", async ({ page }) => {
    const customer = await ApiUser.fromPage(page)
    const past = await customer.ok('GET', '/bookings?group=past&limit=20') as { items: { publicId: string; provider: { displayName: string } }[] }
    const booking = past.items.find((b) => workers[b.provider.displayName])
    expect(booking, 'a past booking with a sample worker').toBeTruthy()

    // Customer → provider actions: 403.
    for (const action of ['accept', 'start-travel', 'start-work']) {
      expect((await customer.call('POST', `/bookings/${booking!.publicId}/${action}`)).status, action).toBe(403)
    }
    expect((await customer.call('GET', '/provider/jobs')).status).toBe(403)

    // A different sample worker: the booking and the customer's support contact are invisible (404, not 403, so
    // they can't even learn that the record exists).
    const otherName = Object.keys(workers).find((n) => n !== booking!.provider.displayName)!
    const other = await ApiUser.signIn(workers[otherName])
    try {
      // The customer's booking page is for customers only (role check: 403); the provider's own view of a job that
      // isn't theirs is 404.
      expect((await other.call('GET', `/bookings/${booking!.publicId}`)).status).toBe(403)
      expect((await other.call('GET', `/provider/jobs/${booking!.publicId}`)).status).toBe(404)
      const cases = await customer.ok('GET', '/cases?status=open&limit=20') as { items: { publicId: string; type: string }[] }
      const contact = cases.items.find((c) => c.type === 'ContactSupport')
      expect(contact, 'an open support contact').toBeTruthy()
      expect((await other.call('GET', `/cases/${contact!.publicId}`)).status).toBe(404)
      expect((await other.call('POST', `/cases/${contact!.publicId}/messages`, { body: 'Not mine', uploadIds: [] })).status).toBe(404)
      // Providers can't raise cases in Phase 5 (D-073).
      expect((await other.call('POST', '/cases', { type: 'ContactSupport', categoryCode: 'other', description: 'Trying as a worker', uploadIds: [] })).status).toBe(403)
    } finally {
      await other.dispose()
    }

    // Unknown records are 404 for the customer too.
    expect((await customer.call('GET', `/bookings/${randomUUID()}`)).status).toBe(404)
    expect((await customer.call('GET', `/cases/${randomUUID()}`)).status).toBe(404)
    await customer.dispose()
  })
})

test.describe('signed out in the browser', () => {
  test.use({ storageState: { cookies: [], origins: [] } })

  test('private pages send visitors to sign in, public pages stay open', async ({ page }) => {
    for (const path of ['/bookings', '/account/cases', '/quotes', '/account/reviews', '/account/addresses']) {
      await page.goto(path)
      await expect(page, path).toHaveURL(/\/sign-in$/)
      await expect(page.getByRole('heading', { name: 'Enter your mobile number' })).toBeVisible()
    }
    await page.goto('/')
    await expect(page.getByRole('link', { name: /Plumbing \(sample\)/ })).toBeVisible()
  })

  test('welcome and sign-in fit phone, tablet and desktop and work offline-aware', async ({ page, context }) => {
    for (const width of [360, 768, 1366]) {
      await page.setViewportSize({ width, height: 800 })
      for (const path of ['/welcome', '/sign-in']) {
        await page.goto(path)
        await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
        expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth), `${width} ${path}`).toBeLessThanOrEqual(0)
      }
    }
    await context.setOffline(true)
    await expect(page.getByRole('button', { name: 'Send code' })).toBeDisabled()
    await expect(page.getByText('Connect to the internet to receive a code.')).toBeVisible()
    await context.setOffline(false)
    await expect(page.getByRole('button', { name: 'Send code' })).toBeEnabled()
  })
})
