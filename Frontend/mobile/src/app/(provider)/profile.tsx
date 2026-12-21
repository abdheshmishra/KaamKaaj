import { useTranslation } from 'react-i18next'
import { AppText } from '../../components/AppText'
import { Screen } from '../../components/Screen'

/** Provider profile and settings — step 7.5. */
export default function Profile() {
  const { t } = useTranslation()
  return (
    <Screen title={t('nav.profile')}>
      <AppText tone="muted">{t('mobile.comingSoon')}</AppText>
    </Screen>
  )
}
