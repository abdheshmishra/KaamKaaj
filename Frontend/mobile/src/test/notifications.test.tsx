import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import { router } from 'expo-router'
import type { ReactNode } from 'react'
import { AppState } from 'react-native'
import { session } from '../api/session'
import CustomerHome from '../app/(customer)/index'
import NotificationsScreen from '../app/notifications'
import { LanguageSwitch } from '../components/LanguageSwitch'
import { i18n } from '../i18n'
import { hrefFromWebPath } from '../lib/links'
import { openLive, watchBooking } from '../realtime/live'
import { fakeHub } from './fakeHub'

// Step 8.4: live updates in the apps, the bell and the notifications list, with a fake API and a fake hub.
type Reply = { status?: number; body?: unknown; etag?: string }
type Call = { method: string; path: string; body: unknown; headers: Record<string, string> }

const response = (status: number, body: unknown, etag?: string) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: (h: string) => (h === 'ETag' ? etag ?? null : null) } }) as unknown as Response

let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}
let calls: Call[] = []
function fakeApi(table: Record<string, Reply | (() => Reply)>) {
  const fetchMock = jest.fn(async (url: string, init?: RequestInit) => {
    const method = init?.method ?? 'GET'
    const [path, query] = url.replace(/^.*\/api\/v1/, '').split('?')
    calls.push({ method, path: query ? `${path}?${query}` : path, body: init?.body ? JSON.parse(String(init.body)) : undefined,
      headers: (init?.headers ?? {}) as Record<string, string> })
    const entry = table[`${method} ${path}`]
    const reply = typeof entry === 'function' ? entry() : entry
    return reply ? response(reply.status ?? 200, reply.body ?? {}, reply.etag) : response(404, { title: 'Not found' })
  })
  Object.defineProperty(globalThis, 'fetch', { value: fetchMock, writable: true, configurable: true })
}
const sent = (method: string, path: string) => calls.filter((c) => c.method === method && c.path.split('?')[0] === path)

const item = (overrides: Record<string, unknown> = {}) => ({
  notificationId: 'n1', type: 'booking.accepted', side: 'Customer', title: 'Booking accepted',
  body: 'Sita accepted your Tap repair booking.', bookingId: 'b1', caseId: null, deepLink: '/bookings/b1',
  createdAtUtc: new Date(Date.now() - 5 * 60_000).toISOString(), readAtUtc: null, ...overrides,
})
const page = (items: unknown[], unreadCount: number, nextCursor: string | null = null) => ({ items, nextCursor, unreadCount })
const me = { userId: 'u1', phone: '+9779800000151', fullName: 'Sita Sharma', preferredLanguage: 'en', status: 'Active',
  profileComplete: true, terms: { requiredVersions: {}, acceptanceRequired: false, ageConfirmed18: true }, restriction: null,
  roles: [{ role: 'Customer' }], activeRole: 'Customer' }

beforeEach(async () => {
  calls = []
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  session.reset()
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
})
afterEach(() => queryClient.clear())

describe('links in notifications', () => {
  it.each([
    ['/bookings/b1', '/booking/b1'], ['/bookings/b1/check', '/booking/b1/check'], ['/bookings/b1/review', '/booking/b1/review'],
    ['/bookings/b1/quotes', '/booking/b1/prices'], ['/quotes/r1', '/quotes/r1'], ['/cases/c1', '/cases/c1'],
    ['/work/jobs/b1', '/work/job/b1'], ['/work/requests/r1', '/work/request/r1'], ['/work/reviews', '/work/reviews'],
  ])('%s opens %s', (web, app) => expect(hrefFromWebPath(web)).toBe(app))

  it('unknown pages open nothing', () => {
    expect(hrefFromWebPath('/account/payments')).toBeNull()
    expect(hrefFromWebPath('https://example.com/bookings/b1')).toBeNull()
  })
})

describe('live connection', () => {
  it('connects when signed in, follows a booking, refreshes its data and pauses in the background', async () => {
    const invalidate = jest.spyOn(queryClient, 'invalidateQueries')
    const listeners: ((state: string) => void)[] = []
    const appState = jest.spyOn(AppState, 'addEventListener').mockImplementation((_, listener) => {
      listeners.push(listener as (state: string) => void)
      return { remove: () => undefined } as never
    })
    const stop = openLive(queryClient)
    await waitFor(() => expect(fakeHub.connected).toBe(true))

    const leave = watchBooking('b1')
    expect(fakeHub.invoked).toContainEqual({ method: 'JoinBooking', args: ['b1'] })
    fakeHub.emit('BookingStatusChanged', { bookingId: 'b1', status: 'Accepted' })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['booking', 'b1'] })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['work', 'job', 'b1'] })

    listeners.forEach((l) => l('background'))
    expect(fakeHub.connected).toBe(false)
    invalidate.mockClear()
    listeners.forEach((l) => l('active'))
    await waitFor(() => expect(fakeHub.connected).toBe(true))
    expect(fakeHub.starts).toBe(2)
    expect(invalidate).toHaveBeenCalledWith() // everything on screen reloads after a pause
    await waitFor(() => expect(fakeHub.invoked.filter((c) => c.method === 'JoinBooking')).toHaveLength(2))

    leave()
    expect(fakeHub.invoked).toContainEqual({ method: 'LeaveBooking', args: ['b1'] })
    await session.signOut()
    expect(fakeHub.connected).toBe(false)
    stop()
    appState.mockRestore()
    invalidate.mockRestore()
  })

  it('signed out: no connection', async () => {
    await session.signOut()
    const stop = openLive(queryClient)
    await Promise.resolve()
    expect(fakeHub.starts).toBe(0)
    stop()
  })
})

describe('bell and notifications list', () => {
  const routes = {
    '(customer)/index': CustomerHome,
  }

  it('the bell shows the unread count and a live notification updates it', async () => {
    let unread = 2
    fakeApi({
      'GET /auth/me': { body: me },
      'GET /catalog/categories': { body: { items: [] } },
      'GET /notifications': () => ({ body: page([item()], unread) }),
    })
    const stop = openLive(queryClient)
    await renderRouter(routes, { initialUrl: '/', wrapper })

    expect(await screen.findByLabelText('Notifications, 2 unread')).toBeTruthy()
    expect(calls.some((c) => c.path.startsWith('/notifications?side=customer'))).toBe(true)
    await waitFor(() => expect(fakeHub.connected).toBe(true))
    unread = 3
    fakeHub.emit('NotificationCreated', { notificationId: 'n9', type: 'booking.accepted', bookingId: 'b1', caseId: null })
    expect(await screen.findByLabelText('Notifications, 3 unread')).toBeTruthy()
    stop()
  })

  it('the bell opens the notifications list', async () => {
    fakeApi({
      'GET /auth/me': { body: me },
      'GET /catalog/categories': { body: { items: [] } },
      'GET /notifications': { body: page([item()], 1) },
    })
    await renderRouter(routes, { initialUrl: '/', wrapper })
    const push = jest.spyOn(router, 'push').mockImplementation(() => undefined)
    await fireEvent.press(await screen.findByLabelText('Notifications, 1 unread'))
    expect(push).toHaveBeenCalledWith('/notifications')
    push.mockRestore()
  })

  it('empty list', async () => {
    fakeApi({ 'GET /notifications': { body: page([], 0) } })
    await renderRouter({ notifications: NotificationsScreen }, { initialUrl: '/notifications', wrapper })
    expect(await screen.findByText('No notifications yet.')).toBeTruthy()
  })
})

describe('language', () => {
  it('choosing a language saves it on the profile when signed in (notifications use it)', async () => {
    fakeApi({
      'GET /me/profile': { body: { userId: 'u1', fullName: 'Sita Sharma', email: null, phone: '+9779800000151', preferredLanguage: 'en', status: 'Active' }, etag: '"p1"' },
      'PUT /me/profile': { body: {} },
    })
    await renderRouter({ index: () => <LanguageSwitch /> }, { initialUrl: '/', wrapper })
    await fireEvent.press(await screen.findByText('नेपाली'))
    await waitFor(() => expect(sent('PUT', '/me/profile')).toHaveLength(1))
    expect(sent('PUT', '/me/profile')[0].body).toEqual({ fullName: 'Sita Sharma', email: null, preferredLanguage: 'ne' })
    expect(sent('PUT', '/me/profile')[0].headers['If-Match']).toBe('"p1"')
    await i18n.changeLanguage('en')
  })
})
