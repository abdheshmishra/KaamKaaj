import type { QueryKey } from '@tanstack/react-query'

/**
 * Which cached data a live event makes stale (API §13.2). Events carry ids and status only; the pages then read the
 * details again through the normal API. Keys are prefixes: every language variant of a page refreshes.
 */
export function keysFor(name: string, payload: Record<string, unknown>): QueryKey[] {
  const id = (field: string) => (typeof payload[field] === 'string' ? (payload[field] as string) : null)
  const bookingId = id('bookingId')
  const booking = (b: string | null): QueryKey[] => b === null ? [] : [
    ['booking', b], ['booking-timeline', b], ['booking-quotes', b], ['cancel-preview', b], ['work', 'job', b], ['chat', b],
  ]
  const lists: QueryKey[] = [['bookings'], ['work', 'jobs'], ['work', 'duty']]
  const request = (r: string | null): QueryKey[] => r === null ? [['job-requests']] : [
    ['job-request', r], ['job-request-quotes', r], ['job-requests'], ['work', 'request', r],
  ]

  switch (name) {
    case 'BookingStatusChanged':
    case 'BookingAssignmentChanged':
      return [...booking(bookingId), ...lists, ['pending-reviews']]
    case 'InboxItemAdded':
    case 'InboxItemRemoved':
      return payload.kind === 'jobRequest'
        ? [['work', 'jobs'], ['work', 'duty'], ['work', 'request', id('id') ?? '']]
        : [...booking(id('id')), ...lists]
    case 'JobRequestUpdated':
    case 'InspectionOfferSubmitted':
      return request(id('jobRequestId'))
    case 'QuoteVersionSubmitted':
    case 'QuoteVersionStatusChanged':
      return [...request(id('jobRequestId')), ...booking(bookingId), ['work', 'jobs']]
    case 'ExtraWorkFlagged':
      return [...booking(bookingId), ['work', 'jobs']]
    case 'ReviewReceived':
      return [['received-reviews']]
    case 'CaseUpdated':
    case 'CaseMessageCreated':
      return [['case', id('caseId') ?? ''], ['cases']]
    case 'OtpIssued':
      return bookingId === null ? [] : [['booking-code', bookingId], ['booking', bookingId]]
    case 'NotificationCreated':
    case 'NotificationsRead':
      return [['notifications']]
    case 'MessageCreated':
      return bookingId === null ? [['chat-threads']] : [['chat', bookingId], ['chat-threads']]
    case 'MessagesRead':
      return bookingId === null ? [] : [['chat', bookingId], ['chat-threads']]
    case 'ChatStateChanged':
      return bookingId === null ? [] : [['chat', bookingId], ['chat-threads'], ['booking', bookingId], ['work', 'job', bookingId]]
    default:
      return []
  }
}
