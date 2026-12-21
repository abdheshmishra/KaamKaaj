import Constants from 'expo-constants'
import { Platform } from 'react-native'
import { storage } from '../lib/storage'
import { api, apiWithEtag, newIdempotencyKey, type TokenBundle } from './client'
import { clientApp } from './config'

export type RoleId = 'Customer' | 'IndividualWorker' | 'CompanyAdmin' | 'CompanyMember' | 'Admin' | 'SupportAgent'
export type UserStatus = 'PendingProfile' | 'Active' | 'Restricted' | 'Suspended' | 'Deactivated'

export const providerRoles = ['IndividualWorker', 'CompanyAdmin', 'CompanyMember'] as const
export type ProviderRole = (typeof providerRoles)[number]
export const isProviderRole = (role: string | undefined | null): role is ProviderRole =>
  !!role && (providerRoles as readonly string[]).includes(role)

export interface OtpSent {
  expiresAtUtc: string
  resendAvailableAtUtc: string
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

const deviceIdKey = 'wm.deviceId'

/** A random id for this install, so the API can limit codes per device. Not secret. */
async function deviceId(): Promise<string> {
  let id = await storage.get(deviceIdKey).catch(() => null)
  if (!id) {
    id = newIdempotencyKey()
    await storage.set(deviceIdKey, id).catch(() => undefined)
  }
  return id
}

function deviceName(): string {
  const model = Constants.deviceName
  const os = Platform.OS === 'ios' ? 'iPhone' : Platform.OS === 'android' ? 'Android' : 'Browser'
  return (model ? `${model} (${os} app)` : `${os} app`).slice(0, 100)
}

export const accountApi = {
  sendCode: async (phone: string) =>
    api<OtpSent>('/auth/send-otp', {
      method: 'POST', auth: false, body: { purpose: 'Login', phone, deviceId: await deviceId() },
    }),

  verifyCode: async (phone: string, code: string) =>
    api<TokenBundle>('/auth/verify-otp', {
      method: 'POST',
      auth: false,
      body: {
        purpose: 'Login', phone, code, app: clientApp, deviceName: deviceName(),
        platform: Platform.OS === 'ios' || Platform.OS === 'android' ? Platform.OS : 'web', deviceId: await deviceId(),
      },
    }),

  me: () => api<Me>('/auth/me'),

  logout: () => api<void>('/auth/logout', { method: 'POST' }),

  switchRole: (role: RoleId) => api<TokenBundle>('/auth/me/active-role', { method: 'PUT', body: { role } }),

  profile: () => apiWithEtag<Profile>('/me/profile'),

  saveProfile: (input: { fullName: string; email: string | null; preferredLanguage: string }, etag: string | null) =>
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
}
