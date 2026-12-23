import { describe, expect, it } from 'vitest'
import { keysFor } from './events'

describe('live events → data to refresh', () => {
  it('a booking change refreshes that booking on both sides and the lists', () => {
    const keys = keysFor('BookingStatusChanged', { bookingId: 'b1', status: 'Accepted' })
    expect(keys).toEqual(expect.arrayContaining([
      ['booking', 'b1'], ['booking-timeline', 'b1'], ['work', 'job', 'b1'], ['bookings'], ['work', 'jobs'],
    ]))
  })

  it('inbox events refresh the provider lists; request ones the request', () => {
    expect(keysFor('InboxItemAdded', { kind: 'booking', id: 'b2' })).toEqual(expect.arrayContaining([['work', 'jobs'], ['booking', 'b2']]))
    expect(keysFor('InboxItemRemoved', { kind: 'jobRequest', id: 'r1', reason: 'Expired' }))
      .toEqual(expect.arrayContaining([['work', 'jobs'], ['work', 'request', 'r1']]))
    expect(keysFor('JobRequestUpdated', { jobRequestId: 'r1', status: 'Closed' }))
      .toEqual(expect.arrayContaining([['job-request', 'r1'], ['job-requests']]))
  })

  it('quotes, codes, cases, reviews and notifications', () => {
    expect(keysFor('QuoteVersionSubmitted', { quoteId: 'q1', bookingId: 'b1', jobRequestId: null }))
      .toEqual(expect.arrayContaining([['booking-quotes', 'b1'], ['job-requests']]))
    expect(keysFor('OtpIssued', { bookingId: 'b1', purpose: 'arrival' })).toEqual([['booking-code', 'b1'], ['booking', 'b1']])
    expect(keysFor('CaseMessageCreated', { caseId: 'c1', messageId: 'm1' })).toEqual([['case', 'c1'], ['cases']])
    expect(keysFor('ReviewReceived', { reviewId: 'v1', bookingId: 'b1' })).toEqual([['received-reviews']])
    expect(keysFor('NotificationCreated', { notificationId: 'n1' })).toEqual([['notifications']])
    expect(keysFor('SomethingNew', {})).toEqual([])
  })
})
