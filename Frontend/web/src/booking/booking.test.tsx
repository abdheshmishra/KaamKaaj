import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'
import { saveDraft } from './draft'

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
  serviceId: 's1', name: 'Tap repair', description: null, bookingMode: 'Both', priceBasis: 'Fixed', minPrice: 400, maxPrice: 900,
  unitName: null, minHours: null, category: { categoryId: 'c1', name: 'Plumbing' }, whatsIncluded: null, defaultDurationMinutes: 60,
  maxQuantity: 10, visitFee: 200, inspectionFee: null, feeDisclosure: null, isActive: true,
}
const provider = {
  providerId: 'p1', type: 'Individual', displayName: 'Sita S.', photo: null, bio: null, memberSince: null, isBookable: true,
  badges: [], ratingAverage: null, ratingCount: 0, isNew: true, completedJobCount: 0, services: [], areas: [],
}
const address = {
  addressId: 'a1', label: 'Home', streetLandmark: 'Near the temple',
  ward: { wardId: 11, wardNo: 4, municipality: { municipalityId: 80001, name: 'Sample Metro' },
    district: { districtId: 8001, name: 'Sample District' }, isEnabled: true },
  hasPin: false, isDefault: true, etag: 'e1',
}
const preview = (total = 500) => ({
  priceBasis: 'Fixed', unitPrice: total, quantity: null, unitName: null, lines: [{ label: 'Tap repair', amount: total }],
  estimatedTotal: total, visitFee: 200, visitFeeDisclosure: 'Charged only if you cancel late.', isStartingPrice: false,
  paymentTiming: 'AfterWork', cancellation: { freeUntil: 'StartTravel', feeAfter: 200 }, responseWindowMinutes: 30,
  providerResponseDueAtUtc: '2026-12-15T03:30:00Z',
})
const draft = {
  serviceId: 's1', wardId: 11, date: '2026-12-15', slotStartUtc: '2026-12-15T04:15:00Z', slotEndUtc: '2026-12-15T05:15:00Z',
  description: 'Kitchen tap drips', photos: [], providerId: 'p1',
}
const detail = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'b1', bookingNumber: 'BK-1001', bookingType: 'FixedPrice', status: 'Requested', allowedActions: ['cancel'],
  service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-15T04:15:00Z',
  slotEndUtc: '2026-12-15T05:15:00Z', address: { label: 'Home', text: 'Near the temple, Sample Metro-4', wardId: 11 },
  description: 'Kitchen tap drips', photos: [], provider: { publicId: 'p1', displayName: 'Sita S.', type: 'Individual', photoUrl: null },
  member: null, contact: { providerPhone: null, memberPhone: null, companyPhone: null }, paymentMethod: 'Cash',
  priceSummary: { baseAmount: 500, currentTotal: 500, visitFee: 200 }, responseDueAtUtc: '2026-12-15T03:30:00Z',
  assignDueAtUtc: null, cancellation: null, completedAtUtc: null, ...overrides,
})
const timeline = { items: [{ occurredAtUtc: '2026-12-15T03:00:00Z', fromStatus: null, toStatus: 'Requested', action: 'create', actorRole: 'Customer', reasonLabel: null }], nextCursor: null }
const confirmRoutes = {
  'GET /auth/me': { body: me() },
  'GET /catalog/services/s1': { body: service },
  'GET /providers/p1': { body: provider },
  'GET /me/addresses': { body: { items: [address] } },
}

describe('review and send (C-08)', () => {
  it('shows the price from the server and sends the booking once, after asking', async () => {
    saveDraft(draft)
    const api = fakeApi({
      ...confirmRoutes,
      'POST /bookings/price-preview': { body: preview() },
      'POST /bookings': { status: 201, body: { publicId: 'b1', bookingNumber: 'BK-1001', status: 'Requested', allowedActions: [] } },
      'GET /bookings/b1': { body: detail() },
      'GET /bookings/b1/timeline': { body: timeline },
    })
    const user = userEvent.setup()
    const router = renderApp('/services/s1/confirm', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Review and send' })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: /Home/ })).toBeChecked() // The only address in that ward.
    await screen.findByText('Estimated total')
    expect(screen.getAllByText('Rs. 500')).toHaveLength(2) // The line and the total.
    expect(screen.getByText(/Visit fee: Rs. 200. Charged only if you cancel late./)).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Send booking request' }))
    expect(screen.getByText('Choose how you will pay.')).toBeInTheDocument()
    await user.click(screen.getByText('Cash to the provider'))
    await user.click(screen.getByRole('button', { name: 'Send booking request' }))
    const ask = screen.getByRole('alertdialog')
    expect(within(ask).getByText('Send a booking request to Sita S. for an estimated Rs. 500? You pay after the work is done.')).toBeInTheDocument()
    await user.click(within(ask).getByRole('button', { name: 'Send booking request' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b1'))
    expect(await screen.findByText('Request sent to Sita S.', { exact: false })).toBeInTheDocument()
    expect(screen.getByText('Waiting for provider')).toBeInTheDocument()
    const post = api.find('POST', '/bookings')
    expect(post).toHaveLength(1)
    expect(post[0].body).toMatchObject({ serviceId: 's1', providerId: 'p1', addressId: 'a1', description: 'Kitchen tap drips',
      paymentMethod: 'Cash', expectedEstimatedTotal: 500, uploadIds: [] })
    expect(post[0].headers['Idempotency-Key']).toBeTruthy()
    expect(sessionStorage.getItem('wm.bookingDraft')).toBeNull()
  })

  it('shows the new price when it changed, and offers other choices when the provider is no longer free', async () => {
    saveDraft(draft)
    let attempt = 0
    fakeApi({
      ...confirmRoutes,
      'POST /bookings/price-preview': { body: preview() },
      'POST /bookings': () => (++attempt === 1
        ? { status: 409, body: { code: 'PRICE_CHANGED', preview: preview(650) } }
        : { status: 409, body: { code: 'SLOT_TAKEN' } }),
    })
    const user = userEvent.setup()
    renderApp('/services/s1/confirm', { signedIn: true })

    await user.click(await screen.findByText('Pay online after the work is done'))
    await screen.findByText('Estimated total')
    await user.click(screen.getByRole('button', { name: 'Send booking request' }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Send booking request' }))
    expect(await screen.findByText('The price changed. Please check and confirm again.')).toBeInTheDocument()
    expect(screen.getAllByText('Rs. 650').length).toBeGreaterThan(0)

    await user.click(screen.getByRole('button', { name: 'Send booking request' }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Send booking request' }))
    expect(await screen.findByText('Sita S. is no longer free at this time.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Choose another provider' })).toHaveAttribute('href', expect.stringContaining('/services/s1/providers?wardId=11'))
  })

  it('asks to start again when there is no booking in progress', async () => {
    fakeApi({ 'GET /auth/me': { body: me() } })
    renderApp('/services/s1/confirm', { signedIn: true })
    expect(await screen.findByText('Please start your booking again.')).toBeInTheDocument()
  })

  it('sends signed-out visitors to sign in first', async () => {
    saveDraft(draft)
    fakeApi({})
    const router = renderApp('/services/s1/confirm')
    await waitFor(() => expect(router.state.location.pathname).toBe('/sign-in'))
    expect(await screen.findByText('Sign in to send your booking request. Your choices are kept.')).toBeInTheDocument()
  })
})

describe('photos on the booking form (C-05)', () => {
  it('uploads a photo straight away and keeps it with the booking', async () => {
    const api = fakeApi({
      ...confirmRoutes,
      'GET /catalog/services/s1/slots': { body: { date: '2026-12-15', responseWindows: { sameDayMinutes: 30, scheduledMinutes: 240 }, slotMinutes: 60, slots: [] } },
      'POST /uploads': { status: 201, body: { uploadId: 'u1', contentType: 'image/png', sizeBytes: 4 } },
    })
    const user = userEvent.setup()
    renderApp('/services/s1/book', { signedIn: true })

    const file = new File([new Uint8Array([137, 80, 78, 71])], 'tap.png', { type: 'image/png' })
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:preview') // jsdom has no image previews.
    const picker = await screen.findByLabelText('Add photos')
    await user.upload(picker, file)
    expect(await screen.findByText('Uploaded')).toBeInTheDocument()
    const upload = api.find('POST', '/uploads')[0]
    expect(upload.body).toMatchObject({ purpose: 'BookingPhoto' })
    expect(upload.headers['Idempotency-Key']).toBeTruthy()
  })
})

describe('my bookings and a booking (C-25, C-15)', () => {
  it('lists bookings by tab and marks the ones that need the customer', async () => {
    const item = (id: string, status: string) => ({ publicId: id, bookingNumber: id, bookingType: 'FixedPrice', status,
      service: { publicId: 's1', name: 'Tap repair' }, provider: { publicId: 'p1', displayName: 'Sita S.', type: 'Individual', photoUrl: null },
      slotStartUtc: '2026-12-15T04:15:00Z', amount: 500, actionNeeded: null })
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings?group=upcoming&limit=20': { body: { items: [item('b1', 'Requested'), item('b2', 'WorkSubmitted')], nextCursor: null } },
      'GET /bookings?group=past&limit=20': { body: { items: [], nextCursor: null } },
    })
    const user = userEvent.setup()
    renderApp('/bookings', { signedIn: true })

    const rows = await screen.findAllByRole('link', { name: /Tap repair/ })
    expect(rows[0]).toHaveAttribute('href', '/bookings/b1')
    expect(within(rows[0]).getByText('Waiting for provider')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Check and confirm')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Action needed')).toBeInTheDocument()
    expect(within(rows[0]).queryByText('Action needed')).not.toBeInTheDocument()

    await user.click(screen.getByRole('tab', { name: 'Past' }))
    expect(await screen.findByText('No past bookings yet.')).toBeInTheDocument()
  })

  it('shows the arrival code while the provider is on the way, and phones only then', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': { body: detail({ status: 'WorkerEnRoute', allowedActions: ['show-arrival-code', 'cancel'],
        contact: { providerPhone: '+9779800000101', memberPhone: null, companyPhone: null } }) },
      'GET /bookings/b1/timeline': { body: timeline },
      'GET /bookings/b1/otp/arrival': { body: { purpose: 'arrival', code: '482913', state: 'Active', expiresAtUtc: '2026-12-15T03:10:00Z', attemptsLeft: 5 } },
      'POST /bookings/b1/otp/arrival/regenerate': { body: { purpose: 'arrival', code: '771204', state: 'Active', expiresAtUtc: '2026-12-15T03:15:00Z', attemptsLeft: 5 } },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1', { signedIn: true })

    expect(await screen.findByText('482913')).toBeInTheDocument()
    expect(screen.getByText('Expires in 10:00')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Call Sita S./ })).toHaveAttribute('href', 'tel:+9779800000101')
    await user.click(screen.getByRole('button', { name: 'Get a new code' }))
    expect(await screen.findByText('771204')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/otp/arrival/regenerate')[0].headers['Idempotency-Key']).toBeTruthy()
  })
})

describe('cancel, confirm and report (C-22, C-18)', () => {
  it('cancels free of charge with a reason and the fee it was shown', async () => {
    let cancelled = false
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': () => ({ body: detail(cancelled
        ? { status: 'Cancelled', allowedActions: [], cancellation: { byRole: 'Customer', reasonLabel: 'Found someone else', cancelledAtUtc: '2026-12-15T03:05:00Z', fee: null } }
        : {}) }),
      'GET /bookings/b1/timeline': { body: timeline },
      'GET /bookings/b1/cancel-preview': { body: { cancellable: true, fee: 0, feeApplies: false, feeReasonText: null, travelStartedAtUtc: null,
        reasons: [{ code: 'found-someone-else', label: 'Found someone else', requiresText: false }, { code: 'other', label: 'Other', requiresText: true }] } },
      'POST /bookings/b1/cancel': () => { cancelled = true; return { body: { publicId: 'b1', status: 'Cancelled' } } },
    })
    const user = userEvent.setup()
    const router = renderApp('/bookings/b1/cancel', { signedIn: true })

    expect(await screen.findByText("Free cancellation — Sita S. hasn't started travelling.")).toBeInTheDocument()
    await user.click(screen.getByRole('radio', { name: 'Other' }))
    await user.click(screen.getByRole('button', { name: 'Cancel booking' }))
    expect(screen.getByText('Please explain the reason.')).toBeInTheDocument()
    await user.click(screen.getByRole('radio', { name: 'Found someone else' }))
    await user.click(screen.getByRole('button', { name: 'Cancel booking' }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Cancel booking' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b1'))
    expect(await screen.findByText('Booking cancelled.')).toBeInTheDocument()
    expect(await screen.findByText(/Cancelled by You — Found someone else/)).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/cancel')[0].body).toEqual({ reasonCode: 'found-someone-else', expectedFee: 0 })
  })

  it('confirms the work in the app, with the completion code offered as the other way', async () => {
    let done = false
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': () => ({ body: detail(done
        ? { status: 'Completed', allowedActions: [], completedAtUtc: '2026-12-15T03:05:00Z' }
        : { status: 'WorkSubmitted', allowedActions: ['show-completion-code', 'confirm-completion', 'report-problem'],
          workSubmittedAtUtc: '2026-12-15T03:00:00Z', workNotes: 'Replaced the washer.' }) }),
      'GET /bookings/b1/timeline': { body: timeline },
      'GET /bookings/b1/otp/completion': { body: { purpose: 'completion', code: '135790', state: 'Active', expiresAtUtc: '2026-12-15T04:00:00Z', attemptsLeft: 5 } },
      'POST /bookings/b1/confirm-completion': () => { done = true; return { body: { publicId: 'b1', status: 'Completed' } } },
    })
    const user = userEvent.setup()
    const router = renderApp('/bookings/b1/check', { signedIn: true })

    expect(await screen.findByText("Sita S. didn't add photos.")).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Notes from Sita S.' })).toBeInTheDocument()
    expect(screen.getByText('Replaced the washer.')).toBeInTheDocument()
    expect(screen.getByText(/^Handed in /)).toBeInTheDocument()
    expect(screen.getByText('Total to pay: Rs. 500')).toBeInTheDocument()
    expect(await screen.findByText('135790')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Confirm work is complete' }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Confirm work is complete' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b1'))
    expect(await screen.findByText('Thank you. The booking is completed.')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/confirm-completion')[0].headers['Idempotency-Key']).toBeTruthy()
  })

  it('reports a problem instead, which opens a case', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': { body: detail({ status: 'WorkSubmitted', allowedActions: ['confirm-completion', 'report-problem'] }) },
      'GET /bookings/b1/timeline': { body: timeline },
      'POST /bookings/b1/report-problem': { body: { publicId: 'b1', status: 'Disputed', case: { publicId: 'k1', caseNumber: 'CS-77' } } },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/report', { signedIn: true })

    await user.click(await screen.findByRole('radio', { name: 'Work not completed' }))
    await user.type(screen.getByLabelText('What happened?'), 'Still drips')
    await user.click(screen.getByRole('button', { name: 'Report problem' }))
    expect(await screen.findByText('Problem reported — case CS-77. Our support team will contact you.')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/report-problem')[0].body).toEqual({ categoryCode: 'work-not-completed', description: 'Still drips', uploadIds: [] })
  })
})

describe('address on the booking form', () => {
  it('picks the only served address even when it is not the main one', async () => {
    const api = fakeApi({
      ...confirmRoutes,
      'GET /me/addresses': { body: { items: [{ ...address, isDefault: false }] } },
      'GET /catalog/services/s1/slots': { body: { date: '2026-12-15', responseWindows: { sameDayMinutes: 30, scheduledMinutes: 240 }, slotMinutes: 60, slots: [] } },
    })
    renderApp('/services/s1/book', { signedIn: true })
    expect(await screen.findByRole('radio', { name: /Home/ })).toBeChecked()
    await waitFor(() => expect(api.find('GET', '/catalog/services/s1/slots')[0].path).toContain('wardId=11'))
  })
})
