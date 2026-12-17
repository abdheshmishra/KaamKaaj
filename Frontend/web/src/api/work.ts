import type { BookingStatus, BookingType } from './bookings'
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

export const workApi = {
  jobs: (view: JobView, cursor?: string) =>
    api<ProviderJobPage>(`/provider/jobs?view=${view}&limit=20${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''}`),
  duty: () => apiWithEtag<DutyStatus>('/provider/duty-status'),
  setDuty: (isOnDuty: boolean, etag: string | null) =>
    apiWithEtag<DutyStatus>('/provider/duty-status', { method: 'PUT', body: { isOnDuty }, ifMatch: etag ?? undefined }),
}
