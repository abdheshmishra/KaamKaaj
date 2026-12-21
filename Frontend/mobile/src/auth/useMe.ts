import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback } from 'react'
import { accountApi } from '../api/account'
import { session, useSession } from '../api/session'

export const meKey = ['me'] as const

/** Who is signed in and what they may do (`GET /auth/me`). Only asked while signed in. */
export function useMe() {
  const state = useSession()
  return useQuery({ queryKey: meKey, queryFn: accountApi.me, enabled: state.status === 'signedIn' })
}

/** Signs out of this phone: tells the API (best effort), forgets both tokens and every cached answer. */
export function useSignOut() {
  const queryClient = useQueryClient()
  return useCallback(async () => {
    try {
      await accountApi.logout()
    } catch {
      // Offline or already signed out: the sign-in still ends on this phone now.
    }
    await session.signOut()
    queryClient.clear()
  }, [queryClient])
}
