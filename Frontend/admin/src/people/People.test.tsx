import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { fakeApi, staffMe } from '../test/fakeApi'
import { renderApp } from '../test/renderApp'

const me = staffMe({ permissions: ['users.view', 'users.restrict'] })
const userId = 'u1000000-0000-0000-0000-000000000001'
const userItem = {
  userPublicId: userId, name: 'Sita Sharma', roles: ['Customer'], phoneMasked: '98XX-XXX-201', status: 'Active',
  kycStatus: null, joinedAtUtc: '2026-11-01T04:00:00Z', lastActiveAtUtc: '2026-12-23T04:00:00Z',
}
const userDetail = {
  ...userItem, preferredLanguage: 'en', restriction: null, provider: [], bookingsSummary: { asCustomer: 4, active: 1 },
  cases: [], payments: { unpaidCancellationFees: 0, unpaidCancellationFeeCount: 0 }, flags: null, restrictionHistory: [],
  allowedActions: ['restrict', 'suspend', 'revealPhone'], etag: '"u-v1"',
}
const restrictionReasons = {
  listCode: 'restriction',
  items: [{ code: 'safety-concern', labelEn: 'Safety concern', requiresText: true }, { code: 'policy-breach', labelEn: 'Breach of platform rules', requiresText: true }],
}

describe('users (AD-07)', () => {
  it('filters by role tab in the address and sends the name search only in the body', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me },
      'POST /admin/users/search': { body: { items: [userItem], page: 1, pageSize: 20, totalCount: 1 } },
    })
    const router = renderApp('/people/users')
    expect(await screen.findByText('Sita Sharma')).toBeInTheDocument()
    const user = userEvent.setup()
    await user.click(screen.getByRole('tab', { name: 'Customers' }))
    await waitFor(() => expect(router.state.location.search).toBe('?role=Customer'))
    await waitFor(() => expect(api.find('POST', '/admin/users/search').at(-1)!.body).toMatchObject({ filters: { role: ['Customer'] } }))
    await user.type(screen.getByRole('searchbox', { name: 'Search users' }), 'Sita')
    await user.click(screen.getByRole('button', { name: 'Search' }))
    await waitFor(() => expect(api.find('POST', '/admin/users/search').at(-1)!.body).toMatchObject({ q: 'Sita' }))
    expect(router.state.location.search).not.toContain('Sita')
  })

  it('suspends with a reason from the server list, the version read and one key, and cancels bookings when asked', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me },
      [`GET /admin/users/${userId}`]: { body: userDetail },
      'GET /staff/reason-lists/restriction': { body: restrictionReasons },
      [`POST /admin/users/${userId}/suspend`]: { body: { status: 'Suspended', cancelledBookings: [{}], continuingBookings: 0, etag: '"u-v2"' } },
    })
    renderApp(`/people/users/${userId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Suspend account' }))
    expect(screen.getByText(/They have/)).toHaveTextContent('They have 1 active booking.')
    await user.selectOptions(await screen.findByLabelText('Reason'), 'safety-concern')
    await user.type(screen.getByLabelText('Details'), 'Customer reported threats during the visit.')
    await user.click(screen.getByLabelText(/Cancel their active bookings/))
    await user.click(screen.getAllByRole('button', { name: 'Suspend account' }).at(-1)!)
    expect(await screen.findByText('Sita Sharma is suspended · 1 booking cancelled')).toBeInTheDocument()
    const call = api.find('POST', `/admin/users/${userId}/suspend`)[0]
    expect(call.body).toEqual({ reason: { code: 'safety-concern', text: 'Customer reported threats during the visit.' }, tellUser: true, cancelActiveBookings: true })
    expect(call.headers['If-Match']).toBe('"u-v1"')
    expect(call.headers['Idempotency-Key']).toBeTruthy()
  })

  it('shows the full phone number only after a reason is given', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me },
      [`GET /admin/users/${userId}`]: { body: userDetail },
      [`POST /admin/users/${userId}/reveal-phone`]: { body: { phoneNumber: '+9779812345201' } },
    })
    renderApp(`/people/users/${userId}`)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Show full phone number' }))
    await user.type(screen.getByLabelText('Details'), 'Need to call about a dispute.')
    await user.click(screen.getByRole('button', { name: 'Show number' }))
    expect(await screen.findByText('+9779812345201')).toBeInTheDocument()
    expect(api.find('POST', `/admin/users/${userId}/reveal-phone`)[0].body).toEqual({ reason: { code: null, text: 'Need to call about a dispute.' } })
  })
})
