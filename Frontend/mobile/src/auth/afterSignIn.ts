import { router, type Href } from 'expo-router'
import { isProviderRole, type Me } from '../api/account'
import { variant } from '../api/config'
import { signInReturn } from '../booking/draft'

/** Where a signed-in person goes next: finish the profile first, then their app's home. */
export function homeFor(me: Me): Href {
  if (me.status === 'Suspended' || me.status === 'Deactivated') return '/account-status'
  if (!me.profileComplete) return '/complete-profile'
  if (variant === 'provider') return isProviderRole(me.activeRole) ? '/(provider)' : '/not-provider'
  return '/(customer)'
}

/**
 * Ends sign-in: clears the sign-in screens and opens the home of the app, then (for a customer with a finished
 * profile) the screen sign-in interrupted, e.g. review and send for a booking chosen while signed out.
 */
export function finishSignIn(me: Me) {
  const home = homeFor(me)
  router.dismissAll()
  router.replace(home)
  if (home === '/(customer)') {
    const back = signInReturn.take()
    if (back) router.push(back)
  }
}
