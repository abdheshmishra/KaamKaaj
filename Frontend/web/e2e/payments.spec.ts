import type { Page } from '@playwright/test'
import { customerState, expect, keepSignIn, test, workerState } from './fixtures'
import { ApiUser, bookWith } from './helpers'

// Phase 9 exit check (step 9.10, D-104): paying in a real browser against the real API and the development test
// payment company (no real money). The worker's side of the job runs through the API, except where the worker's
// own pages are being checked (record cash, earnings).
test.use({ storageState: customerState })

const worker = 'Sita S. (sample)'

test('a customer confirms the work, pays online and gets a receipt', async ({ page, browser }) => {
  test.setTimeout(120_000)
  const workerContext = await browser.newContext({ storageState: workerState })
  const workerPage = await workerContext.newPage()
  try {
    const { bookingId, bookingNumber } = await handedInJob(page, workerPage, 'Online')

    await page.goto(`/bookings/${bookingId}/check`)
    await expect(page.getByText("Next you'll pay online. Nothing is charged before you confirm.")).toBeVisible()
    await page.getByRole('button', { name: 'Confirm work is complete' }).click()
    await page.getByRole('alertdialog').getByRole('button').first().click()

    // The pay page: what is owed, then the payment company's page (the test company in Development).
    await page.waitForURL(`**/bookings/${bookingId}/pay**`)
    await expect(page.getByText('Amount due')).toBeVisible()
    await page.getByRole('button', { name: /^Pay Rs\. [\d,]+ online$/ }).click()
    await expect(page.getByRole('heading', { name: 'Test payment' })).toBeVisible()
    await page.getByRole('button', { name: /^Pay Rs / }).click()

    // Back on the website: the payment is checked with the company, then the receipt.
    await expect(page.getByText('Payment received. Thank you!')).toBeVisible({ timeout: 20_000 })
    await expect(page.getByText(/^RC-\d+$/).first()).toBeVisible()
    await expect(page.getByText(bookingNumber).first()).toBeVisible()
    await expect(page.getByRole('button', { name: 'Print or save as PDF' })).toBeVisible()

    // The booking page links to the receipt.
    await page.goto(`/bookings/${bookingId}`)
    await expect(page.getByRole('link', { name: 'View receipt' }).or(page.getByRole('button', { name: 'View receipt' }))
      .first()).toBeVisible()
  } finally {
    await keepSignIn(workerContext, workerState)
    await workerContext.close()
  }
})

test('a worker records cash, the customer confirms the amount and the job shows in earnings', async ({ page, browser }) => {
  test.setTimeout(120_000)
  const workerContext = await browser.newContext({ storageState: workerState })
  const workerPage = await workerContext.newPage()
  try {
    const { bookingId, bookingNumber } = await handedInJob(page, workerPage, 'Cash')

    // The worker records the cash on their job page.
    await workerPage.goto(`/work/jobs/${bookingId}`)
    await workerPage.getByRole('link', { name: 'Record cash' }).click()
    const due = (await workerPage.getByText(/^Amount due Rs\. [\d,]+/).textContent())!.match(/Rs\. ([\d,]+)/)![1]
    await workerPage.getByLabel('Amount received').fill(due.replace(/,/g, ''))
    await workerPage.getByRole('button', { name: 'Record cash' }).click()
    await workerPage.getByRole('alertdialog').getByRole('button', { name: 'Record cash' }).click()
    await expect(workerPage.getByText('Cash recorded. The customer will confirm the amount.')).toBeVisible()
    await expect(workerPage.getByText(`You recorded Rs. ${due} received.`)).toBeVisible()

    // The customer sees the recorded amount and confirms it with the work.
    await page.goto(`/bookings/${bookingId}/check`)
    await expect(page.getByText(`${worker} recorded Rs. ${due} received. Is this right?`)).toBeVisible()
    await page.getByRole('button', { name: 'Confirm work is complete' }).click()
    await expect(page.getByRole('alertdialog')).toContainText(`you paid Rs. ${due} in cash?`)
    await page.getByRole('alertdialog').getByRole('button').first().click()
    await expect(page.getByText('Thank you. The booking is completed.')).toBeVisible()

    // The worker's earnings list the job as a cash job.
    await workerPage.goto('/work/earnings')
    await expect(workerPage.getByRole('heading', { name: 'Earnings' })).toBeVisible()
    const row = workerPage.getByRole('row').filter({ hasText: bookingNumber })
    await expect(row).toBeVisible()
    await expect(row).toContainText('Cash')
    await workerPage.getByRole('link', { name: 'Payout details' }).click()
    await expect(workerPage.getByRole('heading', { name: 'Payout details' })).toBeVisible()
    await expect(workerPage.getByText('Commission owed on cash jobs')).toBeVisible()
  } finally {
    await keepSignIn(workerContext, workerState)
    await workerContext.close()
  }
})

/** The customer books Sita; Sita takes the job through to "work handed in" (through the API). */
async function handedInJob(customerPage: Page, workerPage: Page, method: 'Cash' | 'Online') {
  const customer = await ApiUser.fromPage(customerPage)
  const workerApi = await ApiUser.fromBrowser(workerPage)
  try {
    const job = await bookWith(customer, await tapRepairId(customerPage), worker, method)
    const path = `/bookings/${job.bookingId}`
    await workerApi.ok('POST', `${path}/accept`, {})
    await workerApi.ok('POST', `${path}/start-travel`, {})
    const arrival = await customer.ok('GET', `${path}/otp/arrival`)
    await workerApi.ok('POST', `${path}/verify-arrival`, { code: arrival.code })
    await workerApi.ok('POST', `${path}/start-work`, {})
    await workerApi.ok('POST', `${path}/submit-work`, { notes: `Fixed the tap. (E2E payment check, ${method})` })
    return job
  } finally {
    await customer.dispose()
    await workerApi.dispose()
  }
}

async function tapRepairId(page: Page) {
  await page.goto('/')
  await page.getByRole('link', { name: /Plumbing \(sample\)/ }).click()
  const link = page.getByRole('link', { name: /Tap repair \(sample\)/ })
  return (await link.getAttribute('href'))!.split('/')[2]
}
