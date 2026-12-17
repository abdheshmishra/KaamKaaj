import type { ApplicationStatus, ApplicationType, DayHours } from './applications'
import type { BadgeType, BookingMode, PriceBasis, ProviderType, PublicProfile } from './catalog'
import { api, apiWithEtag, newIdempotencyKey } from './client'

/** Provider settings after approval — API §6.4 (D-050), screens P-18 and the settings pages of step 6.3 (D-080). */

/** Why customers can't book the provider right now (empty when bookable). */
export type BookabilityReason =
  | 'OffDuty' | 'IdChangePending' | 'NoAssignableMembers' | 'NoActiveRates' | 'NoAreas' | 'NoHours' | 'AccountRestricted'

export interface ProviderProfile {
  providerId: string
  type: ProviderType
  displayName: string
  status: string
  photo: { fileId: string; url: string } | null
  bioEn: string | null
  bioNe: string | null
  memberSince: string | null
  ratingAverage: number | null
  ratingCount: number
  completedJobCount: number
  badges: { badgeId: string; badge: BadgeType; category: string | null }[]
  isOnDuty: boolean | null
  bookability: { isBookable: boolean; reasons: BookabilityReason[]; outOfRangeServiceCount: number }
  openApplication: { applicationId: string; type: ApplicationType; status: ApplicationStatus } | null
}

export interface OfferedService {
  serviceId: string
  name: string
  category: { categoryId: string; name: string; commissionPercent: number | null }
  bookingMode: BookingMode
  priceBasis: PriceBasis | null
  unitName: string | null
  minHours: number | null
  minPrice: number | null
  maxPrice: number | null
  visitFee: number | null
  feeDisclosure: string | null
  rate: number | null
  rateStatus: 'Active' | 'OutOfRange'
  isActive: boolean
}
export interface OfferedServices { experienceYears: number | null; items: OfferedService[] }

export interface ServiceAreas {
  items: { municipalityId: number; municipalityName: string; wards: { wardId: number; wardNo: number; isEnabled: boolean }[] }[]
}

export type HoursScope = 'Provider' | 'Self'
export interface WeeklyHours { scope: HoursScope; followsCompanyHours: boolean; weekly: DayHours[] }

/** A worker's own days off, or (company admins) the company's closed days. */
export type DaysOffScope = 'Self' | 'Company'
export interface DayOff { dayOffId: string; localDate: string; note: string | null }

export const providerSettingsApi = {
  profile: () => apiWithEtag<ProviderProfile>('/provider/profile'),
  saveProfile: (body: { photoUploadId: string | null; removePhoto: boolean; bioEn: string | null; bioNe: string | null }, etag: string | null) =>
    apiWithEtag<ProviderProfile>('/provider/profile', { method: 'PUT', body, ifMatch: etag ?? undefined }),
  preview: () => api<PublicProfile>('/provider/public-preview'),

  services: () => apiWithEtag<OfferedServices>('/provider/services'),
  /** Replaces the whole list; a fixed-price service newly added needs its rate. */
  saveServices: (body: { services: { serviceId: string; rate: number | null }[]; experienceYears: number | null }, etag: string | null) =>
    apiWithEtag<OfferedServices>('/provider/services', { method: 'PUT', body, ifMatch: etag ?? undefined }),

  areas: () => apiWithEtag<ServiceAreas>('/provider/areas'),
  saveAreas: (wardIds: number[], etag: string | null) =>
    apiWithEtag<ServiceAreas>('/provider/areas', { method: 'PUT', body: { wardIds }, ifMatch: etag ?? undefined }),

  hours: (scope: HoursScope) => apiWithEtag<WeeklyHours>(`/provider/availability?scope=${scope}`),
  saveHours: (scope: HoursScope, body: { weekly: DayHours[] | null; followCompanyHours: boolean | null }, etag: string | null) =>
    apiWithEtag<WeeklyHours>(`/provider/availability?scope=${scope}`, { method: 'PUT', body, ifMatch: etag ?? undefined }),

  daysOff: (scope: DaysOffScope, from: string, to: string) =>
    api<{ items: DayOff[] }>(`/provider/days-off?scope=${scope}&from=${from}&to=${to}`),
  addDaysOff: (body: { scope: DaysOffScope; fromDate: string; toDate: string; note: string | null }) =>
    api<{ items: DayOff[]; overlappingBookingCount: number }>('/provider/days-off', {
      method: 'POST', body, idempotencyKey: newIdempotencyKey(),
    }),
  removeDayOff: (dayOffId: string) => api<void>(`/provider/days-off/${dayOffId}`, { method: 'DELETE' }),
}
