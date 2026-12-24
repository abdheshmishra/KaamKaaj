import { useQuery } from '@tanstack/react-query'
import { auth } from '../api/endpoints'
import { useSession } from '../api/session'

export const meKey = ['me'] as const

/** The signed-in staff member (name, role, permissions). Loaded once per sign-in. */
export function useMe() {
  const session = useSession()
  return useQuery({ queryKey: meKey, queryFn: auth.me, enabled: session.status === 'signedIn', staleTime: 5 * 60_000 })
}

export function usePermissions(): Set<string> {
  const me = useMe()
  return new Set(me.data?.permissions ?? [])
}

export function useCan(permission: string): boolean {
  return usePermissions().has(permission)
}
