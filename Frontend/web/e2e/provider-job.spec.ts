import type { Page } from '@playwright/test'
import { customerState, expect, keepSignIn, test, workerState } from './fixtures'
import { ApiUser, bookWith } from './helpers'

// Phase 6 exit rule: a worker takes a request through to hand-in in the browser, while the customer side runs in a
// second browser. Sita S. (sample) works in provider mode; the dev customer books and confirms.
test.use({ storageState: workerState })

const worker = 'Sita S. (sample)'

test('a worker accepts, travels, arrives, works and hands in while the customer follows and confirms', async ({ page, browser }) => {
  test.setTimeout(120_000)
  const customerContext = await browser.newContext({ storageState: customerState })
  const customerPage = await customerContext.newPage()
  try {
    // The customer asks for Sita (through the API: the booking pages themselves are checked in booking.spec).
    const serviceId = await tapRepairId(customerPage)
    const customer = await ApiUser.fromPage(customerPage)
    const { bookingId, bookingNumber } = await bookWith(customer, serviceId, worker)
    await customer.dispose()

    // The request is in the worker's "New" list; the worker opens and accepts it.
    await page.goto('/work/jobs')
    await page.locator(`a[href="/work/jobs/${bookingId}"]`).first().click()
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    await expect(page.getByText(bookingNumber, { exact: false }).first()).toBeVisible()
    await expect(page.getByText('The exact address shows after you accept.')).toBeVisible()
    await page.getByRole('button', { name: 'Accept job' }).click()
    await confirm(page)
    await expect(page.getByText(/Job accepted\. The full address/)).toBeVisible()

    // The customer sees the confirmation in their own browser.
    await customerPage.goto(`/bookings/${bookingId}`)
    await expect(customerPage.getByText(/Confirmed\. Your arrival code will be ready/)).toBeVisible()

    // Start travel → the customer is told and gets the arrival code.
    await page.getByRole('button', { name: 'Start travel' }).click()
    await confirm(page)
    await expect(page.getByText('You are on the way. The customer has been told.')).toBeVisible()
    await customerPage.reload()
    await expect(customerPage.getByText(`${worker} is on the way.`)).toBeVisible()
    const arrivalCode = (await customerPage.getByText(/^\d{6}$/).first().textContent())!.trim()

    // A wrong code is refused; the right one confirms arrival.
    await page.getByLabel('Arrival code').fill(arrivalCode === '000000' ? '111111' : '000000')
    await page.getByRole('button', { name: 'Confirm arrival' }).click()
    await expect(page.getByText(/Wrong code/)).toBeVisible()
    await page.getByLabel('Arrival code').fill(arrivalCode)
    await page.getByRole('button', { name: 'Confirm arrival' }).click()
    await expect(page.getByText('Arrival confirmed.')).toBeVisible()

    // Start work, then hand in with notes.
    await page.getByRole('button', { name: 'Start work' }).click()
    await confirm(page)
    await expect(page.getByText('Work started.')).toBeVisible()
    await page.getByRole('link', { name: 'Hand in work' }).click()
    await expect(page.getByRole('heading', { name: 'Hand in work' })).toBeVisible()
    await page.getByLabel('Notes (optional)').fill('Replaced the washer and checked for leaks. (E2E check)')
    await page.getByRole('button', { name: 'Hand in work' }).click()
    await confirm(page)
    await expect(page.getByText('Work handed in. The customer now checks it.')).toBeVisible()
    await expect(page.getByText(/can confirm the work in their app, or read you their 6-digit completion code/)).toBeVisible()
    await expect(page.getByLabel('Completion code')).toBeVisible()

    // The customer checks the notes and confirms in their browser.
    await customerPage.reload()
    await expect(customerPage.getByText(/says the work is done/)).toBeVisible()
    await customerPage.getByRole('link', { name: 'Check and confirm' }).click()
    await expect(customerPage.getByText('Replaced the washer and checked for leaks. (E2E check)')).toBeVisible()
    await customerPage.getByRole('button', { name: 'Confirm work is complete' }).click()
    await customerPage.getByRole('alertdialog').getByRole('button').first().click()
    await expect(customerPage.getByText('Thank you. The booking is completed.')).toBeVisible()

    // The worker's page shows the job completed, and it is under Past.
    await page.reload()
    await expect(page.getByText('Completed', { exact: true })).toBeVisible()
    await page.goto('/work/jobs')
    await page.getByRole('tab', { name: 'Past' }).click()
    await expect(page.locator(`a[href="/work/jobs/${bookingId}"]`).first()).toBeVisible()
  } finally {
    await keepSignIn(customerContext, customerState)
    await customerContext.close()
  }
})

/** The confirm step every irreversible job action has. */
async function confirm(page: Page) {
  await page.getByRole('alertdialog').getByRole('button').first().click()
}

async function tapRepairId(page: Page) {
  await page.goto('/')
  await page.getByRole('link', { name: /Plumbing \(sample\)/ }).click()
  const link = page.getByRole('link', { name: /Tap repair \(sample\)/ })
  return (await link.getAttribute('href'))!.split('/')[2]
}
