import { useSyncExternalStore } from 'react'

/**
 * The signed-in session on the web (API_CONTRACT §auth): the access token lives in memory only and is lost on
 * reload; the refresh token is an HttpOnly cookie the browser sends to /api/v1/auth, never readable here.
 */
export type SessionState =
  | { status: 'unknown' } // Not yet checked (page just loaded).
  | { status: 'signedOut' }
  | { status: 'signedIn'; accessToken: string; expiresAtUtc: string }

let state: SessionState = { status: 'unknown' }
const listeners = new Set<() => void>()

function publish(next: SessionState) {
  state = next
  listeners.forEach((listener) => listener())
}

export const session = {
  get: () => state,
  accessToken: () => (state.status === 'signedIn' ? state.accessToken : null),
  signIn: (accessToken: string, expiresAtUtc: string) => publish({ status: 'signedIn', accessToken, expiresAtUtc }),
  signOut: () => publish({ status: 'signedOut' }),
  subscribe: (listener: () => void) => {
    listeners.add(listener)
    return () => listeners.delete(listener)
  },
  /** Tests only: forget everything. */
  reset: () => publish({ status: 'unknown' }),
}

export function useSession(): SessionState {
  return useSyncExternalStore(session.subscribe, session.get, session.get)
}
