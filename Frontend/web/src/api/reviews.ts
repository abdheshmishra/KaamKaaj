import { api } from './client'
import type { ProviderType } from './catalog'

/** Reviews (step 5.6): write one for a completed job, the customer's own, and a provider's public ones. */

export interface ReviewReply { body: string; createdAtUtc: string }

export interface ReviewWritten {
  reviewId: string
  bookingId: string
  rating: number
  comment: string | null
  createdAtUtc: string
  isHidden: boolean
}

export interface ProviderRef { publicId: string; displayName: string; type: ProviderType; photoUrl: string | null }

export interface MyReview {
  reviewId: string
  booking: { publicId: string; bookingNumber: string; slotStartUtc: string }
  provider: ProviderRef
  service: { publicId: string; name: string }
  rating: number
  comment: string | null
  createdAtUtc: string
  isHidden: boolean
  reply: ReviewReply | null
}

export interface PendingReview {
  bookingId: string
  bookingNumber: string
  provider: ProviderRef
  service: { publicId: string; name: string }
  completedAtUtc: string
  reviewDueAtUtc: string
}

export interface PublicReview {
  rating: number
  comment: string | null
  reviewerFirstName: string | null
  serviceName: string
  createdAtUtc: string
  reply: ReviewReply | null
}

export interface PublicReviewPage {
  summary: { ratingAverage: number | null; ratingCount: number }
  items: PublicReview[]
  nextCursor: string | null
}

const page = (cursor?: string, limit = 20) =>
  `limit=${limit}${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''}`

export const reviewsApi = {
  write: (bookingId: string, input: { rating: number; comment?: string }, idempotencyKey: string) =>
    api<ReviewWritten>(`/bookings/${bookingId}/review`, { method: 'POST', body: input, idempotencyKey }),
  mine: (cursor?: string) => api<{ items: MyReview[]; nextCursor: string | null }>(`/me/reviews?${page(cursor)}`),
  pending: () => api<{ items: PendingReview[] }>('/me/reviews/pending'),
  forProvider: (providerId: string, cursor?: string, limit = 5) =>
    api<PublicReviewPage>(`/providers/${providerId}/reviews?${page(cursor, limit)}`),
}
