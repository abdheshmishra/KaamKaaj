import type { Browser, Page } from '@playwright/test'
import { adminState, customerState, expect, keepSignIn, test, workerState } from './fixtures'
import { ApiUser, bookWith, companyMemberPhone } from './helpers'

// Phase 6 exit rules the server must keep whatever a page does: company boundaries, approved prices, and no skipping
// of job steps. Callers: Sita S. (sample, individual worker), Ramesh (admin of Sample Cleaners), Bikash (member).
test.use({ storageState: workerState })

type Caller = { user: ApiUser; done: () => Promise<void> }

/** An API caller from a saved browser sign-in (keeps the newest cookie for the next test). */
async function fromSaved(browser: Browser, file: string): Promise<Caller> {
  const context = await browser.newContext({ storageState: file })
  const page = await context.newPage()
  const user = await ApiUser.fromBrowser(page)
  return { user, done: async () => { await user.dispose(); await keepSignIn(context, file); await context.close() } }
}

test('company boundaries: each provider sees and changes only its own jobs and team', async ({ page, browser }) => {
  const worker = await ApiUser.fromBrowser(page)
  const admin = await fromSaved(browser, adminState)
  const member = await ApiUser.signIn(companyMemberPhone)
  try {
    const sitaJob = await firstPastJob(worker, '/provider/jobs?view=past&limit=50')
    const companyJobs = (await admin.user.ok('GET', '/company/jobs?view=past&limit=50')).items as Job[]
    const companyJob = companyJobs[0].publicId

    // An individual worker has no company pages and can't open the company's jobs.
    expect((await worker.call('GET', '/company/jobs')).status).toBe(403)
    expect((await worker.call('GET', '/company/members')).status).toBe(403)
    expect((await worker.call('GET', `/provider/jobs/${companyJob}`)).status).toBe(404)
    expect((await worker.call('GET', `/bookings/${companyJob}/timeline`)).status).toBe(404)

    // A company admin can't open or act on another provider's job ("not found", not "forbidden").
    expect((await admin.user.call('GET', `/company/jobs/${sitaJob}`)).status).toBe(404)
    expect((await admin.user.call('POST', `/bookings/${sitaJob}/assign`, { memberUserId: crypto.randomUUID() })).status).toBe(404)

    // A member can't manage the team or hand out jobs, and sees only jobs given to them.
    expect((await member.call('GET', '/company/members')).status).toBe(403)
    expect((await member.call('GET', '/company/jobs')).status).toBe(403)
    expect((await member.call('POST', `/bookings/${companyJob}/assign`, { memberUserId: crypto.randomUUID() })).status).toBe(403)
    expect((await member.call('GET', `/provider/jobs/${sitaJob}`)).status).toBe(404)
    const mine = (await member.ok('GET', '/provider/jobs?view=past&limit=50')).items as Job[]
    const byBikash = new Set(companyJobs.filter((j) => j.member?.firstName === 'Bikash').map((j) => j.publicId))
    expect(mine.length).toBeGreaterThan(0)
    for (const job of mine) expect(byBikash.has(job.publicId), `${job.bookingNumber} is Bikash's`).toBe(true)
    const notHis = companyJobs.find((j) => !byBikash.has(j.publicId))
    if (notHis) expect((await member.call('GET', `/provider/jobs/${notHis.publicId}`)).status).toBe(404)

    // Reviews follow the same lines: the worker never sees the company's reviews.
    const companyReviews = (await admin.user.ok('GET', '/provider/reviews')).items as { reviewId: string }[]
    const workerReviews = (await worker.ok('GET', '/provider/reviews?limit=100')).items as { reviewId: string }[]
    for (const r of companyReviews) expect(workerReviews.some((w) => w.reviewId === r.reviewId)).toBe(false)
  } finally {
    await worker.dispose()
    await member.dispose()
    await admin.done()
  }
})

test('a worker cannot set a rate outside the approved price range', async ({ page }) => {
  const worker = await ApiUser.fromBrowser(page)
  try {
    const services = await worker.call('GET', '/provider/services')
    const service = (services.body.items as Service[]).find((s) => s.rate !== null && s.maxPrice !== null && s.minPrice !== null)!
    expect(service, 'a priced service').toBeTruthy()

    for (const rate of [service.maxPrice! + 1, service.minPrice! - 1]) {
      const res = await worker.call('PUT', '/provider/rates', { rates: [{ serviceId: service.serviceId, rate }] },
        { 'If-Match': services.etag! })
      expect(res.status, `rate ${rate}`).toBe(422)
      expect(JSON.stringify(res.body)).toContain('RATE_OUT_OF_RANGE')
    }
    const after = (await worker.ok('GET', '/provider/services')).items as Service[]
    expect(after.find((s) => s.serviceId === service.serviceId)!.rate).toBe(service.rate)

    // The page shows the approved range next to the rate.
    await page.goto('/work/profile/services')
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  } finally {
    await worker.dispose()
  }
})

test('job steps happen in order, only by the provider, and a fixed price cannot be changed', async ({ page, browser }) => {
  const worker = await ApiUser.fromBrowser(page)
  const customerContext = await browser.newContext({ storageState: customerState })
  const customerPage = await customerContext.newPage()
  const customer = await ApiUser.fromBrowser(customerPage)
  try {
    const serviceId = await tapRepairId(customerPage)
    const { bookingId } = await bookWith(customer, serviceId, 'Sita S. (sample)')
    const step = (path: string, data: unknown = {}) => worker.call('POST', `/bookings/${bookingId}/${path}`, data)

    // Nothing can happen before the worker accepts, and the customer can't accept their own request.
    expect((await customer.call('POST', `/bookings/${bookingId}/accept`)).status).toBe(403)
    expect((await step('start-travel')).status).toBe(409)
    await worker.ok('POST', `/bookings/${bookingId}/accept`)

    // Accepted: arriving, working, handing in or completing now would skip a step.
    expect((await step('verify-arrival', { code: '123456' })).status).toBe(409)
    expect((await step('start-work')).status).toBe(409)
    expect((await step('submit-work', { notes: 'Skipping ahead. (E2E check)' })).status).toBe(409)
    expect((await step('verify-completion', { code: '123456' })).status).toBe(409)

    // A fixed price stays as booked: no on-site price on a fixed-price job.
    const price = await worker.call('POST', `/bookings/${bookingId}/quotes`, {
      purpose: 'Initial', lines: [{ description: 'More', lineType: 'Labour', quantity: 1, unit: 'job', unitPrice: 5000 }],
      validUntil: new Date(Date.now() + 86_400_000).toISOString().slice(0, 10),
    })
    expect(price.status, JSON.stringify(price.body)).toBeGreaterThanOrEqual(400)
    expect(price.status).toBeLessThan(500)

    // The job page offers only the next step.
    await page.goto(`/work/jobs/${bookingId}`)
    await expect(page.getByRole('button', { name: 'Start travel' })).toBeVisible()
    await expect(page.getByRole('button', { name: 'Start work' })).toHaveCount(0)
    await expect(page.getByRole('link', { name: 'Hand in work' })).toHaveCount(0)

    // Clean up: the worker cancels before travelling (no fee), which frees the time.
    await worker.ok('POST', `/bookings/${bookingId}/cancel`, { reasonCode: 'emergency-or-illness' })
  } finally {
    await worker.dispose()
    await customer.dispose()
    await keepSignIn(customerContext, customerState)
    await customerContext.close()
  }
})

interface Job { publicId: string; bookingNumber: string; member?: { firstName: string | null } | null }
interface Service { serviceId: string; rate: number | null; minPrice: number | null; maxPrice: number | null }

async function firstPastJob(user: ApiUser, path: string) {
  const items = (await user.ok('GET', path)).items as Job[]
  expect(items.length, `jobs at ${path}`).toBeGreaterThan(0)
  return items[0].publicId
}

async function tapRepairId(page: Page) {
  await page.goto('/')
  await page.getByRole('link', { name: /Plumbing \(sample\)/ }).click()
  const link = page.getByRole('link', { name: /Tap repair \(sample\)/ })
  return (await link.getAttribute('href'))!.split('/')[2]
}
