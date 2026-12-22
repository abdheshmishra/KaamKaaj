import { useSyncExternalStore } from 'react'
import { storage } from '../lib/storage'

/**
 * The signed-in session in the app (API_CONTRACT §2, D-086): the access token lives in memory only; the refresh token
 * is kept in the phone's secure storage so the person stays signed in between app starts (30 days, rotated on every
 * use). Nothing about the session is written to plain storage.
 */
export type SessionState =
  | { status: 'unknown' } // Not yet checked (app just started).
  | { status: 'signedOut' }
  | { status: 'signedIn'; accessToken: string; expiresAtUtc: string }

export const refreshTokenKey = 'wm.refreshToken'

let state: SessionState = { status: 'unknown' }
const listeners = new Set<() => void>()

function publish(next: SessionState) {
  state = next
  listeners.forEach((listener) => listener())
}

export const session = {
  get: () => state,
  accessToken: () => (state.status === 'signedIn' ? state.accessToken : null),
  /** Signed in (or tokens renewed): the new refresh token replaces the old one in secure storage first. */
  signIn: async (accessToken: string, expiresAtUtc: string, refreshToken: string | null | undefined) => {
    if (refreshToken) await storage.set(refreshTokenKey, refreshToken)
    publish({ status: 'signedIn', accessToken, expiresAtUtc })
  },
  /** Signed out: forget both tokens. */
  signOut: async () => {
    publish({ status: 'signedOut' })
    await storage.remove(refreshTokenKey).catch(() => undefined)
  },
  /** Not signed in right now, but keep the stored refresh token (the API could not be reached). */
  offlineSignedOut: () => publish({ status: 'signedOut' }),
  storedRefreshToken: () => storage.get(refreshTokenKey),
  /** Resolves once the sign-in saved on the phone has been restored (or found missing) at app start. */
  settled: () => new Promise<void>((resolve) => {
    if (state.status !== 'unknown') { resolve(); return }
    const stop = session.subscribe(() => {
      if (state.status !== 'unknown') { stop(); resolve() }
    })
  }),
  subscribe: (listener: () => void) => {
    listeners.add(listener)
    return () => listeners.delete(listener)
  },
  /** Tests only. */
  reset: () => publish({ status: 'unknown' }),
}

export function useSession(): SessionState {
  return useSyncExternalStore(session.subscribe, session.get, session.get)
}
