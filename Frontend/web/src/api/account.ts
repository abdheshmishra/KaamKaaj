import { api, apiWithEtag, newIdempotencyKey } from './client'
import type { Schemas } from './types'

/**
 * Sign-in, profile, address and area calls (API_AUTH_CATALOG_PROVIDERS). Shapes follow the backend records; they are
 * written out here because the generated types mark every field optional.
 */
export type RoleId = Schemas['RoleId']
export type UserStatus = Schemas['UserStatus']

export interface OtpSent {
  expiresAtUtc: string
  resendAvailableAtUtc: string
  codeLength: number
}

export interface Me {
  userId: string
  phone: string | null
  fullName: string | null
  preferredLanguage: string
  status: UserStatus
  profileComplete: boolean
  terms: { requiredVersions: Record<string, string>; acceptanceRequired: boolean; ageConfirmed18: boolean }
  restriction: { reason?: string | null; since?: string | null } | null
  roles: { role: RoleId }[]
  activeRole: RoleId
}

export interface Profile {
  userId: string
  fullName: string | null
  email: string | null
  phone: string | null
  preferredLanguage: string
  status: UserStatus
}

export interface ProfileInput {
  fullName: string
  email: string | null
  preferredLanguage: string
}

export interface Address {
  addressId: string
  label: string
  ward: {
    wardId: number
    wardNo: number
    municipality: { municipalityId: number; name: string }
    district: { districtId: number; name: string }
    isEnabled: boolean
  }
  streetLandmark: string
  latitude: number | null
  longitude: number | null
  hasPin: boolean
  isDefault: boolean
  etag: string
}

export interface AddressInput {
  label: string
  wardId: number
  streetLandmark: string
  /** Optional map pin (D-102): both or neither. */
  latitude: number | null
  longitude: number | null
  isDefault: boolean
}

export type GeoLevel = 'Province' | 'District' | 'Municipality' | 'Ward'

export interface GeoArea {
  id: number
  name: string
  nameEn: string
  wardNo?: number
  isEnabled?: boolean
}

export interface SignedInDevice {
  sessionId: string
  app: Schemas['ClientApp']
  deviceName: string | null
  platform: string | null
  createdAtUtc: string
  lastSeenAtUtc: string
  isCurrent: boolean
}

const deviceIdKey = 'wm.deviceId'

/** A random id for this browser, so the API can rate-limit codes per device. Not secret. */
export function deviceId(): string {
  try {
    let id = localStorage.getItem(deviceIdKey)
    if (!id) {
      id = crypto.randomUUID()
      localStorage.setItem(deviceIdKey, id)
    }
    return id
  } catch {
    return 'web-no-storage'
  }
}

function deviceName(): string {
  const agent = navigator.userAgent
  const browser = /Edg\//.test(agent) ? 'Edge' : /Firefox\//.test(agent) ? 'Firefox'
    : /Chrome\//.test(agent) ? 'Chrome' : /Safari\//.test(agent) ? 'Safari' : 'Browser'
  return `${browser} (web)`
}

export const accountApi = {
  sendCode: (phone: string) =>
    api<OtpSent>('/auth/send-otp', {
      method: 'POST', auth: false, body: { purpose: 'Login', phone, deviceId: deviceId() },
    }),

  verifyCode: (phone: string, code: string) =>
    api<Schemas['TokenBundle']>('/auth/verify-otp', {
      method: 'POST',
      auth: false,
      body: {
        purpose: 'Login', phone, code, app: 'CustomerWeb', deviceName: deviceName(), platform: 'web',
        deviceId: deviceId(),
      },
    }),

  me: () => api<Me>('/auth/me'),

  logout: () => api<void>('/auth/logout', { method: 'POST' }),

  /** A-04: same session, new tokens for the chosen role (the refresh cookie turns over too). */
  switchRole: (role: RoleId) =>
    api<Schemas['TokenBundle']>('/auth/me/active-role', { method: 'PUT', body: { role } }),

  profile: () => apiWithEtag<Profile>('/me/profile'),

  saveProfile: (input: ProfileInput, etag: string | null) =>
    api<Profile>('/me/profile', { method: 'PUT', body: input, ifMatch: etag ?? undefined }),

  acceptTerms: (requiredVersions: Record<string, string>) =>
    api<unknown>('/me/terms-acceptances', {
      method: 'POST',
      idempotencyKey: newIdempotencyKey(),
      body: {
        acceptances: Object.entries(requiredVersions)
          .map(([documentType, documentVersion]) => ({ documentType, documentVersion })),
        ageConfirmed18: true,
      },
    }),

  devices: () => api<{ items: SignedInDevice[] }>('/auth/sessions'),

  signOutDevice: (sessionId: string) =>
    api<void>(`/auth/sessions/${sessionId}/revoke`, { method: 'POST', idempotencyKey: newIdempotencyKey() }),

  addresses: () => api<{ items: Address[] }>('/me/addresses'),

  address: (id: string) => api<Address>(`/me/addresses/${id}`),

  addAddress: (input: AddressInput, idempotencyKey: string) =>
    api<Address>('/me/addresses', { method: 'POST', body: input, idempotencyKey }),

  updateAddress: (id: string, input: AddressInput, etag: string) =>
    api<Address>(`/me/addresses/${id}`, { method: 'PUT', body: input, ifMatch: `"${etag}"` }),

  deleteAddress: (id: string) => api<void>(`/me/addresses/${id}`, { method: 'DELETE' }),

  /** `all`: every area, also those not open for bookings (home address, ID issue district). */
  areas: (level: GeoLevel, parentId?: number, all = false) =>
    api<{ items: GeoArea[] }>(
      `/geo/areas?level=${level}${parentId === undefined ? '' : `&parentId=${parentId}`}&enabledOnly=${!all}`,
      { auth: false },
    ),
}
