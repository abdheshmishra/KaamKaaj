/**
 * One-time messages for the screen we go back to ("Booking cancelled", "Thanks for your review"). The next screen
 * takes it once, so going back to it later doesn't repeat it.
 */
const messages = new Map<string, unknown>()

export const flash = {
  set: (key: string, value: unknown) => void messages.set(key, value),
  take: <T,>(key: string): T | undefined => {
    const value = messages.get(key) as T | undefined
    messages.delete(key)
    return value
  },
}

/** What a booking step tells the booking screen when it goes back to it. */
export interface BookingFlash {
  sentTo?: string; cancelled?: boolean; confirmed?: boolean; reported?: string; priceApproved?: string; priceRejected?: string; reviewed?: boolean
}
export const bookingFlashKey = (id: string) => `booking:${id}`
export const requestSentKey = (id: string) => `request:${id}`
export const caseFlashKey = (id: string) => `case:${id}`

/** What a job step tells the provider's job screen: a done-step key (`jobs.done.*`, accepted, withdrawn…) or a price sent. */
export interface JobFlash { note?: string; caseNumber?: string; sent?: number }
export const jobFlashKey = (id: string) => `job:${id}`
export const workRequestFlashKey = (id: string) => `work-request:${id}`
