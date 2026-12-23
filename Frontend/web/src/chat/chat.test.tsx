import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { keysFor } from '../realtime/events'
import { eventNames } from '../realtime/hub'
import { fakeApi, me } from '../test/fakeApi'
import { fakeHub } from '../test/fakeHub'
import { renderApp } from '../test/renderApp'

afterEach(() => {
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

const message = (id: string, overrides: Record<string, unknown> = {}) => ({
  messageId: id, clientMessageId: `c-${id}`, senderRole: 'Provider', fromMe: false, body: `Text ${id}`, photo: null,
  sentAtUtc: '2026-12-22T04:15:00Z', reportedByMe: false, ...overrides,
})
const chatPage = (items: unknown[], overrides: Record<string, unknown> = {}) => ({
  items, nextCursor: null, chatState: 'Open', lastReadMessageId: null, readByOthersUpTo: null, readOnlyFromUtc: null,
  bookingNumber: 'WM-12001', counterpart: { displayName: 'Hari T.' }, ...overrides,
})

describe('booking chat (step 8.5)', () => {
  it('shows messages oldest first, marks the newest read and sends with a message id', async () => {
    let items = [message('m2', { fromMe: true, senderRole: 'Customer', body: 'Please come at 10' }), message('m1', { body: 'Hello, I am on my way' })]
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1/messages': () => ({ body: chatPage(items, { readByOthersUpTo: 'm2' }) }),
      'POST /bookings/b1/messages/read': { status: 204 },
      'POST /bookings/b1/messages': (call) => {
        const sent = message('m3', { fromMe: true, senderRole: 'Customer', body: (call.body as { body: string }).body, clientMessageId: (call.body as { clientMessageId: string }).clientMessageId })
        items = [sent, ...items]
        return { status: 201, body: sent }
      },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/chat', { signedIn: true })

    expect(await screen.findByRole('heading', { name: 'Hari T.' })).toBeInTheDocument()
    const bubbles = within(screen.getByRole('region', { name: 'Chat' })).getAllByRole('listitem')
    expect(bubbles.map((b) => b.textContent)).toEqual([expect.stringContaining('Hello, I am on my way'), expect.stringContaining('Please come at 10')])
    expect(screen.getByText('Tue 22 Dec')).toBeInTheDocument() // one day label for both
    expect(screen.getByText(/Seen/)).toBeInTheDocument()
    expect(screen.getByText(/Phone numbers are shared only when the visit is close/)).toBeInTheDocument()
    await waitFor(() => expect(api.find('POST', '/bookings/b1/messages/read')).toHaveLength(1))
    // m2 is newest but it's mine; the read pointer still moves to the newest message.
    expect(api.find('POST', '/bookings/b1/messages/read')[0].body).toEqual({ lastReadMessageId: 'm2' })

    await user.type(screen.getByLabelText('Message'), 'See you soon')
    await user.click(screen.getByRole('button', { name: 'Send' }))
    expect(await screen.findByText('See you soon')).toBeInTheDocument()
    const sent = api.find('POST', '/bookings/b1/messages')[0].body as { clientMessageId: string; body: string }
    expect(sent.body).toBe('See you soon')
    expect(sent.clientMessageId).toMatch(/^[0-9a-f-]{36}$/)
    expect(screen.getByLabelText('Message')).toHaveValue('')
  })

  it('a failed send keeps the message with Retry, and retrying reuses the same message id', async () => {
    let fail = true
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1/messages': { body: chatPage([]) },
      'POST /bookings/b1/messages': () => fail
        ? { status: 503, body: { code: 'SERVICE_UNAVAILABLE' } }
        : { status: 201, body: message('m9', { fromMe: true }) },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/chat', { signedIn: true })

    expect(await screen.findByText('No messages yet. Say hello to Hari T..')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Message'), 'Are you coming?')
    await user.click(screen.getByRole('button', { name: 'Send' }))
    expect(await screen.findByText(/Not sent/)).toBeInTheDocument()
    fail = false
    await user.click(screen.getByRole('button', { name: 'Retry' }))
    await waitFor(() => expect(api.find('POST', '/bookings/b1/messages')).toHaveLength(2))
    const [first, second] = api.find('POST', '/bookings/b1/messages').map((c) => (c.body as { clientMessageId: string }).clientMessageId)
    expect(second).toBe(first)
  })

  it('read-only and not-yet-open chats have no message box', async () => {
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1/messages': { body: chatPage([message('m1')], { chatState: 'ReadOnly', readOnlyFromUtc: '2026-12-20T06:00:00Z' }) },
      'GET /bookings/b2/messages': { body: chatPage([], { chatState: 'NotOpen' }) },
    })
    const router = renderApp('/bookings/b1/chat', { signedIn: true })
    expect(await screen.findByText(/This chat closed on/)).toBeInTheDocument()
    expect(screen.queryByLabelText('Message')).not.toBeInTheDocument()

    await router.navigate('/bookings/b2/chat')
    expect(await screen.findByText('You can chat once Hari T. accepts the booking.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Send' })).not.toBeInTheDocument()
  })

  it('reports a message with a reason', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1/messages': { body: chatPage([message('m1', { body: 'Pay me in cash' })], { lastReadMessageId: 'm1' }) },
      'GET /messages/report-reasons': { body: [
        { code: 'off-platform-payment', label: 'Asks to pay outside the app', requiresText: false },
        { code: 'other', label: 'Something else', requiresText: true },
      ] },
      'POST /messages/m1/report': { body: { messageId: 'm1', reportedAtUtc: '2026-12-22T05:00:00Z' } },
    })
    const user = userEvent.setup()
    renderApp('/bookings/b1/chat', { signedIn: true })

    await user.click(await screen.findByRole('button', { name: 'Report' }))
    await user.click(await screen.findByText('Something else'))
    expect(screen.getByRole('button', { name: 'Send report' })).toBeDisabled()
    await user.click(screen.getByText('Asks to pay outside the app'))
    await user.click(screen.getByRole('button', { name: 'Send report' }))
    await waitFor(() => expect(api.find('POST', '/messages/m1/report')).toHaveLength(1))
    expect(api.find('POST', '/messages/m1/report')[0].body).toEqual({ reasonCode: 'off-platform-payment' })
    expect(api.find('POST', '/bookings/b1/messages/read')).toHaveLength(0) // already read up to m1
  })

  it('a live message reloads the open chat', async () => {
    let items = [message('m1')]
    fakeApi({
      'GET /auth/me': { body: me() },
      'GET /bookings/b1/messages': () => ({ body: chatPage(items) }),
      'POST /bookings/b1/messages/read': { status: 204 },
    })
    renderApp('/bookings/b1/chat', { signedIn: true })
    expect(await screen.findByText('Text m1')).toBeInTheDocument()
    await waitFor(() => expect(fakeHub.connected).toBe(true))
    items = [message('m2', { body: 'Reached your gate' }), ...items]
    fakeHub.emit('MessageCreated', { bookingId: 'b1', messageId: 'm2' })
    expect(await screen.findByText('Reached your gate')).toBeInTheDocument()
  })
})

describe('messages list (step 8.5)', () => {
  const thread = (overrides: Record<string, unknown> = {}) => ({
    bookingId: 'b1', bookingNumber: 'WM-12001', side: 'Customer', counterpart: { displayName: 'Hari T.' },
    service: { name: 'Tap repair' }, slotStartUtc: '2026-12-24T04:15:00Z',
    lastMessage: { preview: 'On my way', hasPhoto: false, sentAtUtc: '2026-12-01T04:15:00Z', fromMe: false },
    unreadCount: 2, chatState: 'Open', ...overrides,
  })

  it('lists chats with unread counts and opens one', async () => {
    const api = fakeApi({
      'GET /auth/me': { body: me() },
      'GET /messages/threads': { body: { items: [thread(), thread({ bookingId: 'b2', bookingNumber: 'WM-12002', unreadCount: 0, chatState: 'ReadOnly', lastMessage: { preview: '', hasPhoto: true, sentAtUtc: '2026-11-30T04:15:00Z', fromMe: true } })], nextCursor: null } },
      'GET /bookings/b1/messages': { body: chatPage([]) },
    })
    const user = userEvent.setup()
    const router = renderApp('/messages', { signedIn: true })

    const row = await screen.findByRole('link', { name: 'Hari T., Tap repair, 2 unread messages' })
    expect(row).toHaveAttribute('href', '/bookings/b1/chat')
    expect(screen.getByText('You: Photo')).toBeInTheDocument()
    expect(screen.getByText('Closed')).toBeInTheDocument()
    expect(api.find('GET', '/messages/threads')[0].path).toContain('side=customer')
    await user.click(row)
    await waitFor(() => expect(router.state.location.pathname).toBe('/bookings/b1/chat'))
  })

  it('providers get their own list linking to job chats', async () => {
    fakeApi({
      'GET /auth/me': { body: me({ roles: [{ role: 'IndividualWorker' }], activeRole: 'IndividualWorker' }) },
      'GET /messages/threads': { body: { items: [thread({ side: 'Provider', counterpart: { displayName: 'Sita' }, unreadCount: 1 })], nextCursor: null } },
    })
    renderApp('/work/messages', { signedIn: true })
    expect(await screen.findByRole('link', { name: 'Sita, Tap repair, 1 unread message' })).toHaveAttribute('href', '/work/jobs/b1/chat')
    expect(screen.getAllByRole('link', { name: 'Messages' })[0]).toHaveAttribute('href', '/work/messages')
  })

  it('live chat events refresh the chat and the lists', () => {
    expect(keysFor('MessageCreated', { bookingId: 'b1' })).toEqual([['chat', 'b1'], ['chat-threads']])
    expect(keysFor('MessagesRead', { bookingId: 'b1' })).toEqual([['chat', 'b1'], ['chat-threads']])
    expect(keysFor('ChatStateChanged', { bookingId: 'b1' })).toContainEqual(['booking', 'b1'])
    expect(keysFor('NotificationsRead', {})).toEqual([['notifications']])
    // The live connection only listens to the names on its list.
    expect(eventNames).toEqual(expect.arrayContaining(['MessageCreated', 'MessagesRead', 'ChatStateChanged', 'NotificationsRead']))
  })
})
