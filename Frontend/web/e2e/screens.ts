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
