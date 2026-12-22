import type { BookingSummary } from './bookings'
import { api, newIdempotencyKey } from './client'
import type { ProviderJobDetail, ProviderJobPage } from './work'

/** Company portal (step 6.6, D-083): team, invitations, the company job inbox and assigning members. */
export type CompanyJobView = 'new' | 'needs-action' | 'active' | 'past'
export const companyJobViews: CompanyJobView[] = ['new', 'needs-action', 'active', 'past']

export interface TeamMember {
  memberId: string
  userId: string
  fullName: string | null
  phone: string
  memberRole: 'CompanyAdmin' | 'Member'
  isOwner: boolean
  status: 'Active' | 'Deactivated'
  /** Status of the member's own ID check: NotStarted, Draft, Submitted, UnderReview, ChangesRequested, Approved, Rejected. */
  kycStatus: string
  canBeAssigned: boolean
  isOnDuty: boolean
  dayOffToday: boolean
  upcomingJobCount: number
  completedJobCount: number
  ratingAverageOnJobs: number | null
  joinedAtUtc: string
  deactivatedAtUtc: string | null
  isMe: boolean
}

export interface TeamInvitation {
  invitationId: string
  displayName: string | null
  maskedPhone: string
  status: 'Pending' | 'Accepted' | 'Expired' | 'Revoked'
  invitedAtUtc: string
  expiresAtUtc: string
}

export interface CompanyTeam { members: TeamMember[]; invitations: TeamInvitation[] }

export interface InvitationPreview {
  status: 'Pending' | 'Accepted' | 'Expired' | 'Revoked'
  companyTradeName: string | null
  logo: { fileId: string; url: string } | null
  badges: string[] | null
  invitedAtUtc: string | null
  expiresAtUtc: string | null
}

export interface AcceptedInvitation {
  membership: { companyId: string; companyTradeName: string; memberRole: string; status: string; canBeAssigned: boolean }
  applicationId: string | null
  roleGranted: string
}

export const companyApi = {
  jobs: (view: CompanyJobView, cursor?: string) =>
    api<ProviderJobPage>(`/company/jobs?view=${view}&limit=20${cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''}`),
  job: (bookingId: string) => api<ProviderJobDetail>(`/company/jobs/${bookingId}`),
  team: () => api<CompanyTeam>('/company/members'),
  invite: (input: { phoneNumber: string; displayName: string | null; resend: boolean }, idempotencyKey: string) =>
    api<TeamInvitation>('/company/invitations', { method: 'POST', body: input, idempotencyKey }),
  revokeInvitation: (invitationId: string) =>
    api<void>(`/company/invitations/${invitationId}/revoke`, { method: 'POST', idempotencyKey: newIdempotencyKey() }),
  deactivate: (memberId: string, reason: string, idempotencyKey: string) =>
    api<TeamMember>(`/company/members/${memberId}/deactivate`, { method: 'POST', body: { reason }, idempotencyKey }),
  assign: (bookingId: string, memberUserId: string, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${bookingId}/assign`, { method: 'POST', body: { memberUserId }, idempotencyKey }),
  reassign: (bookingId: string, memberUserId: string, note: string | null, idempotencyKey: string) =>
    api<BookingSummary>(`/bookings/${bookingId}/reassign`, { method: 'POST', body: { memberUserId, note }, idempotencyKey }),
  /** The invitation link (P-22): open to anyone with the link; shows only public company details. */
  invitation: (token: string) => api<InvitationPreview>(`/company/invitations/${encodeURIComponent(token)}`),
  acceptByLink: (token: string, idempotencyKey: string) =>
    api<AcceptedInvitation>(`/company/invitations/${encodeURIComponent(token)}/accept`, { method: 'POST', idempotencyKey }),
  acceptInApp: (invitationId: string, idempotencyKey: string) =>
    api<AcceptedInvitation>(`/me/company-invitations/${invitationId}/accept`, { method: 'POST', idempotencyKey }),
}

/** A member can be given jobs: in the team, ID check approved, on duty and not on a day off today. */
export const readyForJobs = (m: TeamMember) => m.status === 'Active' && m.canBeAssigned && m.isOnDuty && !m.dayOffToday
