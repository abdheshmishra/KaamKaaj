import { useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import { flash, jobFlashKey, type JobFlash } from '../lib/flash'
import { jobKey } from './queryKeys'

/** After a step: refresh the job and the lists, then go back to the job with a one-time message. */
export function useBackToJob() {
  const queryClient = useQueryClient()
  return async (bookingId: string, message: JobFlash) => {
    await queryClient.invalidateQueries({ queryKey: jobKey(bookingId) })
    void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
    flash.set(jobFlashKey(bookingId), message)
    router.back()
  }
}
