import { api, apiWithEtag, newIdempotencyKey } from './client'
import type { PriceBasis, ProviderType } from './catalog'

/** Customer booking calls (step 5.4). */
export type BookingStatus = 'Requested' | 'Assigned' | 'Accepted' | 'WorkerEnRoute' | 'Arrived' | 'Inspection'
  | 'QuotationPending' | 'QuotationApproved' | 'InProgress' | 'WorkSubmitted' | 'Completed' | 'Disputed' | 'Cancelled'
  | 'Refunded'
export type BookingType = 'FixedPrice' | 'Quotation' | 'Inspection'
export type PaymentMethod = 'Cash' | 'Online'
export type BookingGroup = 'upcoming' | 'past' | 'cancelled'

export interface PricePreview {
  priceBasis: PriceBasis
  unitPrice: number
  quantity: number | null
  unitName: string | null
  lines: { label: string; amount: number }[]
  estimatedTotal: number
  visitFee: number | null
  visitFeeDisclosure: string | null
  isStartingPrice: boolean
  paymentTiming: string
  cancellation: { freeUntil: string; feeAfter: number }
  responseWindowMinutes: number
  providerResponseDueAtUtc: string
}

export interface PreviewInput {
  serviceId: string
  providerId: string
  addressId: string
  slotStartUtc: string
  slotEndUtc: string
  quantity?: number
}

export interface CreateInput extends PreviewInput {
  description: string
  uploadIds: string[]
  paymentMethod: PaymentMethod
  expectedEstimatedTotal: number
}

export interface BookingSummary { publicId: string; bookingNumber: string; status: BookingStatus; allowedActions: string[] }

export interface BookingItem {
  publicId: string
  bookingNumber: string
  bookingType: BookingType
  status: BookingStatus
  service: { publicId: string; name: string }
  provider: { publicId: string; displayName: string; type: ProviderType; photoUrl: string | null }
  slotStartUtc: string
  amount: number | null
  actionNeeded: string | null
}

export interface BookingDetail {
  publicId: string
  bookingNumber: string
  bookingType: BookingType
  status: BookingStatus
  allowedActions: string[]
  service: { publicId: string; name: string }
  quantity: number | null
  slotStartUtc: string
  slotEndUtc: string
  address: { label: string | null; text: string; wardId: number }
  description: string | null
  photos: { fileId: string; kind: 'CustomerIssuePhoto' | 'WorkEvidence' | 'ExtraWorkPhoto' | 'InspectionPhoto' }[]
  provider: { publicId: string; displayName: string; type: ProviderType; photoUrl: string | null }
  member: { publicId: string; firstName: string | null } | null
  contact: { providerPhone: string | null; memberPhone: string | null; companyPhone: string | null }
  paymentMethod: PaymentMethod
  priceSummary: { baseAmount: number | null; currentTotal: number | null; visitFee: number | null }
  responseDueAtUtc: string | null
  assignDueAtUtc: string | null
  cancellation: { byRole: string; reasonLabel: string | null; cancelledAtUtc: string; fee: number | null } | null
  completedAtUtc: string | null
  /** Last moment a review can be written (14 days after completion), and whether one was written. */
  reviewDueAtUtc: string | null
  reviewed: boolean
  /** When the provider handed in the work, and their notes (C-18). */
  workSubmittedAtUtc?: string | null
  workNotes?: string | null
}

export interface TimelineItem {
  occurredAtUtc: string
  fromStatus: BookingStatus | null
  toStatus: BookingStatus
  action: string
  actorRole: string
  reasonLabel: string | null
}

export interface CancelPreview {
  cancellable: boolean
  fee: number
  feeApplies: boolean
  feeReasonText: string | null
  travelStartedAtUtc: string | null
  reasons: { code: string; label: string; requiresText: boolean }[]
  consequenceText?: string | null
}

export interface BookingCode {
  purpose: 'arrival' | 'completion'
  code: string | null
  state: string | null
  expiresAtUtc: string | null
  attemptsLeft: number
}

export interface Upload { uploadId: string; contentType: string; sizeBytes: number }

export const bookingsApi = {
  preview: (input: PreviewInput) => api<PricePreview>('/bookings/price-preview', { method: 'POST', body: input }),
  create: (input: CreateInput, idempotencyKey: string) =>
    api<BookingSummary>('/bookings', { method: 'POST', body: input, idempotencyKey }),
  list: (group: BookingGroup, cursor?: string) =>
    api<{ items: BookingItem[]; nextCursor: string | null }>(
      `/bookings?group=${group}&limit=20${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''}`),
  get: (id: string) => apiWithEtag<BookingDetail>(`/bookings/${id}`).then((r) => r.data),
  timeline: (id: string) => api<{ items: TimelineItem[]; nextCursor: string | null }>(`/bookings/${id}/timeline?limit=50`),
  cancelPreview: (id: string) => api<CancelPreview>(`/bookings/${id}/cancel-preview`),
  cancel: (id: string, input: { reasonCode: string; note?: string; expectedFee: number }, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${id}/cancel`, { method: 'POST', body: input, idempotencyKey }),
  /** With the cash amount when the provider already recorded it (C-18): confirmed together with the job. */
  confirmCompletion: (id: string, idempotencyKey: string, cashAmountConfirmed?: number) =>
    api<BookingSummary>(`/bookings/${id}/confirm-completion`,
      { method: 'POST', body: cashAmountConfirmed === undefined ? {} : { cashAmountConfirmed }, idempotencyKey }),
  reportProblem: (id: string, input: { categoryCode: string; description: string; uploadIds: string[] }, idempotencyKey: string) =>
    api<BookingSummary & { case: { publicId: string; caseNumber: string } }>(`/bookings/${id}/report-problem`,
      { method: 'POST', body: input, idempotencyKey }),
  code: (id: string, purpose: 'arrival' | 'completion') => api<BookingCode>(`/bookings/${id}/otp/${purpose}`),
  newCode: (id: string, purpose: 'arrival' | 'completion') =>
    api<BookingCode>(`/bookings/${id}/otp/${purpose}/regenerate`, { method: 'POST', idempotencyKey: newIdempotencyKey() }),
  upload: (file: Blob, name: string, purpose: 'BookingPhoto' | 'CaseEvidence' | 'KycDocument' | 'ProfilePhoto' | 'WorkEvidence' | 'ChatPhoto') => {
    const form = new FormData()
    form.append('purpose', purpose)
    form.append('file', file, name)
    return api<Upload>('/uploads', { method: 'POST', body: form, idempotencyKey: newIdempotencyKey() })
  },
  viewLink: (fileId: string) => api<{ fileId: string; url: string; expiresAtUtc: string }>(`/files/${fileId}/view-link`),
}

/** Problem types a customer can report (seeded list `problem-report`, codes fixed; labels translated here). */
export const problemCategories = ['work-not-completed', 'poor-quality', 'charged-more-than-agreed', 'no-show',
  'damage-to-property', 'rude-or-unsafe', 'payment-issue', 'other'] as const
