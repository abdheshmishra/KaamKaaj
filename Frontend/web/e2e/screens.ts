import type { Page } from '@playwright/test'

/** One customer screen to visit in the size, state and offline checks. */
export interface Screen {
  name: string
  path: string
  /** Pages in the simple layout (sign-in, booking steps) have a back arrow instead of the main menu. */
  focus?: boolean
  /** Fixed text that needs nothing from the server, so it has no loading or error state. */
  noData?: boolean
}

/**
 * Every customer screen of Phase 5, with real ids taken from the dev customer's own data so the pages have content.
 * Chat, notifications, payment and account deletion are not in Phase 5 (D-067).
 */
export async function customerScreens(page: Page): Promise<Screen[]> {
  const href = async (path: string, selector: string) => {
    await page.goto(path)
    const link = page.locator(selector).first()
    await link.waitFor()
    return (await link.getAttribute('href'))!
  }

  const category = await href('/', 'a[href^="/categories/"]')
  const service = await href(category, 'a[href^="/services/"]')
  const serviceId = service.split('/')[2]
  await page.goto('/bookings')
  await page.getByRole('tab', { name: 'Past' }).click()
  const booking = await (async () => {
    const link = page.locator('a[href^="/bookings/"]').first()
    await link.waitFor()
    return (await link.getAttribute('href'))!
  })()
  const caseLink = await href('/account/cases', 'a[href^="/cases/"]:not([href="/cases/new"])')
  const quote = await href('/quotes', 'a[href^="/quotes/"]')
  const provider = await href(`${booking}`, 'a[href^="/providers/"]')

  return [
    { name: 'home', path: '/' },
    { name: 'category', path: category },
    { name: 'service', path: service },
    { name: 'where-when', path: `/services/${serviceId}/book` },
    { name: 'provider-profile', path: provider },
    { name: 'bookings', path: '/bookings' },
    { name: 'booking-detail', path: booking },
    { name: 'quote-requests', path: '/quotes' },
    { name: 'quote-request', path: quote },
    { name: 'compare-quotes', path: `${quote}/compare` },
    { name: 'account', path: '/account' },
    { name: 'profile', path: '/account/profile' },
    { name: 'switch-role', path: '/account/roles' },
    { name: 'addresses', path: '/account/addresses' },
    { name: 'address-new', path: '/account/addresses/new' },
    { name: 'my-reviews', path: '/account/reviews' },
    { name: 'my-cases', path: '/account/cases' },
    { name: 'case-detail', path: caseLink },
    { name: 'new-case', path: '/cases/new' },
    { name: 'help', path: '/help', noData: true },
    { name: 'quote-form', path: `/services/${serviceId}/quotes/new`, focus: true },
  ]
}


/** A past job from the provider's job list (the list opens on another tab, so switch to Past first). */
async function pastJob(page: Page) {
  await page.goto('/work/jobs?tab=past')
  const link = page.locator('a[href^="/work/jobs/"]').first()
  await link.waitFor()
  return (await link.getAttribute('href'))!
}

/**
 * Every provider screen an individual worker uses (Phase 6; earnings and payouts from Phase 9), with real ids from Sita S. (sample)'s own jobs. A price
 * request page is added when Sita has one open.
 */
export async function workerScreens(page: Page): Promise<Screen[]> {
  const job = await pastJob(page)
  await page.goto('/work/jobs?tab=inbox')
  // Wait for the list itself (the page keeps refreshing in the background, so the network is never quiet for long).
  const panel = page.getByRole('tabpanel')
  const requestLink = panel.locator('a[href^="/work/requests/"]').first()
  await requestLink.or(panel.locator('a[href^="/work/jobs/"]').first()).or(panel.getByText('No new requests right now.')).first().waitFor()
  const request = await requestLink.count() ? await requestLink.getAttribute('href') : null
  return [
    { name: 'work-home', path: '/work' },
    { name: 'work-jobs', path: '/work/jobs' },
    { name: 'work-job-detail', path: job },
    ...(request ? [{ name: 'work-request', path: request }] : []),
    { name: 'work-profile', path: '/work/profile' },
    { name: 'work-services', path: '/work/profile/services' },
    { name: 'work-areas', path: '/work/profile/areas' },
    { name: 'work-hours', path: '/work/profile/hours' },
    { name: 'work-days-off', path: '/work/profile/days-off' },
    { name: 'work-reviews', path: '/work/reviews' },
    { name: 'work-earnings', path: '/work/earnings' },
    { name: 'work-payouts', path: '/work/payouts' },
    { name: 'work-account', path: '/work/account' },
  ]
}

/** Every company admin screen (Phase 6), with a real job of "Sample Cleaners (sample)". */
export async function adminScreens(page: Page): Promise<Screen[]> {
  const job = await pastJob(page)
  return [
    { name: 'company-home', path: '/work' },
    { name: 'company-jobs', path: '/work/jobs' },
    { name: 'company-job-detail', path: job },
    { name: 'company-assign', path: `${job}/assign` },
    { name: 'company-team', path: '/work/team' },
    { name: 'company-invite', path: '/work/team/invite' },
    { name: 'company-profile', path: '/work/profile' },
    { name: 'company-services', path: '/work/profile/services' },
    { name: 'company-reviews', path: '/work/reviews' },
    { name: 'company-account', path: '/work/account' },
  ]
}
