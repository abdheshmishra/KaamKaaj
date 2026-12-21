import { useTranslation } from 'react-i18next'
import { useSession } from '../../api/session'
import { AppText } from '../../components/AppText'
import { Screen } from '../../components/Screen'
import { SignInCard } from '../../components/SignInCard'

/** C-25 My bookings — the list comes in step 7.3. */
export default function Bookings() {
  const { t } = useTranslation()
  const state = useSession()
  return (
    <Screen title={t('bookings.title')}>
      {state.status === 'signedIn'
        ? <AppText tone="muted">{t('mobile.comingSoon')}</AppText>
        : <SignInCard message={t('signIn.reason.bookings')} />}
    </Screen>
  )
}
