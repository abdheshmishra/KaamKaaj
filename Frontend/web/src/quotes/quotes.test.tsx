import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-15T03:00:00Z')) // 08:45 in Kathmandu.
})
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
  sessionStorage.clear()
})

const service = {
  serviceId: 's2', name: 'Bathroom refit', description: null, bookingMode: 'Quotation', priceBasis: null, minPrice: null,
  maxPrice: null, unitName: null, minHours: null, category: { categoryId: 'c1', name: 'Plumbing' }, whatsIncluded: null,
  defaultDurationMinutes: null, maxQuantity: null, visitFee: null, inspectionFee: null, feeDisclosure: null, isActive: true,
}
const address = {
  addressId: 'a1', label: 'Home', streetLandmark: 'Near the temple',
  ward: { wardId: 11, wardNo: 4, municipality: { municipalityId: 80001, name: 'Sample Metro' },
    district: { districtId: 8001, name: 'Sample District' }, isEnabled: true },
  hasPin: false, isDefault: false, etag: 'e1',
}
const sita = { publicId: 'p1', displayName: 'Sita S.', type: 'Individual', photoUrl: null }
const hari = { publicId: 'p2', displayName: 'Hari T.', type: 'Individual', photoUrl: null }
const version = (overrides: Record<string, unknown> = {}) => ({
  quoteId: 'q1', purpose: 'Initial', versionNo: 1, status: 'Submitted',
  items: [
    { lineNo: 1, itemType: 'Labour', description: 'Remove old tiles', quantity: 1, unit: null, unitPrice: 6000, amount: 6000 },
    { lineNo: 2, itemType: 'Materials', description: 'New tiles', quantity: 20, unit: 'sq ft', unitPrice: 300, amount: 6000 },
  ],
  subtotalsByType: { labour: 6000, materials: 6000, travel: 0, other: 0 }, subtotal: 12000, discount: 0, total: 12000,
  estimatedDuration: '2 days', validUntilUtc: '2026-12-22T03:00:00Z', isExpired: false, termsText: 'Half the materials paid on day one.',
  proposedSlotStartUtc: '2026-12-17T04:15:00Z', proposedSlotEndUtc: '2026-12-17T12:15:00Z', submittedAtUtc: '2026-12-15T02:00:00Z',
  decision: { decidedByRole: null, decidedAtUtc: null, channel: null }, ...overrides,
})
const offer = {
  offerId: 'o1', provider: hari, fee: 500, termsText: 'The fee is taken off the quote if you go ahead.',
  proposedSlotStartUtc: '2026-12-16T04:15:00Z', proposedSlotEndUtc: '2026-12-16T05:15:00Z', validUntilUtc: '2026-12-20T03:00:00Z', status: 'Offered',
}
const request = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'r1', status: 'QuotesReceived', service: { publicId: 's2', name: 'Bathroom refit' }, description: 'Refit the whole bathroom',
  photos: [], address: { label: 'Home', text: 'Sample Metro-4' }, preferredFromUtc: '2026-12-15T03:01:00Z',
  preferredToUtc: '2026-12-22T18:14:00Z', preferredTimeOfDay: 'Morning', budgetMin: null, budgetMax: 15000,
  expiresAtUtc: '2026-12-22T03:00:00Z', invitedCount: 3, declinedCount: 0,
  quotes: [{ quoteId: 'q1', provider: sita, latestVersionNo: 2, total: 11000, validUntilUtc: '2026-12-22T03:00:00Z', status: 'Submitted',
    proposedSlotStartUtc: null, proposedSlotEndUtc: null }],
  inspectionOffers: [offer], bookedBookingId: null, allowedActions: ['select-quote', 'select-inspection', 'cancel-request'], ...overrides,
})
const compared = {
  items: [{
    quoteId: 'q1', provider: { ...sita, labels: ['IdVerified'], ratingAverage: null, ratingCount: 0, completedJobCount: 4 },
    latest: version({ versionNo: 2, total: 11000, discount: 1000, subtotal: 12000 }), versions: [version(), version({ versionNo: 2, total: 11000, discount: 1000 })],
  }],
}
const bookingDetail = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'b9', bookingNumber: 'BK-1009', bookingType: 'Inspection', status: 'QuotationPending', allowedActions: ['cancel'],
  service: { publicId: 's2', name: 'Bathroom refit' }, quantity: null, slotStartUtc: '2026-12-16T04:15:00Z',
  slotEndUtc: '2026-12-16T05:15:00Z', address: { label: 'Home', text: 'Near the temple, Sample Metro-4', wardId: 11 },
  description: 'Refit the whole bathroom', photos: [], provider: hari, member: null,
  contact: { providerPhone: null, memberPhone: null, companyPhone: null }, paymentMethod: 'Cash',
  priceSummary: { baseAmount: 500, currentTotal: 500, visitFee: null }, responseDueAtUtc: null,
  assignDueAtUtc: null, cancellation: null, completedAtUtc: null, ...overrides,
})
const emptyTimeline = { items: [], nextCursor: null }
const afterInspection = { quoteId: 'q7', purpose: 'AfterInspection', latest: version({ quoteId: 'q7', purpose: 'AfterInspection', total: 9000 }), versions: [version({ quoteId: 'q7', purpose: 'AfterInspection', total: 9000 })] }

describe('getting quotes (C-09)', () => {
  it('shows Get quotes on a quote-only service and asks visitors to sign in', async () => {
    fakeApi({ 'GET /catalog/services/s2': { body: service } })
    const user = userEvent.setup()
    const router = renderApp('/services/s2')
    await user.click(await screen.findByRole('link', { name: 'Get quotes' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/sign-in'))
    expect(await screen.findByText('Sign in to ask for quotes.')).toBeInTheDocument()
  })

  it('sends the request once after asking, with days in Nepal time, then opens it', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /catalog/services/s2': { body: service },
      'GET /me/addresses': { body: { items: [address] } },
      'POST /job-requests': { status: 201, body: { publicId: 'r1', status: 'Open', expiresAtUtc: '2026-12-22T03:00:00Z', invitedCount: 3 } },
      'GET /job-requests/r1': { body: request({ status: 'Open', quotes: [], inspectionOffers: [] }) },
    })
    const user = userEvent.setup()
    const router = renderApp('/services/s2/quotes/new', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Get quotes — Bathroom refit' })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: /Home/ })).toBeChecked() // The only served address.
    await user.click(screen.getByRole('button', { name: 'Send request' }))
    expect(screen.getByRole('alert')).toHaveTextContent('at least 10 characters')
    expect(api.find('POST', '/job-requests')).toHaveLength(0)

    await user.type(screen.getByLabelText('Describe the job'), 'Refit the whole bathroom')
    await user.click(screen.getByText('Morning'))
    await user.type(screen.getByLabelText('Budget (optional)'), '15,000')
    await user.click(screen.getByRole('button', { name: 'Send request' }))
    const dialog = screen.getByRole('alertdialog', { name: /Up to 5 providers will be invited/ })
    await user.click(within(dialog).getByRole('button', { name: 'Send request' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/quotes/r1'))
    const [call] = api.find('POST', '/job-requests')
    expect(call.headers['Idempotency-Key']).toBeTruthy()
    expect(call.body).toEqual({
      serviceId: 's2', description: 'Refit the whole bathroom', addressId: 'a1', uploadIds: [],
      preferredFromUtc: '2026-12-15T03:01:00.000Z', // Today starts a minute from now.
      preferredToUtc: '2026-12-22T18:14:00.000Z', // 22 Dec 23:59 in Kathmandu.
      preferredTimeOfDay: 'Morning', budgetMax: 15000,
    })
    expect(await screen.findByText('Request sent. We’ll show the quotes here as they arrive.')).toBeInTheDocument()
    expect(screen.getByText('Providers invited: 3 · Quotes: 0 · Inspection offers: 0')).toBeInTheDocument()
  })
})

describe('a quote request (C-10)', () => {
  it('lists quotes and inspection offers and can be cancelled after asking', async () => {
    let current = request()
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /job-requests/r1': () => ({ body: current }),
      'POST /job-requests/r1/cancel': () => {
        current = request({ status: 'Cancelled', allowedActions: [] })
        return { body: { publicId: 'r1', status: 'Cancelled', allowedActions: [] } }
      },
    })
    const user = userEvent.setup()
    renderApp('/quotes/r1', { signedIn: true })

    expect(await screen.findByText('Quotes to compare')).toBeInTheDocument()
    expect(screen.getByText('Open until Tue 22 Dec · 7 days left')).toBeInTheDocument()
    expect(screen.getByText('Providers invited: 3 · Quotes: 1 · Inspection offers: 1')).toBeInTheDocument()
    expect(screen.getByText('Rs. 11,000')).toBeInTheDocument()
    expect(screen.getByText('Inspection fee Rs. 500')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Compare and choose' })).toHaveAttribute('href', '/quotes/r1/compare')

    await user.click(screen.getByRole('button', { name: 'Cancel request' }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Cancel request' }))
    expect(await screen.findByText(/You cancelled this request./)).toBeInTheDocument()
    expect(api.find('POST', '/job-requests/r1/cancel')).toHaveLength(1)
  })
})

describe('compare and choose (C-16)', () => {
  const routes = {
    'GET /auth/me': { body: me() },
    'GET /job-requests/r1': { body: request() },
    'GET /job-requests/r1/quotes': { body: compared },
    'GET /bookings/b9': { body: bookingDetail({ bookingType: 'Quotation', status: 'Requested' }) },
    'GET /bookings/b9/timeline': { body: emptyTimeline },
    'GET /bookings/b9/quotes': { body: { items: [], pendingCount: 0, currentTotal: null } },
  }

  it('shows the quotes side by side and chooses one with a payment method', async () => {
    const api = fakeApi({
      ...routes,
      'POST /job-requests/r1/quotes/q1/select': { status: 201, body: { publicId: 'b9', bookingNumber: 'BK-1009', status: 'Requested', allowedActions: [] } },
    })
    const user = userEvent.setup()
    const router = renderApp('/quotes/r1/compare', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Compare responses (2)' })).toBeInTheDocument()
    expect(screen.getByText('Rs. 11,000')).toBeInTheDocument()
    expect(screen.getByText('v2 · changed from v1')).toBeInTheDocument()
    expect(screen.getByText('Inspection fee Rs. 500')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'View full quote' }))
    expect(screen.getByText('Remove old tiles')).toBeInTheDocument()
    expect(screen.getByText('Half the materials paid on day one.')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Choose this quote' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Choose how you will pay.')
    await user.click(screen.getByText('Cash to the provider'))
    await user.click(screen.getByRole('button', { name: 'Choose this quote' }))
    const dialog = screen.getByRole('alertdialog', { name: /Choose Sita S.’s quote v2 for Rs. 11,000/ })
    await user.click(within(dialog).getByRole('button', { name: 'Choose this quote' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b9'))
    expect(api.find('POST', '/job-requests/r1/quotes/q1/select')[0].body).toEqual({ versionNo: 2, paymentMethod: 'Cash' })
    expect(await screen.findByText('Request sent to Sita S.')).toBeInTheDocument()
  })

  it('says so and refreshes when the quote is no longer available', async () => {
    const api = fakeApi({
      ...routes,
      'POST /job-requests/r1/quotes/q1/select': { status: 409, body: { code: 'QUOTE_SUPERSEDED', title: 'A newer version exists.' } },
    })
    const user = userEvent.setup()
    renderApp('/quotes/r1/compare', { signedIn: true })
    await user.click(await screen.findByText('Cash to the provider'))
    await user.click(screen.getByRole('button', { name: 'Choose this quote' }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Choose this quote' }))
    expect(await screen.findByText('That response is no longer available. The list is up to date now.')).toBeInTheDocument()
    await waitFor(() => expect(api.find('GET', '/job-requests/r1/quotes').length).toBeGreaterThan(1))
  })

  it('books an inspection visit', async () => {
    const api = fakeApi({
      ...routes,
      'POST /job-requests/r1/inspection-offers/o1/select': { status: 201, body: { publicId: 'b9', bookingNumber: 'BK-1009', status: 'Requested', allowedActions: [] } },
    })
    const user = userEvent.setup()
    const router = renderApp('/quotes/r1/compare', { signedIn: true })
    await user.click(await screen.findByText('Pay online after the work is done'))
    await user.click(screen.getByRole('button', { name: 'Choose inspection' }))
    const dialog = screen.getByRole('alertdialog', { name: /Book an inspection visit with Hari T. for a fee of Rs. 500/ })
    await user.click(within(dialog).getByRole('button', { name: 'Choose inspection' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b9'))
    expect(api.find('POST', '/job-requests/r1/inspection-offers/o1/select')[0].body).toEqual({ paymentMethod: 'Online' })
  })
})

describe('prices on a booking (C-17)', () => {
  const routes = (quotes: unknown) => ({
    'GET /auth/me': { body: me() },
    'GET /bookings/b9': { body: bookingDetail() },
    'GET /bookings/b9/timeline': { body: emptyTimeline },
    'GET /bookings/b9/quotes': { body: quotes },
  })

  it('points to the price waiting on the booking and approves it after asking', async () => {
    const api = fakeApi({
      ...routes({ items: [afterInspection], pendingCount: 1, currentTotal: 500 }),
      'POST /quotes/q7/versions/1/approve': { body: { quote: afterInspection.latest, booking: { publicId: 'b9', bookingNumber: 'BK-1009', status: 'QuotationApproved', allowedActions: [] } } },
    })
    const user = userEvent.setup()
    const router = renderApp('/bookings/b9', { signedIn: true })

    await user.click(await screen.findByRole('link', { name: 'Review the price' }))
    expect(await screen.findByRole('heading', { name: 'Quote v1 from Hari T.' })).toBeInTheDocument()
    expect(screen.getByText('Quote after inspection')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Approve' }))
    const dialog = screen.getByRole('alertdialog', { name: 'Approve quote v1 for Rs. 9,000? The provider can start work.' })
    await user.click(within(dialog).getByRole('button', { name: 'Approve' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b9'))
    expect(api.find('POST', '/quotes/q7/versions/1/approve')[0].headers['Idempotency-Key']).toBeTruthy()
    expect(await screen.findByText('Price approved: Rs. 9,000.')).toBeInTheDocument()
  })

  it('turns down the main price only after choosing what happens next', async () => {
    const api = fakeApi({
      ...routes({ items: [afterInspection], pendingCount: 1, currentTotal: 500 }),
      'POST /quotes/q7/versions/1/reject': {
        body: { quote: afterInspection.latest, booking: { publicId: 'b9', bookingNumber: 'BK-1009', status: 'Inspection', allowedActions: [] }, outcomeText: 'The provider will send a new price.' },
      },
    })
    const user = userEvent.setup()
    const router = renderApp('/bookings/b9/quotes', { signedIn: true })

    await user.click(await screen.findByRole('button', { name: 'Turn down' }))
    await user.type(screen.getByLabelText('Why? (optional)'), 'Too high')
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Turn down' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Choose what should happen next.')
    expect(api.find('POST', '/quotes/q7/versions/1/reject')).toHaveLength(0)

    await user.click(screen.getByText('Ask for a new price'))
    await user.click(within(screen.getByRole('alertdialog', { name: 'Turn down this price and ask Hari T. for a new one?' }))
      .getByRole('button', { name: 'Turn down' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b9'))
    expect(api.find('POST', '/quotes/q7/versions/1/reject')[0].body).toEqual({ note: 'Too high', outcome: 'ask-new-price' })
    expect(await screen.findByText('Price turned down. The provider will send a new price.')).toBeInTheDocument()
  })

  it('shows the new total for extra work and turns it down without asking what next', async () => {
    const extra = { quoteId: 'q8', purpose: 'ExtraWork', latest: version({ quoteId: 'q8', purpose: 'ExtraWork', total: 1500 }), versions: [version({ quoteId: 'q8', purpose: 'ExtraWork', total: 1500 })] }
    const api = fakeApi({
      ...routes({ items: [extra], pendingCount: 1, currentTotal: 9000 }),
      'POST /quotes/q8/versions/1/reject': {
        body: { quote: extra.latest, booking: { publicId: 'b9', bookingNumber: 'BK-1009', status: 'InProgress', allowedActions: [] }, outcomeText: 'The provider will finish only the original work.' },
      },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b9/quotes', { signedIn: true })
    expect(await screen.findByText('Current total Rs. 9,000 → new total Rs. 10,500 if approved')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Turn down' }))
    expect(screen.queryByText('What should happen next?')).not.toBeInTheDocument()
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Turn down' }))
    await waitFor(() => expect(api.find('POST', '/quotes/q8/versions/1/reject')).toHaveLength(1))
    expect(api.find('POST', '/quotes/q8/versions/1/reject')[0].body).toEqual({})
  })
})

describe('my quote requests', () => {
  it('lists requests with their counts and links to each', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /job-requests': { body: { items: [{ publicId: 'r1', status: 'Open', service: { publicId: 's2', name: 'Bathroom refit' }, expiresAtUtc: '2026-12-22T03:00:00Z', quotesCount: 2, inspectionOffersCount: 1, bookedBookingId: null }], nextCursor: null } },
    })
    renderApp('/quotes', { signedIn: true })
    const link = await screen.findByRole('link', { name: /Bathroom refit/ })
    expect(link).toHaveAttribute('href', '/quotes/r1')
    expect(within(link).getByText('Waiting for quotes')).toBeInTheDocument()
    expect(within(link).getByText(/Quotes: 2 · Inspection offers: 1/)).toBeInTheDocument()
  })
})
