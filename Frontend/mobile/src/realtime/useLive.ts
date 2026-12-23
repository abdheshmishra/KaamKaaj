import { useEffect } from 'react'
import { watchBooking } from './live'

/** Follows one booking's changes while its screen is open. */
export function useWatchBooking(bookingId: string | undefined) {
  useEffect(() => (bookingId ? watchBooking(bookingId) : undefined), [bookingId])
}
