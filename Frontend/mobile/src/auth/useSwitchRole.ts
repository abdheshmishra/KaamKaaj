import { useMutation, useQueryClient } from '@tanstack/react-query'
import { router, type Href } from 'expo-router'
import { accountApi, type RoleId } from '../api/account'
import { session } from '../api/session'
import { finishSignIn } from './afterSignIn'
import { meKey } from './useMe'

/**
 * Switch the active role (`PUT /auth/me/active-role`): the API sends new tokens for that role; everything cached was
 * for the old role, so it is dropped before going to the new role's home (and then to `then`, if given).
 */
export function useSwitchRole() {
  const queryClient = useQueryClient()
  return useMutation({
    meta: { blocking: 'mobile.busy.switching' },
    mutationFn: async ({ role }: { role: RoleId; then?: Href }) => {
      const tokens = await accountApi.switchRole(role)
      await session.signIn(tokens.accessToken, tokens.accessTokenExpiresAtUtc, tokens.refreshToken)
      queryClient.clear()
      return queryClient.fetchQuery({ queryKey: meKey, queryFn: accountApi.me })
    },
    onSuccess: (me, { then }) => {
      finishSignIn(me)
      if (then) router.push(then)
    },
  })
}
