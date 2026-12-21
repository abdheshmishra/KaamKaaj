import { useTranslation } from 'react-i18next'
import { useMe } from '../../auth/useMe'
import { AppText } from '../../components/AppText'
import { BrandBand } from '../../components/BrandBand'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { ErrorState, LoadingState } from '../../components/States'

/** P-10 provider home. Duty status, counts and today's jobs come in step 7.4. */
export default function ProviderHome() {
  const { t } = useTranslation()
  const me = useMe()
  if (me.isError) return <Screen><ErrorState error={me.error} onRetry={() => void me.refetch()} /></Screen>
  if (!me.data) return <Screen><LoadingState /></Screen>
  const firstName = me.data.fullName?.split(' ')[0] ?? ''
  return (
    <Screen onRefresh={() => void me.refetch()} refreshing={me.isRefetching}>
      <BrandBand>
        <AppText variant="caption" tone="onPrimary">{t('work.kicker').toUpperCase()}</AppText>
        <AppText variant="display" tone="onPrimary">{t('home.greeting', { name: firstName })}</AppText>
        <AppText tone="onPrimary">{t(`roles.about.${me.data.activeRole}`)}</AppText>
      </BrandBand>
      <Card>
        <AppText tone="muted">{t('mobile.comingSoon')}</AppText>
      </Card>
    </Screen>
  )
}
