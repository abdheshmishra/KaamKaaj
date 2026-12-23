import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { openLive, watchBooking } from './live'

/** Keeps the live connection open while this shell is on screen (signed in only). */
export function useLiveUpdates() {
  const queryClient = useQueryClient()
  useEffect(() => openLive(queryClient), [queryClient])
}

/** Follows one booking's changes while its page is open. */
export function useWatchBooking(bookingId: string | undefined) {
  useEffect(() => (bookingId ? watchBooking(bookingId) : undefined), [bookingId])
}
