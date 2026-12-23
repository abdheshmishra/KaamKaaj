import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import type { ReactNode } from 'react'
import { session } from '../api/session'
import BookingDetail from '../app/booking/[bookingId]/index'
import Check from '../app/booking/[bookingId]/check'
import Pay from '../app/booking/[bookingId]/pay'
import Receipt from '../app/booking/[bookingId]/receipt'
import Earnings from '../app/work/earnings'
import RecordCash from '../app/work/job/[bookingId]/cash'
import JobScreen from '../app/work/job/[bookingId]/index'
import Payouts from '../app/work/payouts'
import { openCheckout } from '../payments/checkout'

// Step 9.8: paying on the phone (online through the payment company's page, or cash), receipts, and the provider's
// cash record, earnings and payout account — real screens, fake API.
jest.mock('../payments/checkout', () => ({
  returnUrl: (bookingId: string, paymentId: string) => `workermarketplace://booking/${bookingId}/pay?paymentId=${paymentId}`,
  openCheckout: jest.fn(async () => true),
}))

type Reply = { status?: number; body?: unknown; headers?: Record<string, string> }
type Call = { method: string; path: string; body: unknown; headers: Record<string, string> }
const response = (status: number, body: unknown, headers: Record<string, string> = {}) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: (name: string) => headers[name] ?? null } }) as unknown as Response

let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}
let calls: Call[] = []
function fakeApi(table: Record<string, Reply | (() => Reply)>) {
  const fetchMock = jest.fn(async (url: string, init?: RequestInit) => {
    const method = init?.method ?? 'GET'
    const path = url.replace(/^.*\/api\/v1/, '').split('?')[0]
    calls.push({ method, path, body: init?.body ? JSON.parse(String(init.body)) : undefined, headers: (init?.headers ?? {}) as Record<string, string> })
    const entry = table[`${method} ${path}`]
    const reply = typeof entry === 'function' ? entry() : entry
    return reply ? response(reply.status ?? 200, reply.body ?? {}, reply.headers) : response(404, { title: 'Not found' })
  })
  Object.defineProperty(globalThis, 'fetch', { value: fetchMock, writable: true, configurable: true })
}
const sent = (method: string, path: string) => calls.filter((c) => c.method === method && c.path === path)

const routes = {
  'booking/[bookingId]/index': BookingDetail,
  'booking/[bookingId]/check': Check,
  'booking/[bookingId]/pay': Pay,
  'booking/[bookingId]/receipt': Receipt,
  'work/job/[bookingId]/index': JobScreen,
  'work/job/[bookingId]/cash': RecordCash,
  'work/earnings': Earnings,
  'work/payouts': Payouts,
}

const hari = { publicId: 'p1', displayName: 'Hari T.', type: 'Individual', photoUrl: null }
const booking = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'b1', bookingNumber: 'WM-1001', bookingType: 'FixedPrice', status: 'Completed', allowedActions: [],
  service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-23T04:15:00Z', slotEndUtc: '2026-12-23T06:15:00Z',
  address: { label: 'Home', text: 'Near the temple', wardId: 11 }, description: null, photos: [], provider: hari, member: null,
  contact: { providerPhone: null, memberPhone: null, companyPhone: null }, paymentMethod: 'Online',
  priceSummary: { baseAmount: 650, currentTotal: 650, visitFee: null }, responseDueAtUtc: null, assignDueAtUtc: null,
  cancellation: null, completedAtUtc: '2026-12-23T06:00:00Z', reviewDueAtUtc: null, reviewed: false, ...overrides,
})
const item = (overrides: Record<string, unknown> = {}) => ({
  paymentPublicId: 'pay1', purpose: 'BookingPayment', method: 'Online', onlineProvider: 'TestGateway', status: 'Pending',
  amountDue: 650, lines: [{ label: 'Tap repair', amount: 650 }], cashRecordedAmount: null, customerConfirmedAmount: null,
  attemptCount: 0, lastAttempt: null, paidAtUtc: null, receiptAvailable: false, allowedActions: ['payOnline', 'switchToCash'], ...overrides,
})
const payment = (items: unknown[], overrides: Record<string, unknown> = {}) => ({
  bookingPublicId: 'b1', bookingNumber: 'WM-1001', bookingStatus: 'Completed', paymentMethod: 'Online', paymentActionsPaused: false, items, ...overrides,
})
const receipt = {
  receiptNumber: 'RC-10001', paymentPublicId: 'pay1', purpose: 'BookingPayment', documentType: 'Receipt', bookingNumber: 'WM-1001',
  issuedAtUtc: '2026-12-23T06:10:00Z', customerName: 'Asha Rai', provider: { displayName: 'Hari T.', type: 'Individual', companyRegistrationNo: null, panVatNo: null },
  service: 'Tap repair', area: 'Sample Metro-4', lines: [{ label: 'Tap repair', amount: 650 }], total: 650,
  payment: { method: 'Online', onlineProvider: 'TestGateway', status: 'Paid', paidAtUtc: '2026-12-23T06:10:00Z', transactionReference: 'TGT-ABC' },
  refunds: [], taxNote: 'This is a receipt, not a tax invoice.',
}
const me = (activeRole: string) => ({
  userId: 'u1', phone: '+9779800000102', fullName: 'Hari Thapa', preferredLanguage: 'en', status: 'Active', profileComplete: true,
  terms: { requiredVersions: {}, acceptanceRequired: false, ageConfirmed18: true }, restriction: null, roles: [{ role: activeRole }], activeRole,
})

beforeEach(async () => {
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  calls = []
  session.reset()
  fakeApi({})
  jest.mocked(openCheckout).mockClear()
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
})

it('the booking shows what is owed, and paying online opens the company page with a way back to the app', async () => {
  fakeApi({
    'GET /bookings/b1': { body: booking() },
    'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
    'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: null } },
    'GET /bookings/b1/payment': { body: payment([item()]) },
    'POST /payments/initiate': { body: { paymentPublicId: 'pay1', attemptId: 'at1', amount: 650, onlineProvider: 'TestGateway',
      expiresAtUtc: '2026-12-23T07:00:00Z', launch: { httpMethod: 'GET', url: 'http://10.0.2.2:5080/api/v1/test-gateway/checkout/TG-1', formFields: {} } } },
  })
  await renderRouter(routes, { initialUrl: '/booking/b1', wrapper })
  expect(await screen.findByTestId('payments')).toHaveTextContent(/Unpaid.*Job payment: Rs\. 650/)
  await fireEvent.press(screen.getByTestId('go-pay'))

  expect(await screen.findByTestId('amount-due')).toHaveTextContent('Rs. 650')
  await fireEvent.press(screen.getByTestId('pay-online'))
  await waitFor(() => expect(openCheckout).toHaveBeenCalledWith(expect.objectContaining({ httpMethod: 'GET' })))
  const [call] = sent('POST', '/payments/initiate')
  expect(call.body).toEqual({ bookingId: 'b1', purpose: 'BookingPayment', returnUrl: 'workermarketplace://booking/b1/pay?paymentId=pay1' })
  expect(call.headers['Idempotency-Key']).toBeTruthy()
})

it('back from the payment company, the server check decides: verified shows the receipt', async () => {
  fakeApi({
    'GET /bookings/b1': { body: booking() },
    'GET /bookings/b1/payment': { body: payment([item()]) },
    'POST /payments/pay1/verify': { body: { paymentPublicId: 'pay1', status: 'Paid', verification: 'Verified', paidAtUtc: '2026-12-23T06:10:00Z', receiptAvailable: true } },
    'GET /bookings/b1/receipt': { body: receipt },
  })
  const r = await renderRouter(routes, { initialUrl: '/booking/b1/pay?paymentId=pay1&attemptId=at1&checkoutId=TG-1&status=success', wrapper })

  expect(await screen.findByText('Payment received. Thank you!')).toBeTruthy()
  expect(screen.getByTestId('receipt-number')).toHaveTextContent('RC-10001')
  expect(screen.getByText('TGT-ABC')).toBeTruthy()
  expect(r.getPathname()).toBe('/booking/b1/receipt')
  const verify = sent('POST', '/payments/pay1/verify')
  expect(verify).toHaveLength(1)
  expect(verify[0].body).toEqual({ attemptId: 'at1', providerReturn: { checkoutId: 'TG-1', status: 'success' } })
})

it('a payment the server could not confirm offers try again or cash instead', async () => {
  let method = 'Online'
  fakeApi({
    'GET /bookings/b1': { body: booking() },
    'GET /bookings/b1/payment': () => ({ body: payment([item(method === 'Cash'
      ? { method: 'Cash', allowedActions: ['switchToOnline'] }
      : { lastAttempt: { status: 'Failed', atUtc: '2026-12-23T06:05:00Z', reference: null } })]) }),
    'POST /payments/pay1/verify': { body: { paymentPublicId: 'pay1', status: 'Pending', verification: 'Failed', paidAtUtc: null, receiptAvailable: false } },
    'PUT /bookings/b1/payment-method': () => { method = 'Cash'; return { body: payment([]) } },
  })
  await renderRouter(routes, { initialUrl: '/booking/b1/pay?paymentId=pay1&attemptId=at1', wrapper })

  expect(await screen.findByText('Payment not confirmed. You can try again or pay in cash instead.')).toBeTruthy()
  expect(screen.getByTestId('pay-online')).toHaveTextContent('Try again')
  await fireEvent.press(screen.getByTestId('cash-instead'))
  await waitFor(() => expect(sent('PUT', '/bookings/b1/payment-method')[0]?.body).toEqual({ method: 'Cash' }))
  expect(await screen.findByTestId('cash-waiting')).toHaveTextContent(/Waiting for Hari T\. to record the payment/)
})

it('cash: the customer confirms a different amount than the one recorded', async () => {
  fakeApi({
    'GET /bookings/b1': { body: booking({ paymentMethod: 'Cash' }) },
    'GET /bookings/b1/payment': { body: payment([item({ method: 'Cash', cashRecordedAmount: 650, allowedActions: ['confirmCash'] })]) },
    'POST /bookings/b1/cash/confirm': { body: { paymentPublicId: 'pay1', status: 'CashMismatch', cashRecordedAmount: 650, customerConfirmedAmount: 600, message: null } },
  })
  await renderRouter(routes, { initialUrl: '/booking/b1/pay', wrapper })

  expect(await screen.findByText('Hari T. recorded Rs. 650 received. Is this right?')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('paid-different'))
  await fireEvent.press(screen.getByTestId('confirm-amount'))
  expect(screen.getByText('Enter an amount in rupees, like 1500.')).toBeTruthy()
  await fireEvent.changeText(screen.getByTestId('cash-amount'), '६००')
  await fireEvent.press(screen.getByTestId('confirm-amount'))
  expect(screen.getByText('Confirm you paid Rs. 600 in cash?')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('confirm-yes'))
  await waitFor(() => expect(sent('POST', '/bookings/b1/cash/confirm')[0]?.body).toEqual({ purpose: 'BookingPayment', amount: 600 }))
})

it('confirming the work also confirms the recorded cash amount, then shows this booking (also when opened from a link)', async () => {
  fakeApi({
    'GET /bookings/b1': { body: booking({ status: 'WorkSubmitted', paymentMethod: 'Cash', allowedActions: ['confirm-completion'], completedAtUtc: null }) },
    'GET /bookings/b1/payment': { body: payment([item({ method: 'Cash', cashRecordedAmount: 650, allowedActions: [] })], { bookingStatus: 'WorkSubmitted' }) },
    'GET /bookings/b1/otp/completion': { body: { purpose: 'completion', code: '123456', state: 'Active', expiresAtUtc: null, attemptsLeft: 5 } },
    'POST /bookings/b1/confirm-completion': { body: { publicId: 'b1', bookingNumber: 'WM-1001', status: 'Completed', allowedActions: [] } },
  })
  const r = await renderRouter(routes, { initialUrl: '/booking/b1/check', wrapper })

  expect(await screen.findByText('Yes, I paid Rs. 650')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('confirm-work'))
  expect(screen.getByText('Confirm the work is complete and that you paid Rs. 650 in cash?')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('confirm-yes'))
  await waitFor(() => expect(sent('POST', '/bookings/b1/confirm-completion')[0]?.body).toEqual({ cashAmountConfirmed: 650 }))
  // Found on the emulator: opened from a link, going "back" showed whatever screen was open before.
  await waitFor(() => expect(r.getPathname()).toBe('/booking/b1'))
})

it('the receipt says when it is not ready yet', async () => {
  fakeApi({ 'GET /bookings/b1/receipt': { status: 404, body: { code: 'NOT_FOUND' } } })
  await renderRouter(routes, { initialUrl: '/booking/b1/receipt', wrapper })
  expect(await screen.findByText('Your receipt will be ready after the payment is recorded.')).toBeTruthy()
})

describe('provider app', () => {
  const job = (payments: unknown[]) => ({
    publicId: 'b1', bookingNumber: 'WM-1001', bookingType: 'FixedPrice', status: 'WorkSubmitted', allowedActions: [],
    service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-23T04:15:00Z', slotEndUtc: '2026-12-23T06:15:00Z',
    address: { text: 'Near the temple', municipality: 'Sample Metro', wardNo: 4, latitude: null, longitude: null },
    customer: { firstName: 'Asha', phone: '+9779800000151' }, description: null, photos: [], member: null, assignDueAtUtc: null, assignmentOverdue: false,
    priceSummary: { baseAmount: 650, currentTotal: 650, visitFee: null, commissionPercent: 10, estimatedNet: 585 },
    paymentMethod: 'Cash', cancellation: null, responseDueAtUtc: null, payments,
  })
  const cash = (overrides: Record<string, unknown> = {}) => ({
    purpose: 'BookingPayment', method: 'Cash', status: 'Pending', amountDue: 650, cashRecordedAmount: null, customerConfirmedAmount: null, canRecordCash: true, ...overrides,
  })

  it('records the cash received: typed, never prefilled, and a different amount warns first', async () => {
    let recorded = false
    fakeApi({
      'GET /auth/me': { body: me('IndividualWorker') },
      'GET /provider/jobs/b1': () => ({ body: job([recorded ? cash({ cashRecordedAmount: 600, canRecordCash: false }) : cash()]) }),
      'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: null } },
      'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
      'POST /bookings/b1/cash/record': () => { recorded = true; return { body: { paymentPublicId: 'p1', status: 'Pending', cashRecordedAmount: 600, message: null } } },
    })
    const r = await renderRouter(routes, { initialUrl: '/work/job/b1', wrapper })
    await fireEvent.press(await screen.findByTestId('record-cash'))

    expect(await screen.findByTestId('cash-received')).toHaveProp('value', '')
    expect(screen.getByText('Commission on cash jobs (10%) is added to what you owe.')).toBeTruthy()
    await fireEvent.changeText(screen.getByTestId('cash-received'), '600')
    await fireEvent.press(screen.getByTestId('record-cash-submit'))
    expect(screen.getByText('Record Rs. 600 received from Asha?')).toBeTruthy()
    expect(screen.getByText(/Different from the amount due \(Rs. 650\)/)).toBeTruthy()
    await fireEvent.press(screen.getByTestId('confirm-yes'))

    await waitFor(() => expect(r.getPathname()).toBe('/work/job/b1'))
    expect(await screen.findByText('Cash recorded. The customer will confirm the amount.')).toBeTruthy()
    expect(await screen.findByText('You recorded Rs. 600 received.')).toBeTruthy()
    const [call] = sent('POST', '/bookings/b1/cash/record')
    expect(call.body).toEqual({ purpose: 'BookingPayment', amount: 600 })
  })

  it('recording cash from a link to the cash screen ends on that job', async () => {
    let recorded = false
    fakeApi({
      'GET /auth/me': { body: me('IndividualWorker') },
      'GET /provider/jobs/b1': () => ({ body: job([recorded ? cash({ cashRecordedAmount: 650, canRecordCash: false }) : cash()]) }),
      'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: null } },
      'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
      'POST /bookings/b1/cash/record': () => { recorded = true; return { body: { paymentPublicId: 'p1', status: 'Pending', cashRecordedAmount: 650, message: null } } },
    })
    const r = await renderRouter(routes, { initialUrl: '/work/job/b1/cash?purpose=BookingPayment', wrapper })
    await fireEvent.changeText(await screen.findByTestId('cash-received'), '650')
    await fireEvent.press(screen.getByTestId('record-cash-submit'))
    await fireEvent.press(screen.getByTestId('confirm-yes'))

    await waitFor(() => expect(r.getPathname()).toBe('/work/job/b1'))
    expect(await screen.findByText('You recorded Rs. 650 received.')).toBeTruthy()
  })

  const summary = {
    from: '2026-12-01', to: '2026-12-23', gross: 2600, commission: 260, net: 2340, cashCommissionOwed: 65,
    cashCommissionJobs: [{ bookingNumber: 'WM-1001', commission: 65 }], settlements: [],
    nextPayout: { expectedDate: '2026-12-25', periodStart: '2026-12-18', periodEnd: '2026-12-24', estimatedAmount: 1800, heldAmount: 0, payoutAccountStatus: 'Missing' },
  }

  it('earnings show the summary and a card per job; members are told the company manages money', async () => {
    fakeApi({
      'GET /auth/me': { body: me('IndividualWorker') },
      'GET /provider/earnings': { body: { items: [{ bookingPublicId: 'b2', bookingNumber: 'WM-1002', completedAtUtc: '2026-12-20T06:00:00Z',
        service: 'Fan fitting', method: 'Online', gross: 2000, commissionPercent: 10, commission: 200, net: 1800, paymentStatus: 'Paid',
        payoutStatus: 'OnHoldDispute', payoutDate: null }], deductions: [], page: 1, pageSize: 50, totalCount: 1 } },
      'GET /provider/earnings/summary': { body: summary },
    })
    await renderRouter(routes, { initialUrl: '/work/earnings', wrapper })
    expect(await screen.findByTestId('summary')).toHaveTextContent(/Rs\. 2,340.*Rs\. 65.*Rs\. 1,800.*Add a payout account/)
    expect(await screen.findByText('Fan fitting')).toBeTruthy()
    expect(screen.getByText('On hold — problem reported')).toBeTruthy()
  })

  it('a company member does not see money', async () => {
    fakeApi({ 'GET /auth/me': { body: me('CompanyMember') } })
    await renderRouter(routes, { initialUrl: '/work/earnings', wrapper })
    expect(await screen.findByText('Your company manages earnings and payouts.')).toBeTruthy()
    expect(sent('GET', '/provider/earnings')).toHaveLength(0)
  })

  it('adds the first payout account with If-None-Match after confirming', async () => {
    let saved = false
    const pending = { payoutAccountPublicId: 'pa1', method: 'BankTransfer', accountHolderName: 'Hari Thapa', bankOrWalletName: 'Sample Bank',
      branchName: null, accountNumberMasked: '••••••7890', status: 'PendingReview', holderNameMismatch: false }
    fakeApi({
      'GET /auth/me': { body: me('IndividualWorker') },
      'GET /provider/payout-account': () => (saved ? { body: { active: null, pending, lastRejected: null }, headers: { ETag: '"e1"' } }
        : { status: 404, body: { code: 'PAYOUT_ACCOUNT_MISSING' } }),
      'PUT /provider/payout-account': () => { saved = true; return { body: { pending, message: 'Saved. We will check it.', warning: null } } },
      'GET /provider/earnings/summary': { body: summary },
      'GET /provider/payouts': { body: { items: [], totalCount: 0 } },
    })
    await renderRouter(routes, { initialUrl: '/work/payouts', wrapper })

    expect(await screen.findByText('Add a payout account to receive weekly payouts.')).toBeTruthy()
    await fireEvent.press(screen.getByTestId('edit-account'))
    await fireEvent.changeText(screen.getByTestId('holder'), 'Hari Thapa')
    await fireEvent.changeText(screen.getByTestId('bank'), 'Sample Bank')
    await fireEvent.changeText(screen.getByTestId('account-number'), '12345')
    await fireEvent.press(screen.getByTestId('save-account'))
    expect(screen.getByText('Enter 6 to 20 digits.')).toBeTruthy()
    await fireEvent.changeText(screen.getByTestId('account-number'), '01234567890')
    await fireEvent.press(screen.getByTestId('save-account'))
    await fireEvent.press(screen.getByTestId('confirm-yes'))

    expect(await screen.findByText('Saved. We will check it.')).toBeTruthy()
    expect(await screen.findByText('••••••7890')).toBeTruthy()
    const [call] = sent('PUT', '/provider/payout-account')
    expect(call.headers['If-None-Match']).toBe('*')
    expect(call.body).toEqual({ method: 'BankTransfer', accountHolderName: 'Hari Thapa', bankOrWalletName: 'Sample Bank', branchName: '', accountNumber: '01234567890' })
  })
})
