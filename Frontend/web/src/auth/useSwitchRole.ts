import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { accountApi, type RoleId } from '../api/account'
import { session } from '../api/session'
import { isProviderRole } from '../api/work'
import { meKey } from './useMe'

/**
 * A-04: switches the active role in the same session. Cached answers belong to the old role, so they are dropped;
 * provider roles open provider mode (/work), Customer opens the customer home.
 */
export function useSwitchRole() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  return useMutation({
    mutationFn: (role: RoleId) => accountApi.switchRole(role),
    onSuccess: async (tokens, role) => {
      session.signIn(tokens.accessToken ?? '', tokens.accessTokenExpiresAtUtc)
      queryClient.clear()
      await queryClient.fetchQuery({ queryKey: meKey, queryFn: accountApi.me })
      void navigate(isProviderRole(role) ? '/work' : '/', { replace: true })
    },
  })
}
