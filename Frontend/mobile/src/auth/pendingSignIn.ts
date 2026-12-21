/**
 * The phone number between the "number" and "code" screens. Kept in memory, not in the route, so it never shows in
 * a link (A-01).
 */
export interface PendingSignIn {
  phone: string
  expiresAtUtc: string
  resendAvailableAtUtc: string
}

let pending: PendingSignIn | null = null

export const pendingSignIn = {
  get: () => pending,
  set: (value: PendingSignIn | null) => {
    pending = value
  },
}
