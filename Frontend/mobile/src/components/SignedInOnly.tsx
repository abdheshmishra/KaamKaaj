import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { useSession } from '../api/session'
import { Screen } from './Screen'
import { SignInCard } from './SignInCard'
import { LoadingState } from './States'

/** Screens that belong to an account: wait while the sign-in is restored, offer sign-in when there is none. */
export function SignedInOnly({ children }: { children: ReactNode }) {
  const { t } = useTranslation()
  const status = useSession().status
  if (status === 'unknown') return <Screen back><LoadingState /></Screen>
  if (status === 'signedOut') return <Screen back><SignInCard message={t('account.signedOutCard')} /></Screen>
  return children
}
