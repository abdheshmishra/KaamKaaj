import { test, expect } from './fixtures'
import { ApiUser, workers } from './helpers'

// The exit rule for Phase 5: a full fixed-price booking on the web. The customer does everything in the browser;
// the provider's steps go through the API because the provider web arrives in Phase 6.
test('customer books a fixed-price job, follows it to completion and reviews it', async ({ page }) => {
  // Find the service from the home page.
  await page.goto('/')
  await page.getByRole('link', { name: /Plumbing \(sample\)/ }).click()
  await page.getByRole('link', { name: /Tap repair \(sample\)/ }).click()
  await page.getByRole('link', { name: 'Book now' }).click()

  // Step 1: where, when, what's wrong.
  await expect(page.getByRole('heading', { name: 'Book Tap repair (sample)' })).toBeVisible()
  await page.getByRole('radio').first().check() // first saved address
  const days = page.getByRole('group', { name: 'Day' }).getByRole('button')
  const times = page.getByRole('group', { name: 'Time' }).getByRole('button', { disabled: false })
  // Tomorrow or later, so the test doesn't depend on the time of day.
  let picked = false
  for (let d = 1; d < (await days.count()) && !picked; d++) {
    await days.nth(d).click()
    await expect(page.getByRole('group', { name: 'Time' }).or(page.getByText('No times left on this day.'))).toBeVisible()
    if ((await times.count()) > 0) {
      await times.first().click()
      picked = true
    }
  }
  expect(picked, 'a free time in the next 14 days').toBe(true)
  await page.getByLabel('Describe the problem').fill('E2E check: the kitchen tap drips all night.')
  await page.getByRole('button', { name: 'See available providers' }).click()

  // Step 2: choose a sample worker.
  await expect(page.getByRole('heading', { name: 'Choose a provider' })).toBeVisible()
  const select = page.getByRole('button', { name: /^Select / }).first()
  const workerName = (await select.getAttribute('aria-label'))!.replace(/^Select /, '')
  const workerPhone = workers[workerName]
  expect(workerPhone, `known sample worker: ${workerName}`).toBeTruthy()
  await select.click()

  // Step 3: check and send.
  await expect(page.getByRole('heading', { name: 'Review and send' })).toBeVisible()
  await page.getByText('Cash to the provider').click()
  await page.getByRole('button', { name: 'Send booking request' }).click()
  await page.getByRole('alertdialog').getByRole('button', { name: 'Send booking request' }).click()

  await expect(page.getByText(`Request sent to ${workerName}`)).toBeVisible()
  const bookingId = /\/bookings\/([0-9a-f-]{36})/.exec(page.url())![1]
  await expect(page.getByText(new RegExp(`Waiting for ${escape(workerName)} to respond`))).toBeVisible()

  // The provider accepts and sets off.
  const provider = await ApiUser.signIn(workerPhone)
  try {
    await provider.ok('POST', `/bookings/${bookingId}/accept`)
    await page.reload()
    await expect(page.getByText(/Confirmed\. Your arrival code will be ready/)).toBeVisible()

    await provider.ok('POST', `/bookings/${bookingId}/start-travel`)
    await page.reload()
    await expect(page.getByText(`${workerName} is on the way.`)).toBeVisible()
    await expect(page.getByText('Arrival code')).toBeVisible()
    const arrivalCode = (await page.getByText(/^\d{4,6}$/).first().textContent())!.trim()

    // The worker types the code the customer reads out, does the job and hands it in.
    await provider.ok('POST', `/bookings/${bookingId}/verify-arrival`, { code: arrivalCode })
    await provider.ok('POST', `/bookings/${bookingId}/start-work`)
    await provider.ok('POST', `/bookings/${bookingId}/submit-work`, { notes: 'Washer replaced (E2E check).' })
  } finally {
    await provider.dispose()
  }

  // The customer checks the work and confirms.
  await page.reload()
  await expect(page.getByText(/says the work is done/)).toBeVisible()
  await page.getByRole('link', { name: 'Check and confirm' }).click()
  await expect(page.getByRole('heading', { name: 'Check the work' })).toBeVisible()
  await page.getByRole('button', { name: 'Confirm work is complete' }).click()
  await page.getByRole('alertdialog').getByRole('button').first().click()
  await expect(page.getByText('Thank you. The booking is completed.')).toBeVisible()

  // History shows every step.
  for (const step of ['Booking request sent', 'Accepted', 'On the way', 'Arrived', 'Work started', 'Work submitted', 'Completion confirmed']) {
    await expect(page.getByRole('region', { name: 'History' }).getByText(step, { exact: true })).toBeVisible()
  }

  // Review the job.
  await page.getByRole('link', { name: 'Write a review' }).click()
  await page.getByRole('radio', { name: /5 out of 5 stars/ }).check()
  await page.getByLabel('Comment (optional)').fill('Quick and tidy. (E2E check)')
  await page.getByRole('button', { name: 'Submit review' }).click()
  await expect(page.getByText('Thanks for your review.')).toBeVisible()

  // The booking is now under Past in My bookings.
  await page.goto('/bookings')
  await page.getByRole('tab', { name: 'Past' }).click()
  await expect(page.locator(`a[href="/bookings/${bookingId}"]`)).toBeVisible()
})

function escape(text: string) {
  return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
}
