import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor } from '@testing-library/react-native'
import { router } from 'expo-router'
import type { ReactNode } from 'react'
import { session } from '../api/session'
import NotificationsScreen from '../app/notifications'

// Step 8.4: the notifications list on its own (rendered without the router; the opened screen is checked through
// the router call). Kept apart from notifications.test.tsx: the two kinds of render don't mix in one file.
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

beforeEach(async () => {
  calls = []
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  session.reset()
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
})
afterEach(() => queryClient.clear())

it('tapping a notification marks it read and opens its screen; "Mark all as read" stops at the newest', async () => {
  fakeApi({
    'GET /notifications': { body: page([item(), item({ notificationId: 'n0', title: 'Job done', body: 'Done.', readAtUtc: '2026-12-01T00:00:00Z', createdAtUtc: '2026-12-01T00:00:00Z' })], 1) },
    'POST /notifications/n1/read': { status: 204 },
    'POST /notifications/read-all': { body: { markedCount: 1 } },
  })
  await render(<NotificationsScreen />, { wrapper })

  expect(await screen.findByText('5 min ago')).toBeTruthy()
  expect(screen.getByLabelText('Unread. Booking accepted. Sita accepted your Tap repair booking.')).toBeTruthy()
  await fireEvent.press(screen.getByTestId('mark-all'))
  await waitFor(() => expect(sent('POST', '/notifications/read-all')).toHaveLength(1))
  expect(sent('POST', '/notifications/read-all')[0]).toMatchObject({ path: '/notifications/read-all?side=customer', body: { upToNotificationId: 'n1' } })
  const push = jest.spyOn(router, 'push').mockImplementation(() => undefined)
  await fireEvent.press(screen.getByTestId('notification-n1'))
  expect(push).toHaveBeenCalledWith('/booking/b1')
  push.mockRestore()
  await waitFor(() => expect(sent('POST', '/notifications/n1/read')).toHaveLength(1))

})
