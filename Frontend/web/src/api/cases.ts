import { api } from './client'
import type { BookingStatus } from './bookings'

/** Support cases (step 5.7): complaints, no-show reports, disputes and support contacts. */

export type CaseType = 'Complaint' | 'Dispute' | 'ContactSupport' | 'CompletionFollowUp' | 'NoShow'
export type CaseStatus = 'Open' | 'UnderReview' | 'AwaitingInformation' | 'Resolved' | 'Rejected'

export interface CaseCategory { code: string; label: string }
export interface CaseBookingRef { publicId: string; bookingNumber: string; serviceName: string; status: BookingStatus }

export interface CaseRaised {
  publicId: string
  caseNumber: string
  type: CaseType
  status: CaseStatus
  firstResponseDueAtUtc: string
  booking: CaseBookingRef | null
}

export interface CaseListItem {
  publicId: string
  caseNumber: string
  type: CaseType
  status: CaseStatus
  side: 'Raised' | 'AboutMe'
  category: CaseCategory | null
  booking: CaseBookingRef | null
  createdAtUtc: string
  lastUpdateAtUtc: string
}

export interface CaseMessage {
  messageId: string
  authorRole: 'You' | 'OtherParty' | 'SupportTeam'
  body: string | null
  photo: { fileId: string; url: string; expiresAtUtc: string } | null
  createdAtUtc: string
}

export interface CaseDetail extends Omit<CaseListItem, 'lastUpdateAtUtc'> {
  firstResponseDueAtUtc: string
  infoRequestDueAtUtc: string | null
  photoCount: number
  messages: CaseMessage[]
  timeline: { status: CaseStatus; atUtc: string }[]
}

export interface RaiseCase {
  type: 'Complaint' | 'NoShow' | 'ContactSupport'
  bookingId?: string
  categoryCode?: string
  description: string
  uploadIds: string[]
}

export const openCaseStatuses: CaseStatus[] = ['Open', 'UnderReview', 'AwaitingInformation']
export const maxCasePhotos = 20

export const casesApi = {
  categories: () => api<{ booking: CaseCategory[]; contactSupport: CaseCategory[] }>('/cases/categories'),
  raise: (input: RaiseCase, idempotencyKey: string) =>
    api<CaseRaised>('/cases', { method: 'POST', body: input, idempotencyKey }),
  list: (status: 'open' | 'closed', cursor?: string | null) =>
    api<{ items: CaseListItem[]; nextCursor: string | null }>(
      `/cases?status=${status}&limit=20${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''}`),
  get: (id: string) => api<CaseDetail>(`/cases/${id}`),
  addMessage: (id: string, input: { body?: string; uploadIds: string[] }, idempotencyKey: string) =>
    api<{ items: CaseMessage[] }>(`/cases/${id}/messages`, { method: 'POST', body: input, idempotencyKey }),
}
