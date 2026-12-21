import { useTranslation } from 'react-i18next'
import { AppText } from '../../components/AppText'
import { Screen } from '../../components/Screen'

/** P-10 job lists — step 7.4. */
export default function Jobs() {
  const { t } = useTranslation()
  return (
    <Screen title={t('work.jobsTitle')}>
      <AppText tone="muted">{t('mobile.comingSoon')}</AppText>
    </Screen>
  )
}
