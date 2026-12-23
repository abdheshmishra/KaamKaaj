import { api } from './client'

/** The booking chat (API §9, step 8.5). */
export type ChatSide = 'customer' | 'provider'
export type ChatState = 'NotOpen' | 'Open' | 'ReadOnly'

export interface ChatThread {
  bookingId: string
  bookingNumber: string
  side: 'Customer' | 'Provider'
  counterpart: { displayName: string }
  service: { name: string }
  slotStartUtc: string
  lastMessage: { preview: string; hasPhoto: boolean; sentAtUtc: string; fromMe: boolean }
  unreadCount: number
  chatState: ChatState
}

export interface ChatMessage {
  messageId: string
  clientMessageId: string
  senderRole: 'Customer' | 'Provider'
  fromMe: boolean
  body: string | null
  photo: { fileId: string; url: string; expiresAtUtc: string } | null
  sentAtUtc: string
  reportedByMe: boolean
}

export interface ChatMessagePage {
  items: ChatMessage[]
  nextCursor: string | null
  chatState: ChatState
  lastReadMessageId: string | null
  /** The newest message the other side has seen. */
  readByOthersUpTo: string | null
  readOnlyFromUtc: string | null
  bookingNumber: string
  counterpart: { displayName: string }
}

export interface ChatReportReason { code: string; label: string; requiresText: boolean }

export const chatKey = {
  threads: (side: ChatSide) => ['chat-threads', side] as const,
  messages: (bookingId: string) => ['chat', bookingId] as const,
  reasons: ['chat-report-reasons'] as const,
}

const cursorPart = (cursor: string | null) => (cursor ? `&cursor=${encodeURIComponent(cursor)}` : '')

export const chatApi = {
  threads: (side: ChatSide, cursor: string | null) =>
    api<{ items: ChatThread[]; nextCursor: string | null }>(`/messages/threads?side=${side}&limit=20${cursorPart(cursor)}`),
  messages: (bookingId: string, cursor: string | null) =>
    api<ChatMessagePage>(`/bookings/${bookingId}/messages?limit=30${cursorPart(cursor)}`),
  send: (bookingId: string, input: { clientMessageId: string; body?: string; uploadId?: string }) =>
    api<ChatMessage>(`/bookings/${bookingId}/messages`, { method: 'POST', body: input }),
  markRead: (bookingId: string, lastReadMessageId: string) =>
    api<void>(`/bookings/${bookingId}/messages/read`, { method: 'POST', body: { lastReadMessageId } }),
  reasons: () => api<ChatReportReason[]>('/messages/report-reasons'),
  report: (messageId: string, input: { reasonCode: string; note?: string }, idempotencyKey: string) =>
    api<{ messageId: string; reportedAtUtc: string }>(`/messages/${messageId}/report`, { method: 'POST', body: input, idempotencyKey }),
}

/** The chat page of a booking on each side of the website. */
export const chatPath = (side: ChatSide, bookingId: string) =>
  side === 'customer' ? `/bookings/${bookingId}/chat` : `/work/jobs/${bookingId}/chat`
