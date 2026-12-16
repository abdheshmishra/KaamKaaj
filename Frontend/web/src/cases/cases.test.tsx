import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-16T05:00:00Z')) // 10:45 in Kathmandu.
})
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

const booking = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'b1', bookingNumber: 'WM-10001', bookingType: 'FixedPrice', status: 'Accepted', allowedActions: ['cancel'],
  service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-16T06:15:00Z',
  slotEndUtc: '2026-12-16T07:15:00Z', address: { label: 'Home', text: 'Near the temple, Sample Metro-4', wardId: 11 },
  description: 'The kitchen tap drips.', photos: [], provider: { publicId: 'p1', displayName: 'Sita S.', type: 'Individual', photoUrl: null },
  member: null, contact: { providerPhone: null, memberPhone: null, companyPhone: null }, paymentMethod: 'Cash',
  priceSummary: { baseAmount: 500, currentTotal: 500, visitFee: null }, responseDueAtUtc: null, assignDueAtUtc: null,
  cancellation: null, completedAtUtc: null, reviewDueAtUtc: null, reviewed: false, ...overrides,
})
const categories = {
  booking: ['work-not-completed', 'poor-quality', 'charged-more-than-agreed', 'no-show', 'other'].map((code) => ({ code, label: code })),
  contactSupport: [{ code: 'account-or-login', label: 'Account or login' }, { code: 'other', label: 'Other' }],
}
const raised = { publicId: 'c1', caseNumber: 'CS-1002', type: 'Complaint', status: 'Open', firstResponseDueAtUtc: '2026-12-16T09:00:00Z', booking: null }
const caseDetail = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'c1', caseNumber: 'CS-1002', type: 'Complaint', status: 'Open', side: 'Raised',
  category: { code: 'charged-more-than-agreed', label: 'Charged more than agreed' },
  booking: { publicId: 'b1', bookingNumber: 'WM-10001', serviceName: 'Tap repair', status: 'Accepted' },
  createdAtUtc: '2026-12-16T05:00:00Z', firstResponseDueAtUtc: '2026-12-16T09:00:00Z', infoRequestDueAtUtc: null, photoCount: 1,
  messages: [
    { messageId: 'm1', authorRole: 'You', body: 'Asked for Rs. 300 extra.', photo: null, createdAtUtc: '2026-12-16T05:00:00Z' },
    { messageId: 'm2', authorRole: 'You', body: null, photo: { fileId: 'f1', url: 'https://files.test/f1', expiresAtUtc: '2026-12-16T05:10:00Z' }, createdAtUtc: '2026-12-16T05:00:00Z' },
    { messageId: 'm3', authorRole: 'OtherParty', body: 'Only the agreed price.', photo: null, createdAtUtc: '2026-12-16T05:20:00Z' },
    { messageId: 'm4', authorRole: 'SupportTeam', body: 'Please send the receipt.', photo: null, createdAtUtc: '2026-12-16T05:30:00Z' },
  ],
  timeline: [{ status: 'Open', atUtc: '2026-12-16T05:00:00Z' }],
  ...overrides,
})

describe('raising a case (C-23)', () => {
  it('makes a complaint from the booking and opens the new case', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': { body: booking() },
      'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
      'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: 500 } },
      'GET /cases/categories': { body: categories },
      'POST /cases': { status: 201, body: raised },
      'GET /cases/c1': { body: caseDetail() },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1', { signedIn: true })

    await user.click(await screen.findByRole('link', { name: 'Make a complaint' }))
    expect(await screen.findByRole('heading', { name: 'Make a complaint' })).toBeInTheDocument()
    expect(screen.queryByRole('group', { name: 'What is it about?' })).not.toBeInTheDocument()
    // Before the booked time + 30 minutes a no-show can't be reported.
    expect(screen.queryByRole('radio', { name: 'Provider did not come' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Send report' }))
    expect(screen.getByText('Choose the kind of problem.')).toBeInTheDocument()

    await user.click(screen.getByRole('radio', { name: 'Charged more than agreed' }))
    await user.type(screen.getByLabelText('Describe the problem'), '  Asked for Rs. 300 extra.  ')
    await user.click(screen.getByRole('button', { name: 'Send report' }))

    expect(await screen.findByText('Report sent. Case CS-1002.')).toBeInTheDocument()
    const [call] = api.find('POST', '/cases')
    expect(call.body).toEqual({ type: 'Complaint', bookingId: 'b1', categoryCode: 'charged-more-than-agreed',
      description: 'Asked for Rs. 300 extra.', uploadIds: [] })
    expect(call.headers['Idempotency-Key']).toBeTruthy()
  })

  it('reports a no-show once the provider is 30 minutes late', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': { body: booking({ slotStartUtc: '2026-12-16T04:15:00Z' }) },
      'GET /cases/categories': { body: categories },
      'POST /cases': { status: 201, body: { ...raised, type: 'NoShow' } },
      'GET /cases/c1': { body: caseDetail({ type: 'NoShow' }) },
    })
    const user = userEvent.setup()
    renderApp('/cases/new?booking=b1', { signedIn: true })

    await user.click(await screen.findByRole('radio', { name: 'Provider did not come' }))
    expect(screen.getByText('The booking stays as it is until support has looked into it.')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Describe the problem'), 'Nobody came and the phone is off.')
    await user.click(screen.getByRole('button', { name: 'Send report' }))
    await waitFor(() => expect(api.find('POST', '/cases')).toHaveLength(1))
    expect(api.find('POST', '/cases')[0].body).toEqual({ type: 'NoShow', bookingId: 'b1',
      description: 'Nobody came and the phone is off.', uploadIds: [] })
  })

  it('sends handed-in work that can still be disputed to the problem report', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': { body: booking({ status: 'WorkSubmitted', allowedActions: ['report-problem', 'confirm-completion'] }) },
      'GET /cases/categories': { body: categories },
    })
    renderApp('/cases/new?booking=b1', { signedIn: true })
    expect(await screen.findByRole('heading', { name: 'Report a problem' })).toBeInTheDocument()
  })

  it('contacts support about something else, or picks a booking', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /cases/categories': { body: categories },
      'GET /bookings': { body: { items: [], nextCursor: null } },
      'POST /cases': { status: 201, body: { ...raised, type: 'ContactSupport' } },
      'GET /cases/c1': { body: caseDetail({ type: 'ContactSupport', booking: null, category: { code: 'account-or-login', label: 'Account or login' } }) },
    })
    const user = userEvent.setup()
    renderApp('/help', { signedIn: true })
    await user.click(await screen.findByRole('link', { name: 'Contact support' }))

    expect(await screen.findByRole('heading', { name: 'Contact support' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'About a booking' }))
    expect(await screen.findByText('You have no bookings.')).toBeInTheDocument()
    await user.click(screen.getAllByRole('button', { name: 'Something else' })[0])
    await user.click(screen.getByRole('radio', { name: 'Account or sign-in' }))
    await user.type(screen.getByLabelText('Describe the problem'), "I can't change my phone number.")
    await user.click(screen.getByRole('button', { name: 'Send report' }))

    expect(await screen.findByRole('heading', { name: 'Case CS-1002' })).toBeInTheDocument()
    expect(api.find('POST', '/cases')[0].body).toEqual({ type: 'ContactSupport', categoryCode: 'account-or-login',
      description: "I can't change my phone number.", uploadIds: [] })
  })
})

describe('my cases (C-24)', () => {
  it('lists open and closed cases', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /cases?status=open&limit=20': { body: { items: [{ publicId: 'c1', caseNumber: 'CS-1002', type: 'Complaint', status: 'AwaitingInformation',
        side: 'Raised', category: { code: 'poor-quality', label: 'Poor quality' },
        booking: { publicId: 'b1', bookingNumber: 'WM-10001', serviceName: 'Tap repair', status: 'Completed' },
        createdAtUtc: '2026-12-15T05:00:00Z', lastUpdateAtUtc: '2026-12-16T04:00:00Z' }], nextCursor: null } },
      'GET /cases?status=closed&limit=20': { body: { items: [], nextCursor: null } },
    })
    const user = userEvent.setup()
    renderApp('/account', { signedIn: true })
    await user.click(await screen.findByRole('link', { name: 'My cases' }))

    const row = await screen.findByRole('link', { name: /CS-1002/ })
    expect(row).toHaveAttribute('href', '/cases/c1')
    expect(within(row).getByText('CS-1002 · Complaint')).toBeInTheDocument()
    expect(within(row).getByText('We need more information')).toBeInTheDocument()
    expect(within(row).getByText('WM-10001 · Tap repair')).toBeInTheDocument()
    expect(within(row).getByText('Poor quality')).toBeInTheDocument()
    await user.click(screen.getByRole('tab', { name: 'Closed' }))
    expect(await screen.findByText('You have no closed cases.')).toBeInTheDocument()
    expect(api.find('GET', '/cases')).toHaveLength(2)
  })
})

describe('a case (C-24 detail)', () => {
  it('shows the messages and sends a reply', async () => {
    let replied = false
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /cases/c1': () => ({ body: caseDetail({
        status: 'AwaitingInformation', infoRequestDueAtUtc: '2026-12-17T09:00:00Z',
        messages: [...caseDetail().messages, ...(replied ? [{ messageId: 'm5', authorRole: 'You', body: 'Receipt attached soon.', photo: null, createdAtUtc: '2026-12-16T05:40:00Z' }] : [])],
      }) }),
      'POST /cases/c1/messages': () => {
        replied = true
        return { status: 201, body: { items: [] } }
      },
    })
    const user = userEvent.setup()
    renderApp('/cases/c1', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Case CS-1002' })).toBeInTheDocument()
    expect(screen.getByText(/Support asked for more information\./)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'WM-10001' })).toHaveAttribute('href', '/bookings/b1')
    const messages = within(screen.getByRole('region', { name: 'Messages' }))
    expect(messages.getByText('Only the agreed price.')).toBeInTheDocument()
    expect(messages.getByText(/^The provider ·/)).toBeInTheDocument()
    expect(messages.getByText(/^Support team ·/)).toBeInTheDocument()
    expect(messages.getByRole('img', { name: 'Photo added to the case' })).toHaveAttribute('src', 'https://files.test/f1')

    await user.click(screen.getByRole('button', { name: 'Send' }))
    expect(screen.getByText('Write a message or add a photo.')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Your reply'), 'Receipt attached soon.')
    await user.click(screen.getByRole('button', { name: 'Send' }))
    expect(await screen.findByText('Receipt attached soon.', { selector: 'p' })).toBeInTheDocument()
    expect(api.find('POST', '/cases/c1/messages')[0].body).toEqual({ body: 'Receipt attached soon.', uploadIds: [] })
    expect(screen.getByLabelText('Your reply')).toHaveValue('')
  })

  it('has no reply box once closed', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /cases/c1': { body: caseDetail({ status: 'Resolved', timeline: [{ status: 'Open', atUtc: '2026-12-15T05:00:00Z' }, { status: 'Resolved', atUtc: '2026-12-16T04:00:00Z' }] }) },
    })
    renderApp('/cases/c1', { signedIn: true })
    expect(await screen.findByText('This case is closed.')).toBeInTheDocument()
    expect(screen.getByText('Support has resolved this case.')).toBeInTheDocument()
    expect(screen.queryByLabelText('Your reply')).not.toBeInTheDocument()
    const steps = within(screen.getByRole('region', { name: 'Case steps' }))
    expect(steps.getAllByRole('listitem')).toHaveLength(2)
  })
})
