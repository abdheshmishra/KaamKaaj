import { router } from 'expo-router'
import { session } from '../api/session'
import { bookingDraft, signInReturn } from './draft'

/** Keeps the chosen provider and goes to review and send (C-08); signs in first if needed, then comes back. */
export function chooseProvider(providerId: string) {
  bookingDraft.update({ providerId })
  if (session.get().status === 'signedIn') {
    router.push('/book/confirm')
  } else {
    signInReturn.set('/book/confirm')
    router.push('/sign-in')
  }
}
