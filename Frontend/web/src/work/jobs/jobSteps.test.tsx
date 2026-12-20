import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'

afterEach(() => vi.unstubAllGlobals())

const worker = (role = 'IndividualWorker') => me({ roles: [{ role: 'Customer' }, { role }], activeRole: role })
const approved = {
  'GET /provider-applications/me': { body: { items: [{ applicationId: 'a0', type: 'Individual', status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } },
}
const summary = (status: string) => ({ body: { publicId: 'b1', bookingNumber: 'WM-100', status, allowedActions: [] } })

function job(overrides: Record<string, unknown> = {}) {
  return {
    publicId: 'b1', bookingNumber: 'WM-100', bookingType: 'FixedPrice', status: 'Accepted', allowedActions: ['start-travel', 'cancel'],
    service: { publicId: 's1', name: 'Tap repair' }, quantity: null,
    slotStartUtc: '2099-01-12T04:15:00Z', slotEndUtc: '2099-01-12T06:15:00Z',
    address: { text: 'Near the temple, Lalitpur Metro-3', municipality: 'Lalitpur Metro', wardNo: 3, latitude: null, longitude: null },
    customer: { firstName: 'Ram', phone: '+9779800000151' }, description: null, photos: [], member: null,
    assignDueAtUtc: null, assignmentOverdue: false,
    priceSummary: { baseAmount: 500, currentTotal: 500, visitFee: null, commissionPercent: 10, estimatedNet: 450 },
    paymentMethod: 'Cash', cancellation: null, responseDueAtUtc: null, ...overrides,
  }
}

const common = (extra: Record<string, unknown> = {}) => ({
  'GET /auth/me': { body: worker() }, ...approved,
  'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: 500 } },
  'GET /bookings/b1/timeline': { body: { items: [{ occurredAtUtc: '2099-01-10T04:00:00Z', fromStatus: 'Requested', toStatus: 'Accepted', action: 'accept', actorRole: 'IndividualWorker', reasonLabel: null }], nextCursor: null } },
  'GET /catalog/services/s1': { body: { priceBasis: 'Fixed' } },
  ...extra,
})

describe('doing the job (P-13, P-14, P-15)', () => {
  it('start travel asks first, then the arrival code is typed in (Nepali digits too) and checked', async () => {
    let status = 'Accepted'
    const api = fakeApi(common({
      'GET /provider/jobs/b1': () => ({ body: status === 'Accepted' ? job()
        : status === 'WorkerEnRoute' ? job({ status, allowedActions: ['verify-arrival', 'cancel'] })
        : job({ status, allowedActions: ['start-work', 'cancel'] }) }),
      'POST /bookings/b1/start-travel': () => { status = 'WorkerEnRoute'; return summary(status) },
      'POST /bookings/b1/verify-arrival': () => { status = 'Arrived'; return summary(status) },
    }))
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Start travel' }))
    expect(screen.getByRole('alertdialog')).toHaveTextContent('Ram will be told you are on the way')
    expect(api.find('POST', '/bookings/b1/start-travel')).toHaveLength(0)
    await user.click(screen.getByRole('button', { name: 'Start travel' }))
    expect(await screen.findByText('You are on the way. The customer has been told.')).toBeInTheDocument()

    const code = await screen.findByLabelText('Arrival code')
    await user.type(code, '123')
    await user.click(screen.getByRole('button', { name: 'Confirm arrival' }))
    expect(screen.getByText('Enter the 6-digit code.')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/verify-arrival')).toHaveLength(0)
    await user.clear(code)
    await user.type(code, '४५६७८९')
    await user.click(screen.getByRole('button', { name: 'Confirm arrival' }))
    expect(await screen.findByText('Arrival confirmed.')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/verify-arrival')[0].body).toEqual({ code: '456789' })
    expect(await screen.findByRole('button', { name: 'Start work' })).toBeInTheDocument()
  })

  it('a wrong code says how many tries are left and clears the box', async () => {
    fakeApi(common({
      'GET /provider/jobs/b1': { body: job({ status: 'WorkerEnRoute', allowedActions: ['verify-arrival'] }) },
      'POST /bookings/b1/verify-arrival': { status: 422, body: { code: 'OTP_INVALID', detail: 'That code is not correct.', attemptsLeft: 2 } },
    }))
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Arrival code'), '111111')
    await user.click(screen.getByRole('button', { name: 'Confirm arrival' }))
    expect(await screen.findByText('Wrong code — 2 tries left.')).toBeInTheDocument()
    expect(screen.getByLabelText('Arrival code')).toHaveValue('')
  })

  it('a "starting from" job asks for the on-site price before work can start', async () => {
    fakeApi(common({
      'GET /provider/jobs/b1': { body: job({ status: 'Arrived', allowedActions: ['start-work', 'cancel'] }) },
      'GET /catalog/services/s1': { body: { priceBasis: 'StartingFrom' } },
    }))
    renderApp('/work/jobs/b1', { signedIn: true })
    expect(await screen.findByText(/Send the on-site price first/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Start work' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: /on-site price/i })).toHaveAttribute('href', '/work/jobs/b1/price')
  })

  it('hand in needs a photo or notes, asks first, then waits for the customer', async () => {
    let status = 'InProgress'
    const api = fakeApi(common({
      'GET /provider/jobs/b1': () => ({ body: status === 'InProgress' ? job({ status, allowedActions: ['submit-work', 'submit-quote'] })
        : job({ status, allowedActions: ['verify-completion'] }) }),
      'POST /bookings/b1/submit-work': () => { status = 'WorkSubmitted'; return summary(status) },
    }))
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByRole('link', { name: 'Hand in work' }))

    await user.click(await screen.findByRole('button', { name: 'Hand in work' }))
    expect(screen.getByText('Add at least one photo, or notes of at least 10 characters.')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Notes (optional)'), 'Changed the washer and tightened the tap.')
    await user.click(screen.getByRole('button', { name: 'Hand in work' }))
    expect(screen.getByRole('alertdialog')).toHaveTextContent('Hand in the work for Ram to check?')
    await user.click(screen.getByRole('button', { name: 'Hand in work' }))

    expect(await screen.findByText('Work handed in. The customer now checks it.')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/submit-work')[0].body).toEqual({ photoUploadIds: [], notes: 'Changed the washer and tightened the tap.' })
    expect(await screen.findByLabelText('Completion code')).toBeInTheDocument()
  })

  it('hand in waits while an extra work price is pending', async () => {
    const extra = {
      quoteId: 'q1', purpose: 'ExtraWork', versionNo: 1, status: 'Submitted', subtotal: 300, discount: 0, total: 300,
      items: [{ lineNo: 1, itemType: 'Labour', description: 'Second tap', quantity: 1, unit: null, unitPrice: 300, amount: 300 }],
      subtotalsByType: { labour: 300, materials: 0, travel: 0, other: 0 }, estimatedDuration: null,
      validUntilUtc: '2099-01-15T00:00:00Z', isExpired: false, termsText: null, proposedSlotStartUtc: null, proposedSlotEndUtc: null,
      submittedAtUtc: '2099-01-10T00:00:00Z', decision: { decidedByRole: null, decidedAtUtc: null, channel: null },
    }
    fakeApi(common({
      'GET /provider/jobs/b1': { body: job({ status: 'InProgress', allowedActions: ['submit-work', 'submit-quote'] }) },
      'GET /bookings/b1/quotes': { body: { items: [{ quoteId: 'q1', purpose: 'ExtraWork', latest: extra, versions: [extra] }], pendingCount: 1, currentTotal: 500 } },
    }))
    renderApp('/work/jobs/b1', { signedIn: true })
    expect(await screen.findByText(/Waiting for the customer to answer the extra work price/)).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Hand in work' })).not.toBeInTheDocument()
  })
})

describe('cancel, report and support (P-20)', () => {
  it('cancelling needs a reason, "Other" needs a note, and no fee is sent', async () => {
    let cancelled = false
    const api = fakeApi(common({
      'GET /provider/jobs/b1': () => ({ body: cancelled ? job({ status: 'Cancelled', allowedActions: [] }) : job() }),
      'GET /bookings/b1/cancel-preview': { body: { cancellable: true, fee: 0, feeApplies: false, feeReasonText: null, travelStartedAtUtc: null,
        reasons: [{ code: 'transport-problem', label: 'Transport problem', requiresText: false }, { code: 'other', label: 'Other', requiresText: true }] } },
      'POST /bookings/b1/cancel': () => { cancelled = true; return summary('Cancelled') },
    }))
    renderApp('/work/jobs/b1', { signedIn: true })
    const user = userEvent.setup()
    expect(await screen.findByRole('link', { name: 'Contact support' })).toHaveAttribute('href', '/cases/new')
    await user.click(screen.getByRole('link', { name: 'Cancel job' }))

    expect(await screen.findByText(/recorded and reviewed/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Cancel job' }))
    expect(screen.getByText('This is required.')).toBeInTheDocument()
    await user.click(screen.getByLabelText('Other'))
    await user.click(screen.getByRole('button', { name: 'Cancel job' }))
    expect(screen.getByText('This is required.')).toBeInTheDocument()
    await user.type(screen.getByLabelText(/A few words about the reason/), 'Bike broke down')
    await user.click(screen.getByRole('button', { name: 'Cancel job' }))
    await user.click(screen.getByRole('button', { name: 'Cancel job' }))

    expect(await screen.findByText('Job cancelled. The customer has been told.')).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/cancel')[0].body).toEqual({ reasonCode: 'other', note: 'Bike broke down' })
  })

  it('reports a problem after the job and shows the case number', async () => {
    const api = fakeApi(common({
      'GET /provider/jobs/b1': { body: job({ status: 'Completed', allowedActions: ['report-problem'] }) },
      'POST /bookings/b1/report-problem': { body: { publicId: 'b1', bookingNumber: 'WM-100', status: 'Disputed', allowedActions: [], case: { publicId: 'c1', caseNumber: 'CS-1001' } } },
    }))
    renderApp('/work/jobs/b1/report', { signedIn: true })
    const user = userEvent.setup()
    await user.click(await screen.findByLabelText('Customer did not pay'))
    await user.type(screen.getByLabelText('What happened?'), 'Customer refused to pay the agreed amount.')
    await user.click(screen.getByRole('button', { name: 'Report problem' }))
    expect(await screen.findByText(/case CS-1001/)).toBeInTheDocument()
    expect(api.find('POST', '/bookings/b1/report-problem')[0].body).toEqual({ categoryCode: 'payment-issue', description: 'Customer refused to pay the agreed amount.', uploadIds: [] })
  })

  it('a step page for a job that moved on says so', async () => {
    fakeApi(common({ 'GET /provider/jobs/b1': { body: job({ status: 'Completed', allowedActions: [] }) } }))
    renderApp('/work/jobs/b1/submit', { signedIn: true })
    expect(await screen.findByText(/can’t be done on this job right now/)).toBeInTheDocument()
  })
})
