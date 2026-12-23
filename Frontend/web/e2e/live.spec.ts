import type { Page } from '@playwright/test'
import { adminState, customerState, expect, keepSignIn, test, workerState } from './fixtures'
import { ApiUser, bookWith } from './helpers'

// Phase 8 exit check (D-095 step 8.8): two browsers side by side. The customer and the worker see each other's
// changes without reloading, chat both ways with "Seen", and someone outside the booking is refused.
test.use({ storageState: customerState })

const worker = 'Sita S. (sample)'

/** Nothing on this page may reload while we watch for a live change: a reload would hide a missing live update. */
async function noReloads(page: Page) {
  let loads = 0
  page.on('load', () => { loads += 1 })
  return () => expect(loads, 'the page reloaded instead of updating live').toBe(0)
}

test('customer and worker see each other live, chat both ways, and a stranger is refused', async ({ page, browser }) => {
  test.setTimeout(150_000)
  const workerContext = await browser.newContext({ storageState: workerState })
  const workerPage = await workerContext.newPage()
  const strangerContext = await browser.newContext({ storageState: adminState })
  const strangerPage = await strangerContext.newPage()
  try {
    // The customer books Sita (through the API) and both open the booking, each in their own browser.
    await page.goto('/')
    await page.getByRole('link', { name: /Plumbing \(sample\)/ }).click()
    const serviceId = (await page.getByRole('link', { name: /Tap repair \(sample\)/ }).getAttribute('href'))!.split('/')[2]
    const customer = await ApiUser.fromPage(page)
    const { bookingId, bookingNumber } = await bookWith(customer, serviceId, worker)
    await customer.dispose()

    await page.goto(`/bookings/${bookingId}`)
    await expect(page.getByText(bookingNumber).first()).toBeVisible()
    await workerPage.goto(`/work/jobs/${bookingId}`)
    await expect(workerPage.getByRole('button', { name: 'Accept job' })).toBeVisible()
    const bell = page.getByRole('link', { name: /^Notifications/ })
    const bellBefore = (await bell.getAttribute('aria-label')) ?? ''
    const customerReloaded = await noReloads(page)

    // Worker accepts → the customer's open page changes by itself, and the bell counts a new notification.
    await workerPage.getByRole('button', { name: 'Accept job' }).click()
    await workerPage.getByRole('alertdialog').getByRole('button').first().click()
    await expect(workerPage.getByText(/Job accepted\. The full address/)).toBeVisible()
    await expect(page.getByText(/Confirmed\. Your arrival code will be ready/)).toBeVisible({ timeout: 20_000 })
    await expect(bell).not.toHaveAttribute('aria-label', bellBefore, { timeout: 20_000 })

    // Worker starts travel → "on the way" and the arrival code appear for the customer, still without a reload.
    await workerPage.getByRole('button', { name: 'Start travel' }).click()
    await workerPage.getByRole('alertdialog').getByRole('button').first().click()
    await expect(page.getByText(`${worker} is on the way.`)).toBeVisible({ timeout: 20_000 })
    await expect(page.getByText(/^\d{6}$/).first()).toBeVisible()
    customerReloaded()

    // Chat both ways: each side has the chat open; messages and "Seen" arrive live.
    await page.goto(`/bookings/${bookingId}/chat`)
    await workerPage.goto(`/work/jobs/${bookingId}/chat`)
    await expect(page.getByLabel('Message')).toBeVisible()
    await expect(workerPage.getByLabel('Message')).toBeVisible()
    const chatReloads = { customer: await noReloads(page), worker: await noReloads(workerPage) }

    await page.getByLabel('Message').fill('Hello, the tap is in the upstairs bathroom. (E2E live check)')
    await page.getByRole('button', { name: 'Send' }).click()
    await expect(workerPage.getByText('Hello, the tap is in the upstairs bathroom. (E2E live check)')).toBeVisible({ timeout: 20_000 })
    // The worker has it on screen, so it is read: the customer sees "Seen".
    await expect(page.getByText('Seen')).toBeVisible({ timeout: 20_000 })

    await workerPage.getByLabel('Message').fill('Thanks, I will be there in 20 minutes. (E2E live check)')
    await workerPage.getByRole('button', { name: 'Send' }).click()
    await expect(page.getByText('Thanks, I will be there in 20 minutes. (E2E live check)')).toBeVisible({ timeout: 20_000 })
    chatReloads.customer()
    chatReloads.worker()

    // Someone outside the booking (another company's admin) gets neither the chat, the job nor the booking.
    await strangerPage.goto(`/work/jobs/${bookingId}/chat`)
    await expect(strangerPage.getByText('Thanks, I will be there in 20 minutes. (E2E live check)')).toHaveCount(0)
    await expect(strangerPage.getByRole('heading', { name: "We couldn't find this" })).toBeVisible()
    await expect(strangerPage.getByLabel('Message')).toHaveCount(0)
    const stranger = await ApiUser.fromBrowser(strangerPage)
    for (const path of [`/bookings/${bookingId}/messages`, `/provider/jobs/${bookingId}`, `/bookings/${bookingId}`]) {
      const res = await stranger.call('GET', path)
      expect([403, 404], `${path} for a stranger`).toContain(res.status)
      expect(JSON.stringify(res.body)).not.toContain('E2E live check')
    }
    await stranger.dispose()

    // Tidy up: the customer cancels, so the sample worker's diary stays free for the other checks.
    const tidy = await ApiUser.fromPage(page)
    const preview = await tidy.ok('GET', `/bookings/${bookingId}/cancel-preview`)
    await tidy.ok('POST', `/bookings/${bookingId}/cancel`, { reasonCode: 'changed-my-mind', expectedFee: preview.fee ?? preview.feeAmount ?? 0 })
    await tidy.dispose()
  } finally {
    await keepSignIn(workerContext, workerState)
    await keepSignIn(strangerContext, adminState)
    await workerContext.close()
    await strangerContext.close()
  }
})
