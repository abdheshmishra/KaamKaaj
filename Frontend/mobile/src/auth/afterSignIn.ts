import type { Href } from 'expo-router'
import { isProviderRole, type Me } from '../api/account'
import { variant } from '../api/config'

/** Where a signed-in person goes next: finish the profile first, then their app's home. */
export function homeFor(me: Me): Href {
  if (!me.profileComplete) return '/complete-profile'
  if (variant === 'provider') return isProviderRole(me.activeRole) ? '/(provider)' : '/not-provider'
  return '/(customer)'
}
