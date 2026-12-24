import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const me = staffMe({ permissions: ['bookings.view', 'bookings.cancel'] })
const bookingId = 'b1000000-0000-0000-0000-000000000001'
const item = {
  bookingPublicId: bookingId, bookingNumber: 'BK-1001', bookingType: 'FixedPrice', service: 'Tap repair', customerName: 'Sita S.',
  providerName: 'Hari Plumbing', memberName: null, slotStartUtc: '2026-12-25T04:00:00Z', createdAtUtc: '2026-12-24T04:00:00Z',
  status: 'WorkerEnRoute', total: 1200, paymentMethod: 'Cash', paymentStatus: 'Pending', hasOpenCase: false,
}
const detail = {
  bookingPublicId: bookingId, bookingNumber: 'BK-1001', bookingType: 'FixedPrice', status: 'WorkerEnRoute', service: 'Tap repair',
  createdAtUtc: item.createdAtUtc, slotStartUtc: item.slotStartUtc, slotEndUtc: null, description: null,
  parties: { customer: { userPublicId: 'u1', name: 'Sita S.', phoneMasked: '98XX', area: 'Ward 3', addressText: 'Kupondole' }, provider: { providerPublicId: 'p1', displayName: 'Hari Plumbing', type: 'Individual', status: 'Approved' }, assignments: [] },
  timeline: [{ from: 'Accepted', to: 'WorkerEnRoute', action: 'en-route', actorRole: 'Provider', atUtc: '2026-12-25T03:30:00Z' }],
  quotes: [], price: { quantity: 1, unitPrice: 1000, visitFee: 200, estimatedTotal: 1200, finalAmount: null, commissionPercent: 10 },
  payments: [], cancellation: null, related: { cases: [], followUpBookings: [], reviews: [], fraudFlags: [] }, photos: [],
  allowedActions: ['cancel'], etag: '"b-v1"',
}

describe('bookings (AD-08)', () => {
  it('keeps dashboard filters from the address and switches groups with tabs', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me },
      'GET /admin/bookings': { body: { items: [item], page: 1, pageSize: 20, totalCount: 1 } },
    })
    const router = renderApp('/bookings?unassignedWithinHours=2')
    expect(await screen.findByText('BK-1001')).toBeInTheDocument()
    expect(api.find('GET', '/admin/bookings')[0].path).toContain('unassignedWithinHours=2')
    expect(screen.getByText(/starting within 2 hours/)).toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('tab', { name: 'Active' }))
    await waitFor(() => expect(router.state.location.search).toBe('?active=true'))
  })

  it('asks whether the customer caused it once the worker has set off, and cancels with a reason', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me },
      [`GET /admin/bookings/${bookingId}`]: { body: detail },
      'GET /staff/reason-lists/admin-cancel': { body: { listCode: 'admin-cancel', items: [{ code: 'customer-not-reachable', labelEn: 'Customer not reachable' }] } },
      [`POST /admin/bookings/${bookingId}/cancel`]: { body: { status: 'Cancelled', cancellationFee: 200, feePayable: true } },
    })
    renderApp(`/bookings/${bookingId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Cancel booking' }))
    await user.selectOptions(await screen.findByLabelText('Reason'), 'customer-not-reachable')
    await user.type(screen.getByLabelText('Details'), 'Customer did not answer three calls.')
    const confirm = screen.getAllByRole('button', { name: 'Cancel booking' }).at(-1)!
    expect(confirm).toBeDisabled()
    await user.click(screen.getByLabelText(/Yes — the cancellation fee applies/))
    await user.click(confirm)
    expect(await screen.findByText('BK-1001 cancelled · cancellation fee Rs. 200')).toBeInTheDocument()
    expect(api.find('POST', `/admin/bookings/${bookingId}/cancel`)[0].body).toEqual({
      reason: { code: 'customer-not-reachable', text: 'Customer did not answer three calls.' }, customerCaused: true,
    })
  })
})
