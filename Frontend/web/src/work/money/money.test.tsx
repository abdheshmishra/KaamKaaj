import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../../test/fakeApi'
import { renderApp } from '../../test/renderApp'
import { periodRange } from './period'

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-23T06:00:00Z')) // Wednesday 11:45 in Kathmandu.
})
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

const worker = (role = 'IndividualWorker') => me({ roles: [{ role: 'Customer' }, { role }], activeRole: role })
const approved = {
  'GET /provider-applications/me': { body: { items: [{ applicationId: 'a0', type: 'Individual', status: 'Approved', currentStep: null, submittedAtUtc: null, reapplyAllowedFromUtc: null }], pendingInvitation: null } },
}
const cashItem = (overrides: Record<string, unknown> = {}) => ({
  purpose: 'BookingPayment', method: 'Cash', status: 'Pending', amountDue: 600, cashRecordedAmount: null,
  customerConfirmedAmount: null, canRecordCash: true, ...overrides,
})
const job = (payments: unknown[]) => ({
  publicId: 'b1', bookingNumber: 'WM-100', bookingType: 'FixedPrice', status: 'WorkSubmitted', allowedActions: [],
  service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-23T04:15:00Z', slotEndUtc: '2026-12-23T06:15:00Z',
  address: { text: 'Near the temple', municipality: 'Lalitpur Metro', wardNo: 3, latitude: null, longitude: null },
  customer: { firstName: 'Ram', phone: '+9779800000151' }, description: null, photos: [], member: null,
  assignDueAtUtc: null, assignmentOverdue: false,
  priceSummary: { baseAmount: 600, currentTotal: 600, visitFee: null, commissionPercent: 10, estimatedNet: 540 },
  paymentMethod: 'Cash', cancellation: null, responseDueAtUtc: null, payments,
})
const quoteList = { 'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: null } } }

const summary = {
  from: '2026-12-01', to: '2026-12-23', gross: 2600, commission: 260, net: 2340, cashCommissionOwed: 60,
  cashCommissionJobs: [{ bookingNumber: 'WM-100', commission: 60 }], settlements: [],
  nextPayout: { expectedDate: '2026-12-25', periodStart: '2026-12-18', periodEnd: '2026-12-24', estimatedAmount: 1800, heldAmount: 0, payoutAccountStatus: 'Missing' },
}
const row = (overrides: Record<string, unknown> = {}) => ({
  bookingPublicId: 'b2', bookingNumber: 'WM-101', completedAtUtc: '2026-12-20T06:00:00Z', service: 'Fan fitting', method: 'Online',
  gross: 2000, commissionPercent: 10, commission: 200, net: 1800, paymentStatus: 'Paid', payoutStatus: 'Pending', payoutDate: null, ...overrides,
})

describe('payout weeks', () => {
  it('run Friday to Thursday in Nepal dates', () => {
    expect(periodRange('thisWeek', '2026-12-23')).toEqual({ from: '2026-12-18', to: '2026-12-23' })
    expect(periodRange('lastWeek', '2026-12-23')).toEqual({ from: '2026-12-11', to: '2026-12-17' })
    expect(periodRange('thisWeek', '2026-12-18')).toEqual({ from: '2026-12-18', to: '2026-12-18' })
    expect(periodRange('thisMonth', '2026-12-23')).toEqual({ from: '2026-12-01', to: '2026-12-23' })
  })
})

describe('record cash (P-16)', () => {
  it('the job shows what is owed; the amount is typed, never prefilled, and a different amount warns first', async () => {
    let recorded = false
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved, ...quoteList,
      'GET /provider/jobs/b1': () => ({ body: job([recorded ? cashItem({ cashRecordedAmount: 550, canRecordCash: false }) : cashItem()]) }),
      'POST /bookings/b1/cash/record': () => { recorded = true; return { body: { paymentPublicId: 'p1', status: 'Pending', cashRecordedAmount: 550, message: null } } },
    })
    const user = userEvent.setup()
    renderApp('/work/jobs/b1', { signedIn: true })

    await user.click(await screen.findByRole('link', { name: 'Record cash' }))
    expect(await screen.findByRole('heading', { name: 'Cash received' })).toBeInTheDocument()
    expect(screen.getByLabelText('Amount received')).toHaveValue('')
    expect(screen.getByText('Commission on cash jobs (10%) is added to what you owe.')).toBeInTheDocument()

    await user.type(screen.getByLabelText('Amount received'), '550')
    await user.click(screen.getByRole('button', { name: 'Record cash' }))
    expect(screen.getByText('Record Rs. 550 received from Ram?')).toBeInTheDocument()
    expect(screen.getByText(/Different from the amount due \(Rs. 600\)/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Record cash' }))

    expect(await screen.findByText('Cash recorded. The customer will confirm the amount.')).toBeInTheDocument()
    expect(screen.getByText('You recorded Rs. 550 received.')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Record cash' })).not.toBeInTheDocument()
    const [call] = api.find('POST', '/bookings/b1/cash/record')
    expect(call.body).toEqual({ purpose: 'BookingPayment', amount: 550 })
    expect(call.headers['Idempotency-Key']).toBeTruthy()
  })
})

describe('earnings (P-17, CO-07)', () => {
  it('shows the summary cards, a row per job and the dispute hold', async () => {
    fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/earnings': { body: { items: [row(), row({ bookingPublicId: 'b3', bookingNumber: 'WM-102', payoutStatus: 'OnHoldDispute' })], deductions: [], page: 1, pageSize: 50, totalCount: 2 } },
      'GET /provider/earnings/summary': { body: summary },
    })
    renderApp('/work/earnings', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Earnings' })).toBeInTheDocument()
    expect(await screen.findByText('Rs. 2,340')).toBeInTheDocument()
    expect(screen.getByText('Add a payout account')).toBeInTheDocument()
    expect(screen.getAllByText('Fan fitting')).toHaveLength(2)
    expect(screen.getByText('On hold — problem reported')).toBeInTheDocument()
    expect(screen.getByText(/Payout for a job with a reported problem is paused/)).toBeInTheDocument()
  })

  it('a company member is told the company manages money', async () => {
    fakeApi({ 'GET /auth/me': { body: worker('CompanyMember') }, ...approved })
    renderApp('/work/earnings', { signedIn: true })
    expect(await screen.findByText('Your company manages earnings and payouts.')).toBeInTheDocument()
  })

  it('a company admin sees the member column and the reports tab', async () => {
    fakeApi({
      'GET /auth/me': { body: worker('CompanyAdmin') }, ...approved,
      'GET /company/earnings': { body: { items: [row({ member: { publicId: 'm1', firstName: 'Hari' } })], deductions: [], page: 1, pageSize: 50, totalCount: 1, summary } },
      'GET /company/reports': { body: { from: '2026-12-01', to: '2026-12-23', jobsCompletedByMember: [{ member: 'Hari', completed: 3 }], cancellationsByCompany: 1, averageRating: 4.5, ratingCount: 2, medianAcceptMinutes: 12, medianAssignLeadHours: null } },
    })
    const user = userEvent.setup()
    renderApp('/work/earnings', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Earnings & reports' })).toBeInTheDocument()
    expect(await screen.findByText('Hari')).toBeInTheDocument()
    await user.click(screen.getByRole('tab', { name: 'Reports' }))
    expect(await screen.findByText('Jobs completed by member')).toBeInTheDocument()
    expect(screen.getByText('12 min')).toBeInTheDocument()
  })
})

describe('payout details (P-21)', () => {
  it('adds the first payout account with If-None-Match after confirming', async () => {
    let saved = false
    const pending = { payoutAccountPublicId: 'pa1', method: 'BankTransfer', accountHolderName: 'Sita Sharma', bankOrWalletName: 'Sample Bank',
      branchName: null, accountNumberMasked: '••••••7890', status: 'PendingReview', holderNameMismatch: false }
    const api = fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/payout-account': () => (saved
        ? { body: { active: null, pending, lastRejected: null }, headers: { ETag: '"e1"' } }
        : { status: 404, body: { code: 'PAYOUT_ACCOUNT_MISSING' } }),
      'PUT /provider/payout-account': () => { saved = true; return { body: { pending, message: 'Saved. We will check it.', warning: null } } },
      'GET /provider/earnings/summary': { body: summary },
      'GET /provider/payouts': { body: { items: [], totalCount: 0 } },
    })
    const user = userEvent.setup()
    renderApp('/work/payouts', { signedIn: true })

    expect(await screen.findByText('Add a payout account to receive weekly payouts.')).toBeInTheDocument()
    expect(await screen.findByText('WM-100')).toBeInTheDocument() // Commission owed on a cash job.
    await user.click(screen.getByRole('button', { name: 'Add payout account' }))
    await user.click(screen.getByRole('button', { name: 'Save account' }))
    expect(screen.getByText('Enter 6 to 20 digits.')).toBeInTheDocument()

    await user.type(screen.getByLabelText('Account holder name'), 'Sita Sharma')
    await user.type(screen.getByLabelText('Bank name'), 'Sample Bank')
    await user.type(screen.getByLabelText('Account number'), '०१२३४५६७८९०')
    await user.click(screen.getByRole('button', { name: 'Save account' }))
    expect(screen.getByText(/Save payout account ending 7890\?/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Save account' }))

    expect(await screen.findByText('Saved. We will check it.')).toBeInTheDocument()
    expect(screen.getByText('••••••7890')).toBeInTheDocument()
    const [call] = api.find('PUT', '/provider/payout-account')
    expect(call.body).toEqual({ method: 'BankTransfer', accountHolderName: 'Sita Sharma', bankOrWalletName: 'Sample Bank', branchName: '', accountNumber: '01234567890' })
    expect(call.headers['If-None-Match']).toBe('*')
    await waitFor(() => expect(call.headers['If-Match']).toBeUndefined())
  })

  it('lists past payouts with what was taken off and the bookings paid', async () => {
    fakeApi({
      'GET /auth/me': { body: worker() }, ...approved,
      'GET /provider/payout-account': { status: 404, body: { code: 'PAYOUT_ACCOUNT_MISSING' } },
      'GET /provider/earnings/summary': { body: summary },
      'GET /provider/payouts': { body: { items: [{ payoutPublicId: 'po1', periodStart: '2026-12-11', periodEnd: '2026-12-17', grossPayable: 1800,
        cashCommissionDeducted: 60, refundRecoveryDeducted: 0, amount: 1740, status: 'Paid', holdReason: null, transferReference: 'BANK-77',
        paidAtUtc: '2026-12-18T06:00:00Z', accountLast4: '7890' }], totalCount: 1 } },
      'GET /provider/payouts/po1': { body: { payoutPublicId: 'po1', status: 'Paid', amount: 1740, lines: [{ bookingNumber: 'WM-101', net: 1800 }], deductions: [] } },
    })
    const user = userEvent.setup()
    renderApp('/work/payouts', { signedIn: true })

    await user.click(await screen.findByText(/11 Dec/))
    expect(await screen.findByText('WM-101')).toBeInTheDocument()
    expect(screen.getByText('− Rs. 60')).toBeInTheDocument()
    expect(screen.getByText(/Reference BANK-77/)).toBeInTheDocument()
  })
})
