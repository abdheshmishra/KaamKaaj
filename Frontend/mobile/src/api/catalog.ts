import { api } from './client'

/** Public catalog and provider discovery calls (no sign-in needed, FR-SRC-007). */
export type BookingMode = 'FixedPrice' | 'Quotation' | 'Both'
export type PriceBasis = 'Fixed' | 'PerUnit' | 'PerHour' | 'StartingFrom'
export type BadgeType = 'PhoneVerified' | 'IdVerified' | 'BusinessVerified' | 'SkillChecked'
export type ProviderType = 'Individual' | 'Company'
export type SearchSort = 'Recommended' | 'Rating' | 'Price'

export interface FileLink { url: string; expiresAtUtc?: string }

export interface Category {
  categoryId: string
  name: string
  nameEn: string
  description: string | null
  icon: FileLink | null
  sortOrder: number
}

export interface ServicePricing {
  bookingMode: BookingMode
  priceBasis: PriceBasis | null
  minPrice: number | null
  maxPrice: number | null
  unitName: string | null
  minHours: number | null
}

export interface ServiceItem extends ServicePricing {
  serviceId: string
  name: string
  description: string | null
}

export interface ServiceDetail extends ServiceItem {
  category: { categoryId: string; name: string }
  whatsIncluded: string | null
  defaultDurationMinutes: number
  maxQuantity: number
  visitFee: number | null
  inspectionFee: number | null
  feeDisclosure: string | null
  isActive: boolean
}

export interface CatalogSearch {
  categories: { categoryId: string; name: string }[]
  services: (ServicePricing & { serviceId: string; name: string; categoryName: string })[]
}

export interface Slot { slotStartUtc: string; slotEndUtc: string; localStart: string; hasAvailableProvider: boolean }

export interface ServiceSlots {
  date: string
  responseWindows: { sameDayMinutes: number; scheduledMinutes: number }
  slotMinutes: number
  slots: Slot[]
}

export interface ProviderCard {
  providerId: string
  type: ProviderType
  displayName: string
  photo: FileLink | null
  badges: BadgeType[]
  ratingAverage: number | null
  ratingCount: number
  completedJobCount: number
  memberSince: string | null
  isNew: boolean
  priceBasis: PriceBasis | null
  rate: number
  unitName: string | null
  estimatedTotal: number
  freeAtSlot: boolean
  nextAvailableAtUtc: string
}

export interface ProviderSearchResult { totalCount: number; nextCursor: string | null; items: ProviderCard[] }

export interface ProviderSearchQuery {
  serviceId: string
  wardId: number
  slotStartUtc: string
  slotEndUtc: string
  quantity?: number
  type?: ProviderType
  minRating?: number
  badges?: BadgeType[]
  sort?: SearchSort
}

export interface PublicProfile {
  providerId: string
  type: ProviderType
  displayName: string
  photo: FileLink | null
  bio: string | null
  memberSince: string | null
  isBookable: boolean
  badges: { badgeId: string; badge: BadgeType; categoryId: string | null; categoryName: string | null }[]
  ratingAverage: number | null
  ratingCount: number
  isNew: boolean
  completedJobCount: number
  services: { serviceId: string; name: string; categoryName: string; bookingMode: BookingMode; priceBasis: PriceBasis | null;
    rate: number | null; unitName: string | null; minHours: number | null }[]
  areas: { municipalityId: number; municipalityName: string; wardNos: number[] }[]
}

/** "a=1&b=2" without URLSearchParams (not complete in every React Native version). */
export function query(values: Record<string, string | number | undefined>): string {
  return Object.entries(values)
    .filter(([, value]) => value !== undefined && value !== '')
    .map(([key, value]) => `${encodeURIComponent(key)}=${encodeURIComponent(String(value))}`)
    .join('&')
}

export const catalogApi = {
  categories: () => api<{ items: Category[] }>('/catalog/categories', { auth: false }),
  categoryServices: (categoryId: string) =>
    api<{ category: { categoryId: string; name: string; description: string | null }; items: ServiceItem[] }>(
      `/catalog/categories/${categoryId}/services`, { auth: false }),
  service: (serviceId: string) => api<ServiceDetail>(`/catalog/services/${serviceId}`, { auth: false }),
  search: (q: string) => api<CatalogSearch>(`/catalog/search?${query({ q, limit: 10 })}`, { auth: false }),
  slots: (serviceId: string, wardId: number, date: string, quantity?: number) =>
    api<ServiceSlots>(`/catalog/services/${serviceId}/slots?${query({ wardId, date, quantity })}`, { auth: false }),
  providers: (q: ProviderSearchQuery, cursor?: string) =>
    api<ProviderSearchResult>(`/providers/search?${query({
      serviceId: q.serviceId, wardId: q.wardId, slotStartUtc: q.slotStartUtc, slotEndUtc: q.slotEndUtc,
      quantity: q.quantity, type: q.type, minRating: q.minRating, badges: q.badges?.join(','), sort: q.sort,
      limit: 20, cursor,
    })}`, { auth: false }),
  provider: (providerId: string) => api<PublicProfile>(`/providers/${providerId}`, { auth: false }),
  freeSlots: (providerId: string, serviceId: string, wardId: number, from: string, to: string, quantity?: number) =>
    api<{ items: { slotStartUtc: string; slotEndUtc: string }[] }>(
      `/providers/${providerId}/availability?${query({ serviceId, wardId, from, to, quantity, limit: 5 })}`,
      { auth: false }),
}
