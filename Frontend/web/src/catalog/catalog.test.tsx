import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

beforeEach(() => {
  // 08:45 on 15 Dec 2026 in Kathmandu; only the clock is faked so timers still run.
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-15T03:00:00Z'))
})
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
  sessionStorage.clear()
})

const tap = {
  serviceId: 's1', name: 'Tap repair', description: 'Fix a leaking tap', bookingMode: 'Both', priceBasis: 'Fixed',
  minPrice: 400, maxPrice: 900, unitName: null, minHours: null,
}
const cleaning = {
  serviceId: 's2', name: 'Home cleaning', description: null, bookingMode: 'FixedPrice', priceBasis: 'PerHour',
  minPrice: 300, maxPrice: 600, unitName: null, minHours: 2,
}
const refit = {
  serviceId: 's3', name: 'Bathroom refit', description: null, bookingMode: 'Quotation', priceBasis: null,
  minPrice: null, maxPrice: null, unitName: null, minHours: null,
}
const plumbing = { categoryId: 'c1', name: 'Plumbing', nameEn: 'Plumbing', description: null, icon: null, sortOrder: 1 }
const detail = (s: typeof tap, extra: Record<string, unknown> = {}) => ({
  ...s, category: { categoryId: 'c1', name: 'Plumbing' }, whatsIncluded: 'Washer and cartridge replacement',
  defaultDurationMinutes: 60, maxQuantity: 10, visitFee: 200, inspectionFee: null,
  feeDisclosure: 'Paid only if you cancel after the provider starts travelling.', isActive: true, ...extra,
})

const areas = {
  'GET /geo/areas?level=Province&enabledOnly=true': { body: { items: [{ id: 801, name: 'Sample Province', nameEn: '' }] } },
  'GET /geo/areas?level=District&parentId=801&enabledOnly=true': { body: { items: [{ id: 8001, name: 'Sample District', nameEn: '' }] } },
  'GET /geo/areas?level=Municipality&parentId=8001&enabledOnly=true': { body: { items: [{ id: 80001, name: 'Sample Metro', nameEn: '' }] } },
  'GET /geo/areas?level=Ward&parentId=80001&enabledOnly=true': {
    body: { items: [{ id: 11, name: '4', nameEn: '', wardNo: 4, isEnabled: true }, { id: 12, name: '5', nameEn: '', wardNo: 5, isEnabled: true }] },
  },
}
const slots = {
  date: '2026-12-15', responseWindows: { sameDayMinutes: 30, scheduledMinutes: 240 }, slotMinutes: 60,
  slots: [
    { slotStartUtc: '2026-12-15T02:15:00Z', slotEndUtc: '2026-12-15T03:15:00Z', localStart: '08:00', hasAvailableProvider: true },
    { slotStartUtc: '2026-12-15T04:15:00Z', slotEndUtc: '2026-12-15T05:15:00Z', localStart: '10:00', hasAvailableProvider: true },
    { slotStartUtc: '2026-12-15T05:15:00Z', slotEndUtc: '2026-12-15T06:15:00Z', localStart: '11:00', hasAvailableProvider: false },
  ],
}
const sita = {
  providerId: 'p1', type: 'Individual', displayName: 'Sita S.', photo: null, badges: ['PhoneVerified', 'IdVerified'],
  ratingAverage: null, ratingCount: 0, completedJobCount: 0, memberSince: '2026-11-01', isNew: true,
  priceBasis: 'Fixed', rate: 500, unitName: null, estimatedTotal: 500, freeAtSlot: true, nextAvailableAtUtc: '2026-12-15T04:15:00Z',
}

describe('home (C-02)', () => {
  it('shows categories, and search finds services with their starting price', async () => {
    fakeApi({
      'GET /catalog/categories': { body: { items: [plumbing] } },
      'GET /catalog/search': (call) => ({
        body: call.path.includes('q=tap') ? { categories: [], services: [{ ...tap, categoryName: 'Plumbing' }] }
          : { categories: [], services: [] },
      }),
    })
    const user = userEvent.setup()
    renderApp('/')

    expect(await screen.findByRole('link', { name: /Plumbing/ })).toHaveAttribute('href', '/categories/c1')
    await user.type(screen.getByLabelText('Search services'), 'tap')
    const result = await screen.findByRole('link', { name: /Tap repair/ })
    expect(result).toHaveAttribute('href', '/services/s1')
    expect(within(result).getByText('From Rs. 400')).toBeInTheDocument()

    await user.clear(screen.getByLabelText('Search services'))
    await user.type(screen.getByLabelText('Search services'), 'xyz')
    expect(await screen.findByText("No services match 'xyz'.")).toBeInTheDocument()
  })

  it('greets a signed-in customer by first name', async () => {
    fakeApi({ 'GET /auth/me': { body: me() }, 'GET /catalog/categories': { body: { items: [] } } })
    renderApp('/', { signedIn: true })
    expect(await screen.findByRole('heading', { name: 'Namaste, Sita' })).toBeInTheDocument()
    expect(screen.getByText("Services aren't available right now. Please check back later.")).toBeInTheDocument()
  })
})

describe('category and service pages (C-03, C-04)', () => {
  it('lists services with price lines by basis and booking-type tags', async () => {
    fakeApi({
      'GET /catalog/categories/c1/services': {
        body: { category: { categoryId: 'c1', name: 'Plumbing', description: 'Taps and pipes' }, items: [tap, cleaning, refit] },
      },
    })
    renderApp('/categories/c1')

    expect(await screen.findByRole('heading', { name: 'Plumbing' })).toBeInTheDocument()
    const cards = screen.getAllByRole('listitem')
    expect(within(cards[0]).getByText('From Rs. 400')).toBeInTheDocument()
    expect(within(cards[0]).getByText('Fixed price')).toBeInTheDocument()
    expect(within(cards[0]).getByText('Get quotes')).toBeInTheDocument()
    expect(within(cards[1]).getByText('From Rs. 300/hour (min 2 h)')).toBeInTheDocument()
    expect(within(cards[2]).getByText('Price by quote')).toBeInTheDocument()
    expect(within(cards[2]).queryByText('Fixed price')).not.toBeInTheDocument()
  })

  it('explains the price, shows the visit fee in the admin wording, and offers Book now', async () => {
    fakeApi({ 'GET /catalog/services/s1': { body: detail(tap) } })
    renderApp('/services/s1')

    expect(await screen.findByText('Providers charge Rs. 400 – Rs. 900 for this job.')).toBeInTheDocument()
    expect(screen.getByText('Washer and cartridge replacement')).toBeInTheDocument()
    expect(screen.getByText('Rs. 200')).toBeInTheDocument()
    expect(screen.getByText('Paid only if you cancel after the provider starts travelling.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Book now' })).toHaveAttribute('href', '/services/s1/book')
  })

  it('offers no Book now for a quote-only service, and says when a service has been withdrawn', async () => {
    fakeApi({
      'GET /catalog/services/s3': { body: detail(refit as unknown as typeof tap, { visitFee: null }) },
      'GET /catalog/services/s1': { body: detail(tap, { isActive: false }) },
    })
    const router = renderApp('/services/s3')
    expect(await screen.findByText('Providers send you a quote; you choose one before any work starts.')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Book now' })).not.toBeInTheDocument()
    expect(screen.queryByText('Visit fee')).not.toBeInTheDocument()

    await router.navigate('/services/s1')
    expect(await screen.findByText('This service is no longer available.')).toBeInTheDocument()
  })
})

describe('choosing place and time (C-05 first part)', () => {
  it('lets a visitor pick an area and a free time, then shows the providers for it', async () => {
    const api = fakeApi({
      'GET /catalog/services/s1': { body: detail(tap) },
      ...areas,
      'GET /catalog/services/s1/slots': { body: slots },
      'GET /providers/search': { body: { totalCount: 1, nextCursor: null, items: [sita] } },
    })
    const user = userEvent.setup()
    const router = renderApp('/services/s1/book')

    expect(await screen.findByRole('heading', { name: 'Book Tap repair' })).toBeInTheDocument()
    expect(screen.getByText('Choose where the work is to see free times.')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByLabelText('Municipality')).toHaveValue('80001'))
    await waitFor(() => expect(within(screen.getByLabelText('Ward')).getAllByRole('option').length).toBeGreaterThan(1))
    await user.selectOptions(screen.getByLabelText('Ward'), '11')

    // The 08:00 slot is already past; 11:00 has nobody free.
    const ten = await screen.findByRole('button', { name: '10:00 AM' })
    expect(screen.queryByRole('button', { name: '8:00 AM' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: /11:00 AM/ })).toBeDisabled()
    expect(api.find('GET', '/catalog/services/s1/slots')[0].path).toContain('wardId=11&date=2026-12-15')

    await user.click(ten)
    expect(screen.getByText('Providers have 30 minutes to respond to same-day requests.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'See available providers' }))
    expect(screen.getByText('Describe the problem.')).toBeInTheDocument()
    expect(screen.getByText('Sign in to add photos. You can add them on the next steps.')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Describe the problem'), 'Kitchen tap drips all night')
    await user.click(screen.getByRole('button', { name: 'See available providers' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/services/s1/providers'))
    expect(await screen.findByText('1 provider')).toBeInTheDocument()
    const card = screen.getByRole('link', { name: 'Sita S.' }).closest('li')!
    expect(within(card).getByText('New')).toBeInTheDocument()
    expect(within(card).getByText('✓ ID verified')).toBeInTheDocument()
    expect(within(card).queryByText(/Phone verified/)).not.toBeInTheDocument()
    expect(within(card).getByText('Rs. 500 fixed')).toBeInTheDocument()
    expect(within(card).getByText('Free at 10:00 AM')).toBeInTheDocument()
    const search = api.find('GET', '/providers/search')[0].path
    expect(search).toContain('wardId=11')
    expect(search).toContain('slotStartUtc=2026-12-15T04%3A15%3A00Z')
  })

  it('asks for hours on a per-hour service and refuses fewer than the minimum', async () => {
    fakeApi({
      'GET /catalog/services/s2': { body: detail(cleaning as unknown as typeof tap) },
      ...areas,
      'GET /catalog/services/s2/slots': { body: slots },
    })
    const user = userEvent.setup()
    renderApp('/services/s2/book')

    const hours = await screen.findByLabelText('Estimated hours (minimum 2)')
    expect(hours).toHaveValue('2')
    await user.clear(hours)
    await user.type(hours, '1')
    expect(screen.getByText('Enter a whole number from 2 to 10.')).toBeInTheDocument()
  })

  it("uses a signed-in customer's main address and keeps the choice for the provider search", async () => {
    const address = {
      addressId: 'a1', label: 'Home', streetLandmark: 'Near the temple',
      ward: { wardId: 11, wardNo: 4, municipality: { municipalityId: 80001, name: 'Sample Metro' },
        district: { districtId: 8001, name: 'Sample District' }, isEnabled: true },
      hasPin: false, isDefault: true, etag: 'e1',
    }
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /me/addresses': { body: { items: [address] } },
      'GET /catalog/services/s1': { body: detail(tap) },
      'GET /catalog/services/s1/slots': { body: slots },
    })
    renderApp('/services/s1/book', { signedIn: true })

    expect(await screen.findByRole('radio', { name: /Home/ })).toBeChecked()
    await screen.findByRole('button', { name: '10:00 AM' })
    expect(api.find('GET', '/catalog/services/s1/slots')[0].path).toContain('wardId=11')
  })
})

describe('provider results and profile (C-06, C-07)', () => {
  const results = '/services/s1/providers?wardId=11&start=2026-12-15T04:15:00Z&end=2026-12-15T05:15:00Z'

  it('re-asks the server when a filter changes, and offers to clear filters when nothing matches', async () => {
    const api = fakeApi({
      'GET /catalog/services/s1': { body: detail(tap) },
      'GET /providers/search': (call) => ({
        body: call.path.includes('type=Company') ? { totalCount: 0, nextCursor: null, items: [] }
          : { totalCount: 1, nextCursor: null, items: [sita] },
      }),
    })
    const user = userEvent.setup()
    renderApp(results)

    expect(await screen.findByText('1 provider')).toBeInTheDocument()
    await user.click(screen.getByText('Filters (0)'))
    await user.selectOptions(screen.getByLabelText('Provider type'), 'Company')
    expect(await screen.findByText('No providers match your filters.')).toBeInTheDocument()
    expect(api.find('GET', '/providers/search').at(-1)!.path).toContain('type=Company')

    await user.click(screen.getAllByRole('button', { name: 'Clear filters' })[0])
    expect(await screen.findByText('1 provider')).toBeInTheDocument()
  })

  it('says so when nobody is free, with a way back to choose another time', async () => {
    fakeApi({
      'GET /catalog/services/s1': { body: detail(tap) },
      'GET /providers/search': { body: { totalCount: 0, nextCursor: null, items: [] } },
    })
    renderApp(results)
    expect(await screen.findByText('No providers are free for this slot in your area.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Try another time' })).toHaveAttribute('href', '/services/s1/book')
  })

  it('shows what each label means, rates, areas and the next free times', async () => {
    fakeApi({
      'GET /providers/p1': {
        body: {
          providerId: 'p1', type: 'Individual', displayName: 'Sita S.', photo: null, bio: null, memberSince: '2026-11-01',
          isBookable: true, badges: [{ badgeId: 'b1', badge: 'IdVerified', categoryId: null, categoryName: null }],
          ratingAverage: 4.6, ratingCount: 23, isNew: false, completedJobCount: 31,
          services: [{ serviceId: 's2', name: 'Home cleaning', categoryName: 'Cleaning', bookingMode: 'FixedPrice',
            priceBasis: 'PerHour', rate: 400, unitName: null, minHours: 2 }],
          areas: [{ municipalityId: 80001, municipalityName: 'Sample Metro', wardNos: [1, 2, 3] }],
        },
      },
      'GET /providers/p1/availability': { body: { items: [{ slotStartUtc: '2026-12-16T03:15:00Z', slotEndUtc: '2026-12-16T04:15:00Z' }] } },
      'GET /providers/p1/reviews': { body: { summary: { ratingAverage: 4.6, ratingCount: 23 }, items: [], nextCursor: null } },
    })
    const user = userEvent.setup()
    renderApp('/providers/p1?service=s1&wardId=11&start=2026-12-15T04:15:00Z&end=2026-12-15T05:15:00Z')

    expect(await screen.findByRole('heading', { name: 'Sita S.' })).toBeInTheDocument()
    expect(screen.getByText('Member since November 2026')).toBeInTheDocument()
    expect(screen.getByText('31 jobs completed')).toBeInTheDocument()
    expect(screen.getByLabelText('Rated 4.6 out of 5 from 23 reviews')).toBeInTheDocument()
    await user.click(screen.getByText('✓ ID verified'))
    expect(screen.getByText(/compared the citizenship certificate or national ID with a live selfie/)).toBeVisible()
    expect(screen.getByText('Rs. 400 per hour')).toBeInTheDocument()
    expect(screen.getByText('Ward 1, 2, 3')).toBeInTheDocument()
    expect(await screen.findByText('Wed 16 Dec, 9:00 AM')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to results' })).toHaveAttribute('href', expect.stringContaining('/services/s1/providers?wardId=11'))
  })
})
