import { api } from './client'
import type { ProviderType } from './catalog'
import type { BookingSummary, PaymentMethod } from './bookings'

/** Customer quote calls (step 5.5): asking for quotes, comparing and choosing, and prices on a booking. */

export type JobRequestStatus = 'Open' | 'QuotesReceived' | 'Booked' | 'Expired' | 'Cancelled'
export type QuoteVersionStatus = 'Submitted' | 'Selected' | 'NotSelected' | 'Approved' | 'Rejected' | 'Expired'
  | 'Superseded' | 'Withdrawn'
export type InspectionOfferStatus = 'Offered' | 'Selected' | 'NotSelected' | 'Withdrawn' | 'Expired'
export type QuotePurpose = 'Initial' | 'AfterInspection' | 'ExtraWork' | 'OnSite'
export type QuoteItemType = 'Labour' | 'Materials' | 'Travel' | 'Other'
export type TimeOfDay = 'Any' | 'Morning' | 'Afternoon' | 'Evening'

export interface ProviderRef { publicId: string; displayName: string; type: ProviderType; photoUrl: string | null }

export interface CreateJobRequestInput {
  serviceId: string
  description: string
  uploadIds: string[]
  addressId: string
  preferredFromUtc: string
  preferredToUtc: string
  preferredTimeOfDay: TimeOfDay
  budgetMax?: number
}

export interface JobRequestCreated { publicId: string; status: JobRequestStatus; expiresAtUtc: string; invitedCount: number }

export interface JobRequestItem {
  publicId: string
  status: JobRequestStatus
  service: { publicId: string; name: string }
  expiresAtUtc: string
  quotesCount: number
  inspectionOffersCount: number
  bookedBookingId: string | null
}

export interface QuoteSummary {
  quoteId: string
  provider: ProviderRef
  latestVersionNo: number
  total: number
  validUntilUtc: string
  status: QuoteVersionStatus
  proposedSlotStartUtc: string | null
  proposedSlotEndUtc: string | null
}

export interface InspectionOffer {
  offerId: string
  provider: ProviderRef
  fee: number
  termsText: string
  proposedSlotStartUtc: string
  proposedSlotEndUtc: string
  validUntilUtc: string
  status: InspectionOfferStatus
}

export interface JobRequestDetail {
  publicId: string
  status: JobRequestStatus
  service: { publicId: string; name: string }
  description: string
  photos: { fileId: string }[]
  address: { label: string | null; text: string }
  preferredFromUtc: string | null
  preferredToUtc: string | null
  preferredTimeOfDay: TimeOfDay
  budgetMin: number | null
  budgetMax: number | null
  expiresAtUtc: string
  invitedCount: number
  declinedCount: number
  quotes: QuoteSummary[]
  inspectionOffers: InspectionOffer[]
  bookedBookingId: string | null
  /** select-quote, select-inspection, cancel-request */
  allowedActions: string[]
}

export interface QuoteLine {
  lineNo: number
  itemType: QuoteItemType
  description: string
  quantity: number
  unit: string | null
  unitPrice: number
  amount: number
}

/** One version of a price, exactly as the provider sent it; versions never change afterwards. */
export interface QuoteVersion {
  quoteId: string
  purpose: QuotePurpose
  versionNo: number
  status: QuoteVersionStatus
  items: QuoteLine[]
  subtotalsByType: { labour: number; materials: number; travel: number; other: number }
  subtotal: number
  discount: number
  total: number
  estimatedDuration: string | null
  validUntilUtc: string
  isExpired: boolean
  termsText: string | null
  proposedSlotStartUtc: string | null
  proposedSlotEndUtc: string | null
  submittedAtUtc: string
  decision: { decidedByRole: string | null; decidedAtUtc: string | null; channel: 'App' | 'Web' | null }
}

export interface ComparedQuote {
  quoteId: string
  provider: ProviderRef & { labels: string[]; ratingAverage: number | null; ratingCount: number; completedJobCount: number }
  latest: QuoteVersion
  versions: QuoteVersion[]
}

export interface BookingQuoteThread { quoteId: string; purpose: QuotePurpose; latest: QuoteVersion; versions: QuoteVersion[] }
export interface BookingQuoteList { items: BookingQuoteThread[]; pendingCount: number; currentTotal: number | null }

/** What happens after turning down the main price on a booking (the server's two choices). */
export type RejectOutcome = 'end' | 'ask-new-price'

export type CompareSort = 'total:asc' | 'rating:desc'

export const quotesApi = {
  create: (input: CreateJobRequestInput, idempotencyKey: string) =>
    api<JobRequestCreated>('/job-requests', { method: 'POST', body: input, idempotencyKey }),
  list: (cursor?: string) =>
    api<{ items: JobRequestItem[]; nextCursor: string | null }>(
      `/job-requests?limit=20${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''}`),
  get: (id: string) => api<JobRequestDetail>(`/job-requests/${id}`),
  compare: (id: string, sort: CompareSort) =>
    api<{ items: ComparedQuote[] }>(`/job-requests/${id}/quotes?sort=${encodeURIComponent(sort)}`),
  selectQuote: (id: string, quoteId: string, input: { versionNo: number; paymentMethod: PaymentMethod }, idempotencyKey: string) =>
    api<BookingSummary>(`/job-requests/${id}/quotes/${quoteId}/select`, { method: 'POST', body: input, idempotencyKey }),
  selectInspection: (id: string, offerId: string, input: { paymentMethod: PaymentMethod }, idempotencyKey: string) =>
    api<BookingSummary>(`/job-requests/${id}/inspection-offers/${offerId}/select`, { method: 'POST', body: input, idempotencyKey }),
  cancel: (id: string, idempotencyKey: string) =>
    api<{ publicId: string; status: JobRequestStatus }>(`/job-requests/${id}/cancel`, { method: 'POST', body: {}, idempotencyKey }),
  bookingQuotes: (bookingId: string) => api<BookingQuoteList>(`/bookings/${bookingId}/quotes`),
  approve: (quoteId: string, versionNo: number, idempotencyKey: string) =>
    api<{ quote: QuoteVersion; booking: BookingSummary }>(`/quotes/${quoteId}/versions/${versionNo}/approve`,
      { method: 'POST', idempotencyKey }),
  reject: (quoteId: string, versionNo: number, input: { note?: string; outcome?: RejectOutcome }, idempotencyKey: string) =>
    api<{ quote: QuoteVersion; booking: BookingSummary; outcomeText: string }>(
      `/quotes/${quoteId}/versions/${versionNo}/reject`, { method: 'POST', body: input, idempotencyKey }),
}

/** The main price decides whether the job goes ahead; extra work only adds to it. */
export const isMainPrice = (purpose: QuotePurpose) => purpose === 'AfterInspection' || purpose === 'OnSite'

/** A version waiting for the customer's yes or no on a booking. */
export const isPending = (version: QuoteVersion) => version.status === 'Submitted' && !version.isExpired
