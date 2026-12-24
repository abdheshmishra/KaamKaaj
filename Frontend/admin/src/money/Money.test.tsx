import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'
import { endedPayoutWeeks } from './labels'

const refundId = 'rf000000-0000-0000-0000-000000000001'
const paymentId = 'pa000000-0000-0000-0000-000000000001'
const runId = 'ru000000-0000-0000-0000-000000000001'
const lineId = 'li000000-0000-0000-0000-000000000001'

describe('payout weeks', () => {
  it('lists Friday-to-Thursday weeks that have ended, newest first', () => {
    // 2026-12-24 is a Thursday, so the week ending today has not ended yet.
    const weeks = endedPayoutWeeks('2026-12-24', 2)
    expect(weeks).toEqual([{ start: '2026-12-11', end: '2026-12-17' }, { start: '2026-12-04', end: '2026-12-10' }])
    expect(endedPayoutWeeks('2026-12-25', 1)[0]).toEqual({ start: '2026-12-18', end: '2026-12-24' })
  })
})

describe('refunds (AD-11)', () => {
  it('approves an online refund with a reason and the version from the response header', async () => {
    const refund = { refundPublicId: refundId, bookingNumber: 'BK-1001', amount: 1500, method: 'ProviderReversal', status: 'Requested', faultParty: 'Platform', recoverFromProvider: false, commissionReversed: 150, requestedAtUtc: '2026-12-22T04:00:00Z' }
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['payments.view', 'refunds.approve'] }) },
      'GET /admin/refunds': { body: { items: [refund], page: 1, pageSize: 20, totalCount: 1 } },
      [`GET /admin/refunds/${refundId}`]: { headers: { ETag: '"rf-v1"' }, body: { refund, payment: { paymentPublicId: paymentId, purpose: 'BookingPayment', amount: 1500, method: 'Online', status: 'Paid' }, transactions: [], ledger: [], recoveredSoFar: 0, remaining: 0 } },
      [`POST /admin/refunds/${refundId}/approve`]: { body: { status: 'Processed' } },
    })
    renderApp('/money/payments?tab=refunds')
    const user = userEvent.setup()
    await user.click(await screen.findByText('BK-1001'))
    expect(api.find('GET', '/admin/refunds')[0].path).toContain('status=Requested')
    await user.click(await screen.findByRole('button', { name: 'Approve refund' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Details'), 'Customer was charged twice by mistake.')
    await user.click(within(dialog).getByRole('button', { name: 'Approve refund' }))
    expect(await screen.findByText('Refund sent')).toBeInTheDocument()
    const call = api.find('POST', `/admin/refunds/${refundId}/approve`)[0]
    expect(call.headers['If-Match']).toBe('"rf-v1"')
    expect(call.headers['Idempotency-Key']).toBeTruthy()
    expect(call.body).toEqual({ reason: { code: null, text: 'Customer was charged twice by mistake.' } })
  })

  it('shows no decision buttons without the refund approval permission', async () => {
    const refund = { refundPublicId: refundId, bookingNumber: 'BK-1001', amount: 1500, method: 'ManualTransfer', status: 'Requested', faultParty: 'Provider', recoverFromProvider: true, commissionReversed: 0, requestedAtUtc: '2026-12-22T04:00:00Z' }
    fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['payments.view'] }) },
      [`GET /admin/refunds/${refundId}`]: { headers: { ETag: '"rf-v1"' }, body: { refund, payment: { paymentPublicId: paymentId, purpose: 'BookingPayment', amount: 1500, method: 'Cash', status: 'Paid' }, transactions: [], ledger: [], recoveredSoFar: 0, remaining: 1500 } },
    })
    renderApp(`/money/refunds/${refundId}`)
    expect(await screen.findByRole('button', { name: 'Record manual refund' })).toBeDisabled()
    expect(screen.getByText('Approving refunds needs the refund approval permission.')).toBeInTheDocument()
  })
})

describe('reconciliation (AD-17)', () => {
  it('settles a cash difference by accepting the amount, sending the item version', async () => {
    const item = { exceptionPublicId: 'ex1', type: 'CashMismatch', status: 'Open', runDate: '2026-12-23', paymentPublicId: paymentId, bookingNumber: 'BK-1002', platformAmount: 2000, providerAmount: 1800, difference: -200, ageMinutes: 60, etag: '"ex-v1"' }
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['payments.view', 'payments.reconcile'] }) },
      'GET /admin/payments/reconciliation': { body: { items: [item], page: 1, pageSize: 20, totalCount: 1, run: null } },
      'POST /admin/payments/reconciliation/ex1/resolve': { body: { status: 'Resolved' } },
    })
    renderApp('/money/payments?tab=differences')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Resolve' }))
    const dialog = screen.getByRole('dialog')
    expect(within(dialog).getByLabelText(/Accept a cash amount/)).toBeChecked()
    await user.clear(within(dialog).getByLabelText(/Cash amount accepted/))
    await user.type(within(dialog).getByLabelText(/Cash amount accepted/), '1850')
    await user.type(within(dialog).getByLabelText('What you checked'), 'Customer confirmed by phone they paid 1850.')
    await user.click(within(dialog).getByRole('button', { name: 'Resolve' }))
    expect(await screen.findByText('Difference resolved')).toBeInTheDocument()
    const call = api.find('POST', '/admin/payments/reconciliation/ex1/resolve')[0]
    expect(call.headers['If-Match']).toBe('"ex-v1"')
    expect(call.body).toMatchObject({ resolution: 'AcceptCashAmount', acceptedCashAmount: 1850 })
  })
})

describe('payout runs (AD-19)', () => {
  const line = { payoutPublicId: lineId, provider: { displayName: 'Hari Plumbing', type: 'Individual' }, grossPayable: 5000, cashCommissionDeducted: 300, refundRecoveryDeducted: 0, amount: 4700, status: 'Pending', account: { accountNumberMasked: '••••4321', holderNameMismatch: false }, etag: '"li-v1"' }
  const run = (status: string, lineStatus = 'Pending') => ({ runPublicId: runId, periodStart: '2026-12-11', periodEnd: '2026-12-17', payoutDate: '2026-12-18', status, totalAmount: 4700, lines: [{ ...line, status: lineStatus }] })

  it('approves a draft run confirming the total shown', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['payments.view', 'payouts.manage'] }) },
      [`GET /admin/payouts/runs/${runId}`]: { headers: { ETag: '"run-v1"' }, body: run('Draft') },
      [`POST /admin/payouts/runs/${runId}/approve`]: { body: { status: 'Approved' } },
    })
    renderApp(`/money/payouts/runs/${runId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Approve run' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Details'), 'Checked every line against the ledger.')
    await user.click(within(dialog).getByRole('button', { name: 'Approve payout' }))
    expect(await screen.findByText('Payout approved')).toBeInTheDocument()
    const call = api.find('POST', `/admin/payouts/runs/${runId}/approve`)[0]
    expect(call.body).toMatchObject({ confirmTotal: 4700 })
    expect(call.headers['If-Match']).toBe('"run-v1"')
  })

  it('cancels a draft run with a reason so the week can be prepared again', async () => {
    let cancelled = false
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['payments.view', 'payouts.manage'] }) },
      [`GET /admin/payouts/runs/${runId}`]: () => ({ headers: { ETag: '"run-v1"' }, body: cancelled ? { ...run('Cancelled'), lines: [] } : run('Draft') }),
      [`POST /admin/payouts/runs/${runId}/cancel`]: () => { cancelled = true; return { body: { status: 'Cancelled' } } },
    })
    renderApp(`/money/payouts/runs/${runId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Cancel run' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Details'), 'Amounts changed after a late refund.')
    await user.click(within(dialog).getByRole('button', { name: 'Cancel run' }))
    expect(await screen.findByText('Payout run cancelled')).toBeInTheDocument()
    expect(await screen.findByText(/This draft was cancelled/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Approve run' })).not.toBeInTheDocument()
    const call = api.find('POST', `/admin/payouts/runs/${runId}/cancel`)[0]
    expect(call.headers['If-Match']).toBe('"run-v1"')
    expect(call.body).toMatchObject({ reason: { text: 'Amounts changed after a late refund.' } })
  })

  it('records a transfer for a pending line with its own version', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['payments.view', 'payouts.manage'] }) },
      [`GET /admin/payouts/runs/${runId}`]: { headers: { ETag: '"run-v2"' }, body: run('Approved') },
      [`POST /admin/payouts/runs/${runId}/lines/${lineId}/record-transfer`]: { body: { status: 'Paid' } },
    })
    renderApp(`/money/payouts/runs/${runId}`)
    const user = userEvent.setup()
    expect(await screen.findByRole('button', { name: 'Close run' })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: 'Record transfer' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByLabelText('Transfer reference'), 'NIBL-778812')
    await user.click(within(dialog).getByRole('button', { name: 'Record transfer' }))
    expect(await screen.findByText('Transfer recorded')).toBeInTheDocument()
    const call = api.find('POST', `/admin/payouts/runs/${runId}/lines/${lineId}/record-transfer`)[0]
    expect(call.headers['If-Match']).toBe('"li-v1"')
    expect(call.body).toMatchObject({ transferReference: 'NIBL-778812' })
  })

  it('opens from the dashboard card with only the providers the next payout would pay', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['payments.view'] }) },
      'GET /admin/payouts/balances': { body: { items: [], page: 1, pageSize: 20, totalCount: 0 } },
    })
    renderApp('/money/payouts?tab=balances&payable=true')
    expect(await screen.findByText('No provider is due a payout.')).toBeInTheDocument()
    expect(screen.getByLabelText('Only providers the next payout would pay')).toBeChecked()
    expect(api.find('GET', '/admin/payouts/balances')[0].path).toContain('payable=true')
  })

  it('hides payout account review from staff who only view payments', async () => {
    fakeApi({
      'GET /auth/me': { body: staffMe({ permissions: ['payments.view'] }) },
      'GET /admin/payouts/runs': { body: { items: [], page: 1, pageSize: 20, totalCount: 0 } },
    })
    renderApp('/money/payouts')
    expect(await screen.findByText('No payout runs yet')).toBeInTheDocument()
    expect(screen.queryByRole('tab', { name: 'Payout accounts' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Prepare a payout' })).not.toBeInTheDocument()
  })
})
