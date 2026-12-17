import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { accountApi, type RoleId } from '../api/account'
import { session } from '../api/session'
import { isProviderRole } from '../api/work'
import { meKey } from './useMe'

/** A role, or a role and the page to open after switching. */
export type SwitchTo = RoleId | { role: RoleId; to: string }

/**
 * A-04: switches the active role in the same session. Cached answers belong to the old role, so they are dropped;
 * provider roles open provider mode (/work), Customer opens the customer home, unless a page is given.
 */
export function useSwitchRole() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  return useMutation({
    mutationFn: (target: SwitchTo) => accountApi.switchRole(typeof target === 'string' ? target : target.role),
    onSuccess: async (tokens, target) => {
      const role = typeof target === 'string' ? target : target.role
      session.signIn(tokens.accessToken ?? '', tokens.accessTokenExpiresAtUtc)
      queryClient.clear()
      await queryClient.fetchQuery({ queryKey: meKey, queryFn: accountApi.me })
      void navigate(typeof target === 'string' ? (isProviderRole(role) ? '/work' : '/') : target.to, { replace: true })
    },
  })
}
