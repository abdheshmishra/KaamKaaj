import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { fakeApi, me } from '../test/fakeApi'
import { fakeHub } from '../test/fakeHub'
import { renderApp } from '../test/renderApp'

afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

const item = (overrides: Record<string, unknown> = {}) => ({
  notificationId: 'n1', type: 'booking.accepted', side: 'Customer', title: 'Booking accepted',
  body: 'Sita accepted your Tap repair booking.', bookingId: 'b1', caseId: null, deepLink: '/bookings/b1',
  createdAtUtc: new Date(Date.now() - 5 * 60_000).toISOString(), readAtUtc: null, ...overrides,
})
const page = (items: unknown[], unreadCount: number, nextCursor: string | null = null) => ({ items, nextCursor, unreadCount })

describe('notifications (step 8.3)', () => {
  it('the bell shows the unread count and a live notification updates it', async () => {
    let unread = 2
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /notifications': () => ({ body: page([item()], unread) }),
    })
    renderApp('/', { signedIn: true })

    expect(await screen.findByRole('link', { name: 'Notifications, 2 unread' })).toHaveAttribute('href', '/notifications')
    await waitFor(() => expect(fakeHub.connected).toBe(true))
    unread = 3
    fakeHub.emit('NotificationCreated', { notificationId: 'n9', type: 'booking.accepted', bookingId: 'b1', caseId: null })
    expect(await screen.findByRole('link', { name: 'Notifications, 3 unread' })).toBeInTheDocument()
  })

  it('signed out: no bell and no live connection', async () => {
    fakeApi({})
    renderApp('/')
    expect(await screen.findByRole('heading', { level: 1 })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Notifications/ })).not.toBeInTheDocument()
    expect(fakeHub.starts).toBe(0)
  })

  it('lists notifications; opening one marks it read and goes to its page', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /notifications': { body: page([item(), item({ notificationId: 'n0', title: 'Job done', body: 'The job is done.', readAtUtc: '2026-12-01T00:00:00Z', createdAtUtc: '2026-12-01T00:00:00Z' })], 1) },
      'POST /notifications/n1/read': { status: 204 },
      'GET /bookings/b1': { status: 404, body: { code: 'NOT_FOUND' } },
    })
    const user = userEvent.setup()
    const router = renderApp('/notifications', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Notifications' })).toBeInTheDocument()
    expect(screen.getByText('Sita accepted your Tap repair booking.')).toBeInTheDocument()
    expect(screen.getByText('5 min ago')).toBeInTheDocument()
    expect(screen.getAllByText('Unread')).toHaveLength(1)
    expect(api.find('GET', '/notifications').some((c) => c.path.includes('side=customer'))).toBe(true)
    await user.click(screen.getByRole('button', { name: /Booking accepted/ }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b1'))
    expect(api.find('POST', '/notifications/n1/read')).toHaveLength(1)
  })

  it('"mark all as read" stops at the newest one shown, and pages load 20 at a time', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me({ roles: [{ role: 'IndividualWorker' }], activeRole: 'IndividualWorker' }) },
      'GET /notifications?side=provider&limit=20': { body: page([item({ notificationId: 'n5', side: 'Provider', title: 'New booking request', deepLink: '/work/jobs/b1' })], 1, 'cur2') },
      'GET /notifications?side=provider&limit=20&cursor=cur2': { body: page([item({ notificationId: 'n4', side: 'Provider', title: 'Old request', readAtUtc: '2026-12-01T00:00:00Z' })], 1) },
      'GET /notifications': { body: page([], 1) },
      'POST /notifications/read-all': { body: { markedCount: 1 } },
    })
    const user = userEvent.setup()
    renderApp('/work/notifications', { signedIn: true })

    expect(await screen.findByText('New booking request')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Show older' }))
    expect(await screen.findByText('Old request')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Mark all as read' }))
    await waitFor(() => expect(api.find('POST', '/notifications/read-all')).toHaveLength(1))
    const call = api.find('POST', '/notifications/read-all')[0]
    expect(call.path).toContain('side=provider')
    expect(call.body).toEqual({ upToNotificationId: 'n5' })
  })

  it('empty list', async () => {
    fakeApi({ 'GET /auth/me': { body: me() }, 'GET /notifications': { body: page([], 0) } })
    renderApp('/notifications', { signedIn: true })
    expect(await screen.findByText('No notifications yet.')).toBeInTheDocument()
  })

  it('settings: booking updates are always on; the language is saved on the profile', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /notifications': { body: page([], 0) },
      'GET /me/profile': { body: { userId: 'u1', fullName: 'Sita Sharma', email: null, phone: '+9779841234567', preferredLanguage: 'en', status: 'Active' }, headers: { ETag: '"p1"' } },
      'PUT /me/profile': { body: { userId: 'u1', fullName: 'Sita Sharma', email: null, phone: '+9779841234567', preferredLanguage: 'ne', status: 'Active' } },
    })
    const user = userEvent.setup()
    renderApp('/account/notifications', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Notifications & language' })).toBeInTheDocument()
    expect(screen.getByText('Always on — needed for your bookings.')).toBeInTheDocument()
    expect(screen.getByText('Arrival and completion codes')).toBeInTheDocument()
    expect(screen.queryByRole('switch')).not.toBeInTheDocument()
    await user.click(screen.getByText('नेपाली', { selector: 'label' }))
    await waitFor(() => expect(api.find('PUT', '/me/profile')).toHaveLength(1))
    const save = api.find('PUT', '/me/profile')[0]
    expect(save.body).toEqual({ fullName: 'Sita Sharma', email: null, preferredLanguage: 'ne' })
    expect(save.headers['If-Match']).toBe('"p1"')
    expect(await screen.findByRole('heading', { name: 'सूचना र भाषा' })).toBeInTheDocument()
  })

  it('a booking page follows its booking live and reloads when it changes', async () => {
    let status = 'Requested'
    const detail = () => ({
      publicId: 'b1', bookingNumber: 'BK-1001', bookingType: 'FixedPrice', status, allowedActions: [],
      service: { publicId: 's1', name: 'Tap repair' }, quantity: null, slotStartUtc: '2026-12-15T04:15:00Z',
      slotEndUtc: '2026-12-15T05:15:00Z', address: { label: 'Home', text: 'Near the temple, Sample Metro-4', wardId: 11 },
      description: 'Kitchen tap drips', photos: [], provider: { publicId: 'p1', displayName: 'Sita S.', type: 'Individual', photoUrl: null },
      member: null, contact: { providerPhone: null, memberPhone: null, companyPhone: null }, paymentMethod: 'Cash',
      priceSummary: { baseAmount: 500, currentTotal: 500, visitFee: 200 }, responseDueAtUtc: '2099-12-15T03:30:00Z',
      assignDueAtUtc: null, cancellation: null, completedAtUtc: null,
    })
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /notifications': { body: page([], 0) },
      'GET /bookings/b1': () => ({ body: detail() }),
      'GET /bookings/b1/timeline': { body: { items: [], nextCursor: null } },
    })
    renderApp('/bookings/b1', { signedIn: true })

    expect(await screen.findAllByText('Waiting for provider')).not.toHaveLength(0)
    await waitFor(() => expect(fakeHub.invoked).toContainEqual({ method: 'JoinBooking', args: ['b1'] }))
    status = 'Accepted'
    fakeHub.emit('BookingStatusChanged', { bookingId: 'b1', status: 'Accepted', previousStatus: 'Requested', action: 'accept' })
    expect(await screen.findAllByText('Confirmed')).not.toHaveLength(0)
  })
})
