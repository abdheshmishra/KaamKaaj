import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen, waitFor } from '@testing-library/react-native'
import { router } from 'expo-router'
import type { ReactNode } from 'react'
import { session } from '../api/session'
import { ChatView } from '../chat/ChatView'
import { MessagesList } from '../chat/MessagesList'
import { hrefFromLink, hrefFromWebPath } from '../lib/links'
import { keysFor } from '../realtime/events'
import { eventNames } from '../realtime/hub'

// Refreshing on focus needs the navigator, which a plain render has not.
jest.mock('../lib/useRefreshOnFocus', () => ({ useRefreshOnFocus: () => undefined }))

// Step 8.5: the booking chat and the messages list in the apps (plain render, fake API, fake hub).
type Reply = { status?: number; body?: unknown }
type Call = { method: string; path: string; body: unknown }

const response = (status: number, body: unknown) =>
  ({ ok: status < 300, status, json: async () => body, headers: { get: () => null } }) as unknown as Response

let queryClient: QueryClient
function wrapper({ children }: { children: ReactNode }) {
  return <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
}
let calls: Call[] = []
function fakeApi(table: Record<string, Reply | ((call: Call) => Reply)>) {
  const fetchMock = jest.fn(async (url: string, init?: RequestInit) => {
    const method = init?.method ?? 'GET'
    const [path, query] = url.replace(/^.*\/api\/v1/, '').split('?')
    const call = { method, path: query ? `${path}?${query}` : path, body: init?.body ? JSON.parse(String(init.body)) : undefined }
    calls.push(call)
    const entry = table[`${method} ${path}`]
    const reply = typeof entry === 'function' ? entry(call) : entry
    return reply ? response(reply.status ?? 200, reply.body ?? {}) : response(404, { title: 'Not found' })
  })
  Object.defineProperty(globalThis, 'fetch', { value: fetchMock, writable: true, configurable: true })
}
const sent = (method: string, path: string) => calls.filter((c) => c.method === method && c.path.split('?')[0] === path)

const message = (id: string, overrides: Record<string, unknown> = {}) => ({
  messageId: id, clientMessageId: `c-${id}`, senderRole: 'Provider', fromMe: false, body: `Text ${id}`, photo: null,
  sentAtUtc: '2026-12-22T04:15:00Z', reportedByMe: false, ...overrides,
})
const chatPage = (items: unknown[], overrides: Record<string, unknown> = {}) => ({
  items, nextCursor: null, chatState: 'Open', lastReadMessageId: null, readByOthersUpTo: null, readOnlyFromUtc: null,
  bookingNumber: 'WM-12001', counterpart: { displayName: 'Hari T.' }, ...overrides,
})

beforeEach(async () => {
  calls = []
  queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' }, mutations: { networkMode: 'always' } } })
  session.reset()
  await session.signIn('access-1', new Date(Date.now() + 900_000).toISOString(), 'refresh-1')
})
afterEach(() => {
  queryClient.clear()
  jest.restoreAllMocks()
})

describe('booking chat', () => {
  it('shows the messages, marks them read, and sends with a message id', async () => {
    let items = [message('m2', { fromMe: true, senderRole: 'Customer', body: 'Please come at 10' }), message('m1', { body: 'On my way' })]
    fakeApi({
      'GET /bookings/b1/messages': () => ({ body: chatPage(items, { readByOthersUpTo: 'm2' }) }),
      'POST /bookings/b1/messages/read': { status: 204 },
      'POST /bookings/b1/messages': (call) => {
        const input = call.body as { clientMessageId: string; body: string }
        const saved = message('m3', { fromMe: true, senderRole: 'Customer', body: input.body, clientMessageId: input.clientMessageId })
        items = [saved, ...items]
        return { status: 201, body: saved }
      },
    })
    await render(<ChatView bookingId="b1" />, { wrapper })

    expect(await screen.findByText('On my way')).toBeTruthy()
    expect(screen.getByText('Hari T.')).toBeTruthy()
    expect(screen.getByText(/Seen/)).toBeTruthy()
    expect(screen.getByText(/Phone numbers are shared only when the visit is close/)).toBeTruthy()
    await waitFor(() => expect(sent('POST', '/bookings/b1/messages/read')).toHaveLength(1))
    expect(sent('POST', '/bookings/b1/messages/read')[0].body).toEqual({ lastReadMessageId: 'm2' })

    await fireEvent.changeText(screen.getByTestId('chat-input'), 'See you soon')
    await fireEvent.press(screen.getByTestId('chat-send'))
    expect(await screen.findByText('See you soon')).toBeTruthy()
    const input = sent('POST', '/bookings/b1/messages')[0].body as { clientMessageId: string; body: string }
    expect(input.body).toBe('See you soon')
    expect(input.clientMessageId).toMatch(/^[0-9a-f-]{36}$/)
  }, 15_000)

  it('a failed send shows Retry and retrying reuses the same message id', async () => {
    let fail = true
    fakeApi({
      'GET /bookings/b1/messages': { body: chatPage([]) },
      'POST /bookings/b1/messages': () => (fail ? { status: 503, body: { code: 'SERVICE_UNAVAILABLE' } } : { status: 201, body: message('m9', { fromMe: true }) }),
    })
    await render(<ChatView bookingId="b1" />, { wrapper })

    expect(await screen.findByText('No messages yet. Say hello to Hari T..')).toBeTruthy()
    await fireEvent.changeText(screen.getByTestId('chat-input'), 'Are you coming?')
    await fireEvent.press(screen.getByTestId('chat-send'))
    expect(await screen.findByText('Not sent')).toBeTruthy()
    fail = false
    await fireEvent.press(screen.getByTestId('retry'))
    await waitFor(() => expect(sent('POST', '/bookings/b1/messages')).toHaveLength(2))
    const [a, b] = sent('POST', '/bookings/b1/messages').map((c) => (c.body as { clientMessageId: string }).clientMessageId)
    expect(b).toBe(a)
  }, 15_000)

  it('a closed chat can be read but has no message box', async () => {
    fakeApi({ 'GET /bookings/b1/messages': { body: chatPage([message('m1')], { chatState: 'ReadOnly', readOnlyFromUtc: '2026-12-20T06:00:00Z', lastReadMessageId: 'm1' }) } })
    await render(<ChatView bookingId="b1" />, { wrapper })
    expect(await screen.findByText(/This chat closed on/)).toBeTruthy()
    expect(screen.queryByTestId('chat-input')).toBeNull()
  })

  it('reports a message with a reason', async () => {
    fakeApi({
      'GET /bookings/b1/messages': { body: chatPage([message('m1', { body: 'Pay me in cash' })], { lastReadMessageId: 'm1' }) },
      'GET /messages/report-reasons': { body: [
        { code: 'off-platform-payment', label: 'Asks to pay outside the app', requiresText: false },
        { code: 'other', label: 'Something else', requiresText: true },
      ] },
      'POST /messages/m1/report': { body: { messageId: 'm1', reportedAtUtc: '2026-12-22T05:00:00Z' } },
    })
    await render(<ChatView bookingId="b1" />, { wrapper })

    await fireEvent.press(await screen.findByTestId('report-m1'))
    await fireEvent.press(await screen.findByTestId('report-reason-other'))
    expect(screen.getByTestId('report-send').props.accessibilityState?.disabled).toBe(true)
    await fireEvent.press(screen.getByTestId('report-reason-off-platform-payment'))
    await fireEvent.press(screen.getByTestId('report-send'))
    await waitFor(() => expect(sent('POST', '/messages/m1/report')).toHaveLength(1))
    expect(sent('POST', '/messages/m1/report')[0].body).toEqual({ reasonCode: 'off-platform-payment' })
  }, 15_000)
})

describe('messages list', () => {
  const thread = (overrides: Record<string, unknown> = {}) => ({
    bookingId: 'b1', bookingNumber: 'WM-12001', side: 'Customer', counterpart: { displayName: 'Hari T.' },
    service: { name: 'Tap repair' }, slotStartUtc: '2026-12-24T04:15:00Z',
    lastMessage: { preview: 'On my way', hasPhoto: false, sentAtUtc: '2026-12-01T04:15:00Z', fromMe: false },
    unreadCount: 2, chatState: 'Open', ...overrides,
  })

  it('shows chats with unread counts and opens the chat screen of each app', async () => {
    const push = jest.spyOn(router, 'push').mockImplementation(() => undefined)
    fakeApi({ 'GET /messages/threads': { body: { items: [thread(), thread({ bookingId: 'b2', unreadCount: 0, chatState: 'ReadOnly', lastMessage: { preview: '', hasPhoto: true, sentAtUtc: '2026-11-30T04:15:00Z', fromMe: true } })], nextCursor: null } } })
    await render(<MessagesList side="customer" />, { wrapper })

    expect(await screen.findByLabelText('Hari T., Tap repair, 2 unread messages')).toBeTruthy()
    expect(screen.getByText('You: Photo')).toBeTruthy()
    expect(screen.getByText('Closed')).toBeTruthy()
    expect(calls[0].path).toContain('side=customer')
    await fireEvent.press(screen.getByTestId('thread-b1'))
    expect(push).toHaveBeenCalledWith('/booking/b1/chat')
  })

  it('the provider list opens job chats', async () => {
    const push = jest.spyOn(router, 'push').mockImplementation(() => undefined)
    fakeApi({ 'GET /messages/threads': { body: { items: [thread({ side: 'Provider', counterpart: { displayName: 'Sita' }, unreadCount: 1 })], nextCursor: null } } })
    await render(<MessagesList side="provider" />, { wrapper })
    await fireEvent.press(await screen.findByLabelText('Sita, Tap repair, 1 unread message'))
    expect(push).toHaveBeenCalledWith('/work/job/b1/chat')
  })
})

describe('chat links and live events', () => {
  it('notification and outside links open the chat screens', () => {
    expect(hrefFromWebPath('/bookings/b1/chat')).toBe('/booking/b1/chat')
    expect(hrefFromWebPath('/work/jobs/b1/chat')).toBe('/work/job/b1/chat')
    expect(hrefFromLink('workermarketplace://booking/b1/chat')).toBe('/booking/b1/chat')
    expect(hrefFromLink('workermarketplace-provider://work/job/b1/chat')).toBe('/work/job/b1/chat')
  })

  it('chat events refresh the chat and the list', () => {
    expect(keysFor('MessageCreated', { bookingId: 'b1' })).toEqual([['chat', 'b1'], ['chat-threads']])
    expect(keysFor('MessagesRead', { bookingId: 'b1' })).toEqual([['chat', 'b1'], ['chat-threads']])
    expect(keysFor('ChatStateChanged', { bookingId: 'b1' })).toContainEqual(['booking', 'b1'])
    expect(keysFor('NotificationsRead', {})).toEqual([['notifications']])
    // The live connection only listens to the names on its list.
    expect(eventNames).toEqual(expect.arrayContaining(['MessageCreated', 'MessagesRead', 'ChatStateChanged', 'NotificationsRead']))
  })
})
