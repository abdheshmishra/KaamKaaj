import type { BookingStatus, BookingSummary, BookingType, PaymentMethod } from './bookings'
import type { InspectionOfferStatus, JobRequestStatus, QuoteItemType, QuoteVersion, TimeOfDay } from './quotes'
import { api, apiWithEtag } from './client'

/** Roles that open provider mode on the website (D-076). Customer and staff roles don't. */
export const providerRoles = ['IndividualWorker', 'CompanyAdmin', 'CompanyMember'] as const
export type ProviderRole = (typeof providerRoles)[number]
export const isProviderRole = (role: string | undefined | null): role is ProviderRole =>
  !!role && (providerRoles as readonly string[]).includes(role)

/** P-10 lists: new requests (individual workers only), today, upcoming and past. */
export type JobView = 'inbox' | 'today' | 'upcoming' | 'past'

export interface ProviderJobItem {
  kind: 'booking'
  publicId: string
  bookingNumber: string
  bookingType: BookingType
  status: BookingStatus
  origin: 'Direct' | 'SelectedQuote' | 'SelectedInspectionOffer'
  service: { publicId: string; name: string }
  area: { municipality: string; wardNo: number } | null
  customer: { firstName: string } | null
  slotStartUtc: string
  amount: number | null
  responseDueAtUtc: string | null
  visitFeeToCollect: boolean
  allowedActions: string[]
  member: { publicId: string; firstName: string } | null
  needsAction: string | null
}

/** An open quote request the provider was asked to answer. */
export interface InboxJobRequest {
  publicId: string
  status: string
  service: { publicId: string; name: string }
  area: { municipality: string; wardNo: number } | null
  preferredFromUtc: string | null
  preferredToUtc: string | null
  budgetMax: number | null
  preferredTimeOfDay: string | null
  expiresAtUtc: string | null
  myResponse: string
}

export interface ProviderJobPage {
  items: ProviderJobItem[]
  nextCursor: string | null
  onDuty: boolean
  jobRequests: InboxJobRequest[] | null
}

export interface DutyStatus {
  scope: 'Individual' | 'Member'
  isOnDuty: boolean
}

/** P-11 booking detail as the provider sees it. Street, pin and phone come only after accepting (D-026, D-017). */
export interface ProviderJobDetail {
  publicId: string
  bookingNumber: string
  bookingType: BookingType
  status: BookingStatus
  allowedActions: string[]
  service: { publicId: string; name: string }
  quantity: number | null
  slotStartUtc: string
  slotEndUtc: string
  address: { text: string | null; municipality: string; wardNo: number; latitude: number | null; longitude: number | null }
  customer: { firstName: string | null; phone: string | null }
  description: string | null
  photos: { fileId: string; kind: string }[]
  member: { publicId: string; firstName: string } | null
  assignDueAtUtc: string | null
  assignmentOverdue: boolean
  /** Commission and net only for the worker or company admin, never team members. */
  priceSummary: { baseAmount: number | null; currentTotal: number | null; visitFee: number | null; commissionPercent: number | null; estimatedNet: number | null }
  paymentMethod: PaymentMethod
  cancellation: { byRole: string | null; reasonLabel: string | null; cancelledAtUtc: string; fee: number | null } | null
  responseDueAtUtc: string | null
  /** Company jobs: a member's notes that extra work is needed, not priced yet (D-083). */
  openExtraWorkFlags?: ExtraWorkNote[]
  /** What is owed on the job from hand-in, or a cancellation fee, with cash status (step 9.8). */
  payments?: JobPayment[]
}

export interface JobPayment {
  purpose: 'BookingPayment' | 'CancellationFee' | 'InspectionFee'
  method: PaymentMethod
  status: 'Pending' | 'Paid' | 'Failed' | 'CashMismatch' | 'Refunded' | 'PartiallyRefunded'
  amountDue: number
  cashRecordedAmount: number | null
  customerConfirmedAmount: number | null
  canRecordCash: boolean
}

export interface ExtraWorkNote {
  flagId: string
  note: string
  flaggedBy: string | null
  createdAtUtc: string
}

export type RecipientResponse = 'Pending' | 'Quoted' | 'InspectionOffered' | 'Declined'

export interface MyInspectionOffer {
  offerId: string
  fee: number
  status: InspectionOfferStatus
  validUntilUtc: string
  termsText: string
  proposedSlotStartUtc: string
  proposedSlotEndUtc: string
}

/** P-11 quote request as an invited provider sees it: never the exact address, phone or other providers' answers. */
export interface ProviderJobRequest {
  publicId: string
  status: JobRequestStatus
  service: { publicId: string; name: string }
  description: string
  photos: { fileId: string }[]
  area: { municipality: string; wardNo: number }
  customer: { firstName: string | null }
  preferredFromUtc: string | null
  preferredToUtc: string | null
  preferredTimeOfDay: TimeOfDay
  budgetMin: number | null
  budgetMax: number | null
  expiresAtUtc: string
  inspectionFee: number | null
  myResponse: { response: RecipientResponse; quote: QuoteVersion | null; inspectionOffer: MyInspectionOffer | null }
  /** submit-quote, offer-inspection, decline, revise-quote, withdraw-offer */
  allowedActions: string[]
}

export interface QuoteLineInput { itemType: QuoteItemType; description: string; quantity: number; unit: string | null; unitPrice: number }

/** What the provider sends for a price. Totals are never sent: the server works them out from the lines. */
export interface QuoteInput {
  items: QuoteLineInput[]
  discount: number | null
  estimatedDuration: string | null
  validUntilUtc: string | null
  termsText: string | null
  proposedSlotStartUtc?: string | null
  proposedSlotEndUtc?: string | null
}

/** A price on a booking: after inspecting, the on-site price for a "starting from" service, or extra work. */
export type BookingQuotePurpose = 'AfterInspection' | 'Initial' | 'ExtraWork'

export const workApi = {
  jobs: (view: JobView, cursor?: string) =>
    api<ProviderJobPage>(`/provider/jobs?view=${view}&limit=20${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''}`),
  duty: () => apiWithEtag<DutyStatus>('/provider/duty-status'),
  setDuty: (isOnDuty: boolean, etag: string | null) =>
    apiWithEtag<DutyStatus>('/provider/duty-status', { method: 'PUT', body: { isOnDuty }, ifMatch: etag ?? undefined }),
  job: (id: string) => api<ProviderJobDetail>(`/provider/jobs/${id}`),
  accept: (id: string, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/accept`, { method: 'POST', idempotencyKey }),
  reject: (id: string, input: { reasonCode: string; note: string | null }, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/reject`, { method: 'POST', body: input, idempotencyKey }),
  request: (id: string) => api<ProviderJobRequest>(`/provider/job-requests/${id}`),
  decline: (id: string, input: { reasonCode: string | null; note: string | null }, idempotencyKey: string) =>
    api<{ jobRequestId: string; response: RecipientResponse }>(`/job-requests/${id}/decline`, { method: 'POST', body: input, idempotencyKey }),
  sendQuote: (id: string, input: QuoteInput, idempotencyKey: string) =>
    api<QuoteVersion>(`/job-requests/${id}/quotes`, { method: 'POST', body: input, idempotencyKey }),
  offerInspection: (id: string, input: { termsText: string; proposedSlotStartUtc: string; proposedSlotEndUtc: string }, idempotencyKey: string) =>
    api<MyInspectionOffer>(`/job-requests/${id}/inspection-offers`, { method: 'POST', body: input, idempotencyKey }),
  withdrawOffer: (id: string, offerId: string, idempotencyKey: string) =>
    api<MyInspectionOffer>(`/job-requests/${id}/inspection-offers/${offerId}/withdraw`, { method: 'POST', idempotencyKey }),
  /** A changed price: always a new version. On a booking the booking's new state comes with it. */
  reviseQuote: (quoteId: string, input: QuoteInput, idempotencyKey: string) =>
    api<{ quote: QuoteVersion; booking: BookingSummary | null }>(`/quotes/${quoteId}/versions`, { method: 'POST', body: input, idempotencyKey }),
  sendBookingQuote: (bookingId: string, input: QuoteInput & { purpose: BookingQuotePurpose; extraWorkFlagId?: string }, idempotencyKey: string) =>
    api<{ quote: QuoteVersion; booking: BookingSummary }>(`/bookings/${bookingId}/quotes`, { method: 'POST', body: input, idempotencyKey }),
  withdrawQuote: (quoteId: string, versionNo: number, input: { reasonCode: string | null; note: string | null }, idempotencyKey: string) =>
    api<{ quote: QuoteVersion; booking: BookingSummary | null }>(`/quotes/${quoteId}/versions/${versionNo}/withdraw`, { method: 'POST', body: input, idempotencyKey }),
}

/** Reasons for turning down a booking or quote request (server list provider-reject). Other needs a note. */
export const rejectReasons = ['not-available', 'outside-service-area', 'not-in-my-skills', 'price-not-suitable', 'other'] as const
/** Reasons when taking back a price cancels the booking (server list provider-cancel). */
export const cancelReasons = ['emergency-or-illness', 'transport-problem', 'customer-unreachable', 'unsafe-location', 'other'] as const

/** Step 6.5: doing the job. The client never sends a status; each step is its own call (FR-BKS-004). */
export const jobStepsApi = {
  startTravel: (id: string, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/start-travel`, { method: 'POST', idempotencyKey }),
  verifyArrival: (id: string, code: string, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/verify-arrival`, { method: 'POST', body: { code }, idempotencyKey }),
  startInspection: (id: string, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/start-inspection`, { method: 'POST', idempotencyKey }),
  startWork: (id: string, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/start-work`, { method: 'POST', idempotencyKey }),
  submitWork: (id: string, input: { photoUploadIds: string[]; notes: string | null }, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/submit-work`, { method: 'POST', body: input, idempotencyKey }),
  verifyCompletion: (id: string, code: string, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/verify-completion`, { method: 'POST', body: { code }, idempotencyKey }),
  flagExtraWork: (id: string, input: { note: string; uploadIds: string[] }, idempotencyKey: string) =>
    api<{ flagId: string }>(`/bookings/${id}/extra-work-flags`, { method: 'POST', body: input, idempotencyKey }),
  /** Providers never pay a cancellation fee, so no expected fee is sent. */
  cancel: (id: string, input: { reasonCode: string; note: string | null }, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/cancel`, { method: 'POST', body: input, idempotencyKey }),
}

/** Problems a provider can report after a job (same server list as customers; provider words in `jobs.problem.*`). */
export const providerProblemCategories = ['payment-issue', 'rude-or-unsafe', 'damage-to-property', 'other'] as const
