import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'
import { openCheckout } from './checkout'

// The payment company's page is a real browser navigation; the tests only check what would be opened.
vi.mock('./checkout', () => ({ openCheckout: vi.fn() }))

afterEach(() => {
  vi.unstubAllGlobals()
  vi.clearAllMocks()
})

const booking = (overrides: Record<string, unknown> = {}) => ({
  publicId: 'b1', bookingNumber: 'WM-100', bookingType: 'FixedPrice', status: 'Completed', allowedActions: [],
  service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-15T04:15:00Z',
  slotEndUtc: '2026-12-15T05:15:00Z', address: { label: 'Home', text: 'Near the temple', wardId: 11 },
  description: null, photos: [], provider: { publicId: 'p1', displayName: 'Sita S.', type: 'Individual', photoUrl: null },
  member: null, contact: { providerPhone: null, memberPhone: null, companyPhone: null }, paymentMethod: 'Online',
  priceSummary: { baseAmount: 600, currentTotal: 600, visitFee: null }, responseDueAtUtc: null, assignDueAtUtc: null,
  cancellation: null, completedAtUtc: '2026-12-15T06:00:00Z', reviewDueAtUtc: null, reviewed: false, ...overrides,
})

const item = (overrides: Record<string, unknown> = {}) => ({
  paymentPublicId: 'pay1', purpose: 'BookingPayment', method: 'Online', onlineProvider: 'TestGateway', status: 'Pending',
  amountDue: 600, lines: [{ label: 'Tap repair', amount: 600 }], cashRecordedAmount: null, customerConfirmedAmount: null,
  attemptCount: 0, lastAttempt: null, paidAtUtc: null, receiptAvailable: false,
  allowedActions: ['payOnline', 'switchToCash'], ...overrides,
})

const payment = (items: unknown[], overrides: Record<string, unknown> = {}) => ({
  bookingPublicId: 'b1', bookingNumber: 'WM-100', bookingStatus: 'Completed', paymentMethod: 'Online',
  paymentActionsPaused: false, items, ...overrides,
})

const receipt = {
  receiptNumber: 'RC-10001', paymentPublicId: 'pay1', purpose: 'BookingPayment', documentType: 'Receipt', bookingNumber: 'WM-100',
  issuedAtUtc: '2026-12-15T06:10:00Z', customerName: 'Sita Sharma',
  provider: { displayName: 'Sita S.', type: 'Individual', companyRegistrationNo: null, panVatNo: null },
  service: 'Tap repair', area: 'Sample Metro-4', lines: [{ label: 'Tap repair', amount: 600 }], total: 600,
  payment: { method: 'Online', onlineProvider: 'TestGateway', status: 'Paid', paidAtUtc: '2026-12-15T06:10:00Z', transactionReference: 'TGT-ABC' },
  refunds: [], taxNote: 'This is a receipt, not a tax invoice.',
}

const base = { 'GET /auth/me': { body: me() }, 'GET /bookings/b1': { body: booking() } }

describe('paying online (C-19)', () => {
  it('starts the payment company page with a return address back to this booking', async () => {
    const api = fakeApi({
      ...base,
      'GET /bookings/b1/payment': { body: payment([item()]) },
      'POST /payments/initiate': {
        body: { paymentPublicId: 'pay1', attemptId: 'at1', amount: 600, onlineProvider: 'TestGateway', expiresAtUtc: '2026-12-15T07:00:00Z',
          launch: { httpMethod: 'GET', url: 'http://localhost:5080/api/v1/test-gateway/checkout/TG-1', formFields: {} } },
      },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/pay', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Payment' })).toBeInTheDocument()
    expect(screen.getAllByText('Rs. 600').length).toBeGreaterThan(0)
    await user.click(screen.getByRole('button', { name: 'Pay Rs. 600 online' }))

    await waitFor(() => expect(openCheckout).toHaveBeenCalledWith(expect.objectContaining({ httpMethod: 'GET' })))
    const [call] = api.find('POST', '/payments/initiate')
    expect(call.body).toEqual({ bookingId: 'b1', purpose: 'BookingPayment', returnUrl: `${window.location.origin}/bookings/b1/pay?paymentId=pay1` })
    expect(call.headers['Idempotency-Key']).toBeTruthy()
  })

  it('back from the company, the server check decides: verified shows the receipt', async () => {
    const api = fakeApi({
      ...base,
      'GET /bookings/b1/payment': { body: payment([item()]) },
      'POST /payments/pay1/verify': { body: { paymentPublicId: 'pay1', status: 'Paid', verification: 'Verified', paidAtUtc: '2026-12-15T06:10:00Z', receiptAvailable: true } },
      'GET /bookings/b1/receipt': { body: receipt },
    })
    renderApp('/bookings/b1/pay?paymentId=pay1&attemptId=at1&checkoutId=TG-1&status=success', { signedIn: true })

    expect(await screen.findByText('Payment received. Thank you!')).toBeInTheDocument()
    expect(screen.getByText('RC-10001')).toBeInTheDocument()
    expect(screen.getByText('TGT-ABC')).toBeInTheDocument()
    expect(screen.getByText('This is a receipt, not a tax invoice.')).toBeInTheDocument()
    const verify = api.find('POST', '/payments/pay1/verify')
    expect(verify).toHaveLength(1)
    expect(verify[0].body).toEqual({ attemptId: 'at1', providerReturn: { checkoutId: 'TG-1', status: 'success' } })
  })

  it('a "success" the server could not confirm offers try again or cash instead', async () => {
    let method = 'Online'
    const api = fakeApi({
      ...base,
      'GET /bookings/b1/payment': () => ({ body: payment([item(method === 'Cash'
        ? { method: 'Cash', allowedActions: ['switchToOnline'] }
        : { lastAttempt: { status: 'Failed', atUtc: '2026-12-15T06:05:00Z', reference: null } })]) }),
      'POST /payments/pay1/verify': { body: { paymentPublicId: 'pay1', status: 'Pending', verification: 'Failed', paidAtUtc: null, receiptAvailable: false } },
      'PUT /bookings/b1/payment-method': (call) => { method = (call.body as { method: string }).method; return { body: payment([]) } },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/pay?paymentId=pay1&attemptId=at1&status=success', { signedIn: true })

    expect(await screen.findByText('Payment not confirmed. You can try again or pay in cash instead.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Pay in cash instead' }))

    expect(api.find('PUT', '/bookings/b1/payment-method')[0].body).toEqual({ method: 'Cash' })
    expect(await screen.findByText('Waiting for Sita S. to record the payment.')).toBeInTheDocument()
  })

  it('"still checking" lets the customer check again', async () => {
    let checks = 0
    fakeApi({
      ...base,
      'GET /bookings/b1/payment': { body: payment([item()]) },
      'POST /payments/pay1/verify': () => {
        checks++
        return { body: { paymentPublicId: 'pay1', status: 'Pending', verification: 'StillPending', paidAtUtc: null, receiptAvailable: false } }
      },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/pay?paymentId=pay1&attemptId=at1', { signedIn: true })

    expect(await screen.findByText(/Still checking/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Check again' }))
    await waitFor(() => expect(checks).toBe(2))
  })

  it('payment actions pause while a reported problem is open', async () => {
    fakeApi({
      ...base,
      'GET /bookings/b1/payment': { body: payment([item()], { paymentActionsPaused: true }) },
    })
    renderApp('/bookings/b1/pay', { signedIn: true })
    expect(await screen.findByText('Payment actions are paused while your reported problem is reviewed.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /online/ })).not.toBeInTheDocument()
  })
})

describe('paying cash (C-19, C-18)', () => {
  it('confirms the amount the provider recorded, or a different one', async () => {
    const api = fakeApi({
      ...base, 'GET /bookings/b1': { body: booking({ paymentMethod: 'Cash' }) },
      'GET /bookings/b1/payment': { body: payment([item({ method: 'Cash', cashRecordedAmount: 600, allowedActions: ['confirmCash'] })]) },
      'POST /bookings/b1/cash/confirm': { body: { paymentPublicId: 'pay1', status: 'CashMismatch', cashRecordedAmount: 600, customerConfirmedAmount: 550, message: null } },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/pay', { signedIn: true })

    expect(await screen.findByText('Sita S. recorded Rs. 600 received. Is this right?')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'No, I paid a different amount' }))
    await user.click(screen.getByRole('button', { name: 'Confirm amount' }))
    expect(screen.getByText('Enter an amount in rupees, like 1500.')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Amount you paid'), '५५०')
    await user.click(screen.getByRole('button', { name: 'Confirm amount' }))
    expect(screen.getByText('Confirm you paid Rs. 550 in cash?')).toBeInTheDocument()
    await user.click(screen.getAllByRole('button', { name: 'Confirm amount' }).at(-1)!)

    await waitFor(() => expect(api.find('POST', '/bookings/b1/cash/confirm')).toHaveLength(1))
    expect(api.find('POST', '/bookings/b1/cash/confirm')[0].body).toEqual({ purpose: 'BookingPayment', amount: 550 })
  })

  it('confirming the work also confirms the recorded cash amount', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1': { body: booking({ status: 'WorkSubmitted', paymentMethod: 'Cash', allowedActions: ['confirm-completion'], completedAtUtc: null }) },
      'GET /bookings/b1/payment': { body: payment([item({ method: 'Cash', cashRecordedAmount: 600, allowedActions: [] })], { bookingStatus: 'WorkSubmitted' }) },
      'GET /bookings/b1/otp/completion': { body: { purpose: 'completion', code: '123456', state: 'Active', expiresAtUtc: null, attemptsLeft: 5 } },
      'POST /bookings/b1/confirm-completion': { body: { publicId: 'b1', bookingNumber: 'WM-100', status: 'Completed', allowedActions: [] } },
      'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
      'GET /bookings/b1/quotes': { body: { items: [], pendingCount: 0, currentTotal: null } },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/check', { signedIn: true })

    expect(await screen.findByRole('radio', { name: 'Yes, I paid Rs. 600' })).toBeChecked()
    await user.click(screen.getByRole('button', { name: 'Confirm work is complete' }))
    expect(screen.getByText('Confirm the work is complete and that you paid Rs. 600 in cash?')).toBeInTheDocument()
    await user.click(screen.getAllByRole('button', { name: 'Confirm work is complete' }).at(-1)!)

    await waitFor(() => expect(api.find('POST', '/bookings/b1/confirm-completion')).toHaveLength(1))
    expect(api.find('POST', '/bookings/b1/confirm-completion')[0].body).toEqual({ cashAmountConfirmed: 600 })
  })
})

describe('receipt (C-20)', () => {
  it('says when the receipt is not ready yet', async () => {
    fakeApi({ 'GET /auth/me': { body: me() }, 'GET /bookings/b1/receipt': { status: 404, body: { code: 'NOT_FOUND' } } })
    renderApp('/bookings/b1/receipt', { signedIn: true })
    expect(await screen.findByText('Your receipt will be ready after the payment is recorded.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Go to payment' })).toHaveAttribute('href', '/bookings/b1/pay')
  })
})
