import type { Href } from 'expo-router'

/**
 * The booking being put together (C-05 → C-06 → C-07 → C-08). Kept in memory while the app is open, so it survives
 * signing in on the way; nothing is sent to the server until the booking is confirmed.
 */
export interface BookingDraft {
  serviceId: string
  wardId: number
  addressId?: string
  date: string
  slotStartUtc: string
  slotEndUtc: string
  quantity?: number
  description?: string
  photos?: { uploadId: string; name: string; uri: string }[]
  providerId?: string
}

let draft: BookingDraft | null = null

export const bookingDraft = {
  get: (serviceId?: string): BookingDraft | null => (serviceId === undefined || draft?.serviceId === serviceId ? draft : null),
  set: (next: BookingDraft) => { draft = next },
  update: (patch: Partial<BookingDraft>): BookingDraft | null => {
    if (!draft) return null
    draft = { ...draft, ...patch }
    return draft
  },
  clear: () => { draft = null },
}

/** Where to go after signing in, when sign-in interrupted something (choosing a provider while signed out). */
let afterSignIn: Href | null = null

export const signInReturn = {
  set: (href: Href | null) => { afterSignIn = href },
  take: (): Href | null => {
    const href = afterSignIn
    afterSignIn = null
    return href
  },
}

/** An address just added from a booking screen, so that screen can select it when it shows again. */
let justAdded: string | null = null

export const newAddress = {
  set: (addressId: string) => { justAdded = addressId },
  take: (): string | null => {
    const id = justAdded
    justAdded = null
    return id
  },
}
