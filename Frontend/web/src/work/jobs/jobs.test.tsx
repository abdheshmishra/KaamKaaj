import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'

// Leaflet needs a real browser; the fake map has one button that places a pin in Kathmandu.
vi.mock('../../maps/PinMap', () => ({
  default: ({ value, onChange }: { value: { latitude: number } | null; onChange?: (pin: { latitude: number; longitude: number }) => void }) => (
    <div data-testid="fake-map">
      {value ? `pin at ${value.latitude}` : 'no pin'}
      {onChange && <button type="button" onClick={() => onChange({ latitude: 27.701234, longitude: 85.312345 })}>Tap the map</button>}
    </div>
  ),
}))

afterEach(() => vi.unstubAllGlobals())

const worker = (role = 'IndividualWorker') => me({ roles: [{ role: 'Customer' }, { role }], activeRole: role })
const approved = {
  'GET /provider-applications/me': { body: { items: [{ applicationId: 'a0', type: 'Individual', status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } },
}

function job(overrides: Record<string, unknown> = {}) {
  return {
    publicId: 'b1', bookingNumber: 'WM-100', bookingType: 'FixedPrice', status: 'Requested', allowedActions: ['accept', 'reject'],
    service: { publicId: 's1', name: 'Tap repair' }, quantity: null,
    slotStartUtc: '2099-01-12T04:15:00Z', slotEndUtc: '2099-01-12T06:15:00Z',
    address: { text: null, municipality: 'Lalitpur Metro', wardNo: 3, latitude: null, longitude: null },
    customer: { firstName: 'Ram', phone: null }, description: 'Kitchen tap drips.', photos: [], member: null,
    assignDueAtUtc: null, assignmentOverdue: false,
    priceSummary: { baseAmount: 500, currentTotal: 500, visitFee: null, commissionPercent: 10, estimatedNet: 450 },
    paymentMethod: 'Cash', cancellation: null, responseDueAtUtc: '2099-01-11T00:00:00Z', ...overrides,
  }
}

function request(overrides: Record<string, unknown> = {}) {
  return {
    publicId: 'r1', status: 'Open', service: { publicId: 's2', name: 'Bathroom refit' }, description: 'Cracked tiles.', photos: [],
    area: { municipality: 'Lalitpur Metro', wardNo: 3 }, customer: { firstName: 'Ram' },
    preferredFromUtc: '2099-01-09T18:15:00Z', preferredToUtc: '2099-01-20T18:14:00Z', preferredTimeOfDay: 'Morning',
    budgetMin: null, budgetMax: 60000, expiresAtUtc: '2099-01-08T00:00:00Z', inspectionFee: 500,
    myResponse: { response: 'Pending', quote: null, inspectionOffer: null },
    allowedActions: ['submit-quote', 'offer-inspection', 'decline'], ...overrides,
  }
}

const quoteList = { 'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: null } } }

describe('booking request (P-11)', () => {
  it('shows the area only, then accepts after confirming and shows the full address', async () => {
    let accepted = false
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved, ...quoteList,
      'GET /provider/jobs/b1': () => ({ body: accepted
        ? job({ status: 'Accepted', allowedActions: [], address: { text: 'Near the temple, Lalitpur Metro-3', municipality: 'Lalitpur Metro', wardNo: 3, latitude: 27.678912, longitude: 85.316789 }, customer: { firstName: 'Ram', phone: '+9779800000151' } })
        : job() }),
      'POST /bookings/b1/accept': () => { accepted = true; return { body: { publicId: 'b1', bookingNumber: 'WM-100', status: 'Accepted', allowedActions: [] } } },
    })
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()

    expect(await screen.findByText('The exact address shows after you accept.')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Open in maps' })).not.toBeInTheDocument()
    expect(screen.getByText('Ram · phone verified')).toBeInTheDocument()
    expect(screen.getByText('Rs. 450')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Accept job' }))
    expect(screen.getByRole('alertdialog')).toHaveTextContent(/Accept this job on .* for Rs. 500\?/)
    expect(api.find('POST', '/bookings/b1/accept')).toHaveLength(0)
    await user.click(screen.getByRole('button', { name: 'Accept job' }))

    expect(await screen.findByText(/Job accepted/)).toBeInTheDocument()
    expect(await screen.findByText('Near the temple, Lalitpur Metro-3')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: '+9779800000151' })).toHaveAttribute('href', 'tel:+9779800000151')
    expect(await screen.findByRole('link', { name: 'Open in maps' })).toHaveAttribute('href',
      'https://www.google.com/maps/search/?api=1&query=27.678912,85.316789')
    expect(await screen.findByText('pin at 27.678912')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Tap the map' })).not.toBeInTheDocument() // the worker can't move it
    expect(api.find('POST', '/bookings/b1/accept')[0].headers['Idempotency-Key']).toBeTruthy()
  })

  it('turning down needs a reason, and "Other" needs a note', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved, ...quoteList,
      'GET /provider/jobs/b1': { body: job() },
      'POST /bookings/b1/reject': { body: { publicId: 'b1', bookingNumber: 'WM-100', status: 'Cancelled', allowedActions: [] } },
    })
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Turn down' }))
    await user.click(screen.getByRole('button', { name: 'Turn down request' }))
    expect(screen.getByText('This is required.')).toBeInTheDocument()

    await user.selectOptions(screen.getByLabelText('Reason'), 'other')
    await user.click(screen.getByRole('button', { name: 'Turn down request' }))
    expect(screen.getByText('This is required.')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/reject')).toHaveLength(0)

    await user.type(screen.getByLabelText(/A few words about the reason/), 'Going home for a festival')
    await user.click(screen.getByRole('button', { name: 'Turn down request' }))
    expect(await screen.findByText(/You turned down this request/)).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/reject')[0].body).toEqual({ reasonCode: 'other', note: 'Going home for a festival' })
  })

  it('a job someone else already took says so and reloads', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved, ...quoteList,
      'GET /provider/jobs/b1': { body: job() },
      'POST /bookings/b1/accept': { status: 409, body: { code: 'RESPONSE_WINDOW_EXPIRED' } },
    })
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Accept job' }))
    await user.click(screen.getByRole('button', { name: 'Accept job' }))
    expect(await screen.findByText('The time to answer this request is over.')).toBeInTheDocument()
    await waitFor(() => expect(api.find('GET', '/provider/jobs/b1').length).toBeGreaterThan(1))
  })

  it('a pending price on the booking can be changed or taken back', async () => {
    const version = {
      quoteId: 'q1', purpose: 'AfterInspection', versionNo: 1, status: 'Submitted', subtotal: 2000, discount: 0, total: 2000,
      items: [{ lineNo: 1, itemType: 'Labour', description: 'Fix pipe', quantity: 1, unit: null, unitPrice: 2000, amount: 2000 }],
      subtotalsByType: { labour: 2000, materials: 0, travel: 0, other: 0 }, estimatedDuration: null,
      validUntilUtc: '2099-01-15T00:00:00Z', isExpired: false, termsText: null, proposedSlotStartUtc: null, proposedSlotEndUtc: null,
      submittedAtUtc: '2099-01-10T00:00:00Z', decision: { decidedByRole: null, decidedAtUtc: null, channel: null },
    }
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/jobs/b1': { body: job({ bookingType: 'Inspection', status: 'QuotationPending', allowedActions: [] }) },
      'GET /bookings/b1/quotes': { body: { items: [{ quoteId: 'q1', purpose: 'AfterInspection', latest: version, versions: [version] }], pendingCount: 1, currentTotal: null } },
      'POST /quotes/q1/versions/1/withdraw': { body: { quote: { ...version, status: 'Withdrawn' }, booking: null } },
    })
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()
    expect(await screen.findByText('Quote after inspection · v1')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Change price' })).toHaveAttribute('href', '/work/jobs/b1/price?quote=q1')
    await user.click(screen.getByRole('button', { name: 'Take back price' }))
    await user.click(screen.getByRole('button', { name: 'Take back price' }))
    expect(await screen.findByText('Price taken back.')).toBeInTheDocument()
    expect(api.find('POST', '/quotes/q1/versions/1/withdraw')[0].body).toEqual({ reasonCode: null, note: null })
  })
})

describe('quote request (P-11, P-12)', () => {
  it('the inbox opens the request; it shows the area only and the three answers', async () => {
    fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/jobs': { body: { items: [], nextCursor: null, onDuty: true, jobRequests: [{ publicId: 'r1', status: 'Open', service: { publicId: 's2', name: 'Bathroom refit' }, area: { municipality: 'Lalitpur Metro', wardNo: 3 }, preferredFromUtc: null, preferredToUtc: null, budgetMax: null, preferredTimeOfDay: 'Any', expiresAtUtc: '2099-01-08T00:00:00Z', myResponse: 'Pending' }] } },
      'GET /provider/job-requests/r1': { body: request() },
    })
    renderApp('/work/jobs?tab=inbox', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('link', { name: /Bathroom refit/ }))
    expect(await screen.findByText('Up to Rs. 60,000')).toBeInTheDocument()
    expect(screen.getByText('The exact address shows after you accept.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Create quote' })).toHaveAttribute('href', '/work/requests/r1/quote')
    expect(screen.getByRole('button', { name: 'Offer inspection' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Not interested' })).toBeInTheDocument()
  })

  it('a quote is checked, confirmed with its total, and sent with lines and a visit time', async () => {
    let quoted = false
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/job-requests/r1': () => ({ body: quoted ? request({ myResponse: { response: 'Quoted', quote: null, inspectionOffer: null }, allowedActions: ['revise-quote'] }) : request() }),
      'POST /job-requests/r1/quotes': () => { quoted = true; return { status: 201, body: { quoteId: 'q1', versionNo: 1 } } },
    })
    renderApp('/work/requests/r1/quote', { signedIn: true })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Send price' }))
    expect(screen.getAllByText('This is required.').length).toBeGreaterThan(0)
    expect(api.find('POST', '/job-requests/r1/quotes')).toHaveLength(0)

    await user.type(screen.getByLabelText('Description'), 'Fit new tiles')
    await user.clear(screen.getByLabelText('Quantity'))
    await user.type(screen.getByLabelText('Quantity'), '2')
    await user.type(screen.getByLabelText('Unit'), 'day')
    await user.type(screen.getByLabelText('Price per unit'), '4500')
    await user.click(screen.getByRole('button', { name: '+ Add line' }))
    const descriptions = screen.getAllByLabelText('Description')
    await user.type(descriptions[1], 'Tiles')
    await user.selectOptions(screen.getAllByLabelText('Type')[1], 'Materials')
    await user.clear(screen.getAllByLabelText('Quantity')[1])
    await user.type(screen.getAllByLabelText('Quantity')[1], '30')
    await user.type(screen.getAllByLabelText('Price per unit')[1], '250')
    await user.type(screen.getByLabelText('Discount (optional)'), '500')
    await user.type(screen.getByLabelText('Day'), '2099-01-12')
    await user.click(screen.getByRole('button', { name: 'Send price' }))

    expect(screen.getByRole('alertdialog')).toHaveTextContent('Send price v1 for about Rs. 16,000?')
    await user.click(screen.getByRole('button', { name: 'Send price' }))
    expect(await screen.findByText(/Quote v1 sent/)).toBeInTheDocument()

    const post = api.find('POST', '/job-requests/r1/quotes')[0]
    expect(post.headers['Idempotency-Key']).toBeTruthy()
    expect(post.body).toMatchObject({
      items: [
        { itemType: 'Labour', description: 'Fit new tiles', quantity: 2, unit: 'day', unitPrice: 4500 },
        { itemType: 'Materials', description: 'Tiles', quantity: 30, unit: null, unitPrice: 250 },
      ],
      discount: 500, estimatedDuration: null, termsText: null,
      proposedSlotStartUtc: '2099-01-12T04:15:00.000Z', proposedSlotEndUtc: '2099-01-12T06:15:00.000Z',
    })
  })

  it('a visit day outside the customer’s dates is refused before sending', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/job-requests/r1': { body: request() },
    })
    renderApp('/work/requests/r1/quote', { signedIn: true })
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Description'), 'Fit new tiles')
    await user.type(screen.getByLabelText('Price per unit'), '4500')
    await user.type(screen.getByLabelText('Day'), '2099-02-01')
    await user.click(screen.getByRole('button', { name: 'Send price' }))
    expect(screen.getByText('Choose a day inside the customer’s dates.')).toBeInTheDocument()
    expect(api.find('POST', '/job-requests/r1/quotes')).toHaveLength(0)
  })

  it('offers an inspection with terms and a time', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/job-requests/r1': { body: request() },
      'POST /job-requests/r1/inspection-offers': { status: 201, body: {} },
    })
    renderApp('/work/requests/r1', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Offer inspection' }))
    expect(screen.getByText(/The inspection fee is Rs. 500/)).toBeInTheDocument()
    await user.type(screen.getByLabelText('What the visit covers'), 'I will check the tiles.')
    await user.type(screen.getByLabelText('Day'), '2099-01-12')
    await user.click(screen.getByRole('button', { name: 'Send offer' }))
    await user.click(screen.getByRole('button', { name: 'Send offer' }))
    expect(await screen.findByText('Inspection offer sent.')).toBeInTheDocument()
    expect(api.find('POST', '/job-requests/r1/inspection-offers')[0].body).toEqual({
      termsText: 'I will check the tiles.', proposedSlotStartUtc: '2099-01-12T04:15:00.000Z', proposedSlotEndUtc: '2099-01-12T05:15:00.000Z',
    })
  })

  it('"Not interested" sends an optional reason', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/job-requests/r1': { body: request() },
      'POST /job-requests/r1/decline': { body: { jobRequestId: 'r1', response: 'Declined' } },
    })
    renderApp('/work/requests/r1', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Not interested' }))
    await user.click(screen.getByRole('button', { name: 'Send' }))
    expect(await screen.findByText('Marked as not interested.')).toBeInTheDocument()
    expect(api.find('POST', '/job-requests/r1/decline')[0].body).toEqual({ reasonCode: null, note: null })
  })
})
