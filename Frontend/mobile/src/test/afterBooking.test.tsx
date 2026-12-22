import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import type { ReactNode } from 'react'
import { Text } from 'react-native'
import { session } from '../api/session'
import Bookings from '../app/(customer)/bookings'
import Cancel from '../app/booking/[bookingId]/cancel'
import Check from '../app/booking/[bookingId]/check'
import BookingDetail from '../app/booking/[bookingId]/index'
import Prices from '../app/booking/[bookingId]/prices'
import Review from '../app/booking/[bookingId]/review'
import NewCase from '../app/cases/new'
import Compare from '../app/quotes/[requestId]/compare'

// Step 7.3: what a customer does after booking — the list, cancel, check and confirm, review, quotes, prices, cases —
// with the real screens and a fake API.
type Reply = { status?: number; body?: unknown }
type Call = { method: string; path: string; body: unknown; headers: Record<string, string> }

const response = (status: number, body: unknown) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: () => null } }) as unknown as Response

let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}

let calls: Call[] = []
/** Answers "METHOD /path" from the table (query strings ignored), 404 for anything else; records every call. */
function fakeApi(table: Record<string, Reply>) {
  const fetchMock = jest.fn(async (url: string, init?: RequestInit) => {
    const method = init?.method ?? 'GET'
    const path = url.replace(/^.*\/api\/v1/, '').split('?')[0]
    calls.push({ method, path, body: init?.body ? JSON.parse(String(init.body)) : undefined, headers: (init?.headers ?? {}) as Record<string, string> })
    const reply = table[`${method} ${path}`]
    return reply ? response(reply.status ?? 200, reply.body ?? {}) : response(404, { title: 'Not found' })
  })
  Object.defineProperty(globalThis, 'fetch', { value: fetchMock, writable: true, configurable: true })
}
const sent = (method: string, path: string) => calls.filter((c) => c.method === method && c.path === path)

const routes = {
  '(customer)/bookings': Bookings,
  'booking/[bookingId]/index': BookingDetail,
  'booking/[bookingId]/cancel': Cancel,
  'booking/[bookingId]/check': Check,
  'booking/[bookingId]/review': Review,
  'booking/[bookingId]/prices': Prices,
  'quotes/[requestId]/compare': Compare,
  'cases/new': NewCase,
  'cases/[caseId]': () => <Text>Case screen</Text>,
  'quotes/index': () => <Text>Quote requests</Text>,
}

const hari = { publicId: 'p1', displayName: 'Hari T.', type: 'Individual', photoUrl: null }
const detail = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'b1', bookingNumber: 'WM-1001', bookingType: 'FixedPrice', status: 'WorkerEnRoute', allowedActions: ['cancel'],
  service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-23T04:15:00Z', slotEndUtc: '2026-12-23T06:15:00Z',
  address: { label: 'Home', text: 'Near the temple, Sample Metro-4', wardId: 11 }, description: 'Kitchen tap drips', photos: [],
  provider: hari, member: null, contact: { providerPhone: '+9779800000102', memberPhone: null, companyPhone: null }, paymentMethod: 'Cash',
  priceSummary: { baseAmount: 650, currentTotal: 650, visitFee: 200 }, responseDueAtUtc: null, assignDueAtUtc: null,
  cancellation: null, completedAtUtc: null, reviewDueAtUtc: null, reviewed: false, ...overrides,
})
const noTimeline = { items: [], nextCursor: null }
const noQuotes = { items: [], pendingCount: 0, currentTotal: null }
const bookingRoutes = (d: ReturnType<typeof detail>): Record<string, Reply> => ({
  'GET /bookings/b1': { body: d },
  'GET /bookings/b1/timeline': { body: noTimeline },
  'GET /bookings/b1/quotes': { body: noQuotes },
})

beforeEach(async () => {
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  calls = []
  session.reset()
  fakeApi({})
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
})

it('lists upcoming bookings and marks the ones waiting for the customer', async () => {
  const item = (n: string, status: string) => ({
    publicId: n, bookingNumber: n, bookingType: 'FixedPrice', status, service: { publicId: 's1', name: 'Tap repair' }, provider: hari,
    slotStartUtc: '2026-12-23T04:15:00Z', amount: 650, actionNeeded: null,
  })
  fakeApi({ 'GET /bookings': { body: { items: [item('WM-1', 'Accepted'), item('WM-2', 'WorkSubmitted')], nextCursor: null } } })
  await renderRouter(routes, { initialUrl: '/bookings', wrapper })

  expect(await screen.findByTestId('booking-WM-1')).toHaveTextContent(/Hari T\..*Confirmed.*Rs\. 650/)
  expect(screen.getByTestId('booking-WM-1')).not.toHaveTextContent(/Action needed/)
  expect(screen.getByTestId('booking-WM-2')).toHaveTextContent(/Action needed/)
})

it('cancels after asking for a reason, sends the fee it showed, and the booking says so', async () => {
  const preview = {
    cancellable: true, fee: 200, feeApplies: true, feeReasonText: null, travelStartedAtUtc: '2026-12-22T00:20:00Z',
    reasons: [{ code: 'changed-my-mind', label: 'Changed my mind', requiresText: false }, { code: 'other', label: 'Other', requiresText: true }],
  }
  fakeApi({
    ...bookingRoutes(detail()),
    'GET /bookings/b1/cancel-preview': { body: preview },
    'POST /bookings/b1/cancel': { body: { publicId: 'b1', bookingNumber: 'WM-1001', status: 'Cancelled', allowedActions: [] } },
  })
  const r = await renderRouter(routes, { initialUrl: '/booking/b1', wrapper })
  await fireEvent.press(await screen.findByTestId('cancel-booking'))
  expect(await screen.findByText(/Rs\. 200/)).toBeTruthy()

  await fireEvent.press(screen.getByTestId('cancel-confirm'))
  expect(await screen.findByText('Choose a reason.')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('reason-changed-my-mind'))
  await fireEvent.press(screen.getByTestId('cancel-confirm'))
  expect(sent('POST', '/bookings/b1/cancel')).toHaveLength(0) // Asks "are you sure" first.
  await fireEvent.press(await screen.findByTestId('confirm-yes'))

  await waitFor(() => expect(r.getPathname()).toBe('/booking/b1'))
  expect(sent('POST', '/bookings/b1/cancel')[0].body).toEqual({ reasonCode: 'changed-my-mind', expectedFee: 200 })
  expect(sent('POST', '/bookings/b1/cancel')[0].headers['Idempotency-Key']).toBeTruthy()
  expect(await screen.findByText('Booking cancelled.')).toBeTruthy()
})

it('says the cancel is free when the provider is on the way but there is no visit fee', async () => {
  fakeApi({
    ...bookingRoutes(detail()),
    'GET /bookings/b1/cancel-preview': { body: { cancellable: true, fee: 0, feeApplies: false, feeReasonText: null,
      travelStartedAtUtc: '2026-12-22T00:20:00Z', reasons: [] } },
  })
  await renderRouter(routes, { initialUrl: '/booking/b1/cancel', wrapper })
  expect(await screen.findByText('Free cancellation — Hari T. is on the way, but this booking has no visit fee.')).toBeTruthy()
})

it('checks the handed-in work and confirms it after asking', async () => {
  const submitted = detail({ status: 'WorkSubmitted', allowedActions: ['confirm-completion', 'report-problem'],
    workSubmittedAtUtc: '2026-12-22T00:03:00Z', workNotes: 'Replaced the washer.' })
  fakeApi({
    ...bookingRoutes(submitted),
    'POST /bookings/b1/confirm-completion': { body: { publicId: 'b1', bookingNumber: 'WM-1001', status: 'Completed', allowedActions: [] } },
  })
  const r = await renderRouter(routes, { initialUrl: '/booking/b1', wrapper })
  await fireEvent.press(await screen.findByTestId('check-work'))
  expect(await screen.findByText('Replaced the washer.')).toBeTruthy()

  await fireEvent.press(screen.getByTestId('confirm-work'))
  await fireEvent.press(await screen.findByTestId('confirm-yes'))
  await waitFor(() => expect(sent('POST', '/bookings/b1/confirm-completion')).toHaveLength(1))
  await waitFor(() => expect(r.getPathname()).toBe('/booking/b1'))
  expect(await screen.findByText('Thank you. The booking is completed.')).toBeTruthy()
})

it('a review needs stars, then sends the rating and comment once', async () => {
  const done = detail({ status: 'Completed', allowedActions: ['review'], completedAtUtc: '2026-12-22T00:04:00Z', reviewDueAtUtc: '2027-01-05T00:04:00Z' })
  fakeApi({
    ...bookingRoutes(done),
    'GET /me/reviews': { body: { items: [], nextCursor: null } },
    'POST /bookings/b1/review': { status: 201, body: { reviewId: 'rv1' } },
  })
  await renderRouter(routes, { initialUrl: '/booking/b1', wrapper })
  await fireEvent.press(await screen.findByTestId('write-review'))
  await fireEvent.press(await screen.findByTestId('send-review'))
  expect(await screen.findByText('Choose 1 to 5 stars.')).toBeTruthy()
  expect(calls.some((c) => c.method === 'POST')).toBe(false)

  await fireEvent.press(screen.getByTestId('star-4'))
  await fireEvent.changeText(screen.getByTestId('comment'), '  Quick and tidy.  ')
  await fireEvent.press(screen.getByTestId('send-review'))
  await waitFor(() => expect(calls.filter((c) => c.method === 'POST')).toHaveLength(1))
  const post = calls.find((c) => c.method === 'POST')!
  expect(post.path).toBe('/bookings/b1/review')
  expect(post.body).toEqual({ rating: 4, comment: 'Quick and tidy.' })
})

describe('quotes', () => {
  const version = (overrides: Record<string, unknown> = {}) => ({
    quoteId: 'q1', purpose: 'Initial', versionNo: 2, status: 'Submitted',
    items: [{ lineNo: 1, itemType: 'Labour', description: 'Remove old tiles', quantity: 1, unit: null, unitPrice: 9000, amount: 9000 }],
    subtotalsByType: { labour: 9000, materials: 0, travel: 0, other: 0 }, subtotal: 9000, discount: 0, total: 9000,
    estimatedDuration: '2 days', validUntilUtc: '2027-01-05T03:00:00Z', isExpired: false, termsText: null,
    proposedSlotStartUtc: null, proposedSlotEndUtc: null, submittedAtUtc: '2026-12-22T00:00:00Z',
    decision: { decidedByRole: null, decidedAtUtc: null, channel: null }, ...overrides,
  })
  const request = {
    publicId: 'r1', status: 'QuotesReceived', service: { publicId: 's2', name: 'Bathroom refit' }, description: 'Refit the bathroom',
    photos: [], address: { label: 'Home', text: 'Sample Metro-4' }, preferredFromUtc: '2026-12-22T03:01:00Z', preferredToUtc: '2026-12-29T18:14:00Z',
    preferredTimeOfDay: 'Morning', budgetMin: null, budgetMax: null, expiresAtUtc: '2026-12-29T03:00:00Z', invitedCount: 3, declinedCount: 0,
    quotes: [{ quoteId: 'q1', provider: hari, latestVersionNo: 2, total: 9000, validUntilUtc: '2027-01-05T03:00:00Z', status: 'Submitted',
      proposedSlotStartUtc: null, proposedSlotEndUtc: null }],
    inspectionOffers: [], bookedBookingId: null, allowedActions: ['select-quote', 'cancel-request'],
  }
  const compared = { items: [{ quoteId: 'q1', provider: { ...hari, labels: [], ratingAverage: 4.9, ratingCount: 17, completedJobCount: 17 },
    latest: version(), versions: [version({ versionNo: 1, total: 9500 }), version()] }] }

  it('choosing a quote needs a payment method, then sends the version shown and the chosen method', async () => {
    fakeApi({
      'GET /job-requests/r1': { body: request },
      'GET /job-requests/r1/quotes': { body: compared },
      'POST /job-requests/r1/quotes/q1/select': { status: 201, body: { publicId: 'b1', bookingNumber: 'WM-1001', status: 'Requested', allowedActions: [] } },
      ...bookingRoutes(detail({ bookingType: 'Quotation', status: 'Requested' })),
    })
    const r = await renderRouter(routes, { initialUrl: '/quotes/r1/compare', wrapper })
    expect(await screen.findByTestId('quote-Hari T.')).toHaveTextContent(/Rs\. 9,000/)

    await fireEvent.press(screen.getByTestId('choose-quote'))
    expect(await screen.findByText('Choose how you will pay.')).toBeTruthy()
    await fireEvent.press(screen.getByTestId('payment-Cash'))
    await fireEvent.press(screen.getByTestId('choose-quote'))
    await fireEvent.press(await screen.findByTestId('confirm-yes'))

    await waitFor(() => expect(r.getPathname()).toBe('/booking/b1'))
    expect(sent('POST', '/job-requests/r1/quotes/q1/select')[0].body).toEqual({ versionNo: 2, paymentMethod: 'Cash' })
    expect(await screen.findByText('Request sent to Hari T.')).toBeTruthy()
  })

  const extra = { quoteId: 'q8', purpose: 'ExtraWork', latest: version({ quoteId: 'q8', purpose: 'ExtraWork', versionNo: 1, total: 800 }),
    versions: [version({ quoteId: 'q8', purpose: 'ExtraWork', versionNo: 1, total: 800 })] }
  const main = { quoteId: 'q7', purpose: 'AfterInspection', latest: version({ quoteId: 'q7', purpose: 'AfterInspection', versionNo: 1 }),
    versions: [version({ quoteId: 'q7', purpose: 'AfterInspection', versionNo: 1 })] }
  const priceRoutes = (items: unknown[], currentTotal: number | null) => ({
    ...bookingRoutes(detail({ bookingType: 'Quotation', status: 'InProgress', allowedActions: [] })),
    'GET /bookings/b1/quotes': { body: { items, pendingCount: items.length, currentTotal } },
  })

  it('approves extra work after asking and the booking shows the approved amount', async () => {
    fakeApi({
      ...priceRoutes([extra], 9000),
      'POST /quotes/q8/versions/1/approve': { body: { quote: extra.latest, booking: { publicId: 'b1', bookingNumber: 'WM-1001', status: 'InProgress', allowedActions: [] } } },
    })
    const r = await renderRouter(routes, { initialUrl: '/booking/b1', wrapper })
    await fireEvent.press(await screen.findByTestId('review-price'))
    expect(await screen.findByText('Current total Rs. 9,000 → new total Rs. 9,800 if approved')).toBeTruthy()
    await fireEvent.press(screen.getByTestId('approve-price'))
    await fireEvent.press(await screen.findByTestId('confirm-yes'))

    await waitFor(() => expect(r.getPathname()).toBe('/booking/b1'))
    expect(sent('POST', '/quotes/q8/versions/1/approve')[0].headers['Idempotency-Key']).toBeTruthy()
    expect(await screen.findByText('Price approved: Rs. 800.')).toBeTruthy()
  })

  it('turning down the main price needs a choice of what happens next', async () => {
    fakeApi({
      ...priceRoutes([main], 500),
      'POST /quotes/q7/versions/1/reject': { body: { quote: main.latest, booking: { publicId: 'b1', bookingNumber: 'WM-1001', status: 'Inspection', allowedActions: [] },
        outcomeText: 'The provider will send a new price.' } },
    })
    await renderRouter(routes, { initialUrl: '/booking/b1', wrapper })
    await fireEvent.press(await screen.findByTestId('review-price'))
    await fireEvent.press(await screen.findByTestId('reject-price'))
    await fireEvent.press(await screen.findByTestId('confirm-yes'))
    expect(await screen.findByText('Choose what should happen next.')).toBeTruthy()
    expect(sent('POST', '/quotes/q7/versions/1/reject')).toHaveLength(0)

    await fireEvent.press(screen.getByTestId('outcome-ask-new-price')) // The choice sits in the same "are you sure" box.
    await fireEvent.press(screen.getByTestId('confirm-yes'))
    await waitFor(() => expect(sent('POST', '/quotes/q7/versions/1/reject')).toHaveLength(1))
    expect(sent('POST', '/quotes/q7/versions/1/reject')[0].body).toEqual({ outcome: 'ask-new-price' })
    expect(await screen.findByText('Price turned down. The provider will send a new price.')).toBeTruthy()
  })
})

it('makes a complaint about a booking and opens the new case', async () => {
  fakeApi({
    'GET /bookings/b1': { body: detail({ status: 'InProgress' }) },
    'GET /cases/categories': { body: { booking: [{ code: 'poor-quality', label: 'Poor quality' }, { code: 'no-show', label: 'Provider didn\'t come' }],
      contactSupport: [{ code: 'account', label: 'Account or sign-in' }] } },
    'POST /cases': { status: 201, body: { publicId: 'c1', caseNumber: 'CS-1001', type: 'Complaint', status: 'Open', firstResponseDueAtUtc: '2026-12-23T00:00:00Z',
      booking: { publicId: 'b1', bookingNumber: 'WM-1001', serviceName: 'Tap repair', status: 'InProgress' } } },
  })
  const r = await renderRouter(routes, { initialUrl: '/cases/new?booking=b1', wrapper })
  await fireEvent.press(await screen.findByTestId('category-poor-quality'))
  await fireEvent.changeText(screen.getByTestId('description'), 'Too short')
  await fireEvent.press(screen.getByTestId('send-case'))
  expect(await screen.findByText('Describe what happened (at least 10 characters).')).toBeTruthy()

  await fireEvent.changeText(screen.getByTestId('description'), 'The tap still drips after the visit.')
  await fireEvent.press(screen.getByTestId('send-case'))
  await waitFor(() => expect(r.getPathname()).toBe('/cases/c1'))
  expect(sent('POST', '/cases')[0].body).toEqual({
    type: 'Complaint', bookingId: 'b1', categoryCode: 'poor-quality', description: 'The tap still drips after the visit.', uploadIds: [],
  })
})
