import { Redirect, router } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { useSession } from '../api/session'
import { variant } from '../api/config'
import { useMe, useSignOut } from '../auth/useMe'
import { AppText } from '../components/AppText'
import { StatusChip, type Tone } from '../components/BookingParts'
import { Button } from '../components/Button'
import { Card } from '../components/Card'
import { Screen } from '../components/Screen'
import { ErrorState, LoadingState } from '../components/States'
import { space } from '../theme'

const tones: Record<'restricted' | 'suspended' | 'closed', Tone> = { restricted: 'warning', suspended: 'danger', closed: 'neutral' }

/**
 * A-06 Account restricted / suspended / closed, as on the web. The reason comes only from the server's user-safe
 * field (FR-TRS-002). A suspended or closed account opens here instead of the home screen.
 */
export default function AccountStatus() {
  const { t } = useTranslation()
  const session = useSession()
  const me = useMe()
  const signOut = useSignOut()

  if (session.status === 'signedOut') return <Redirect href="/welcome" />
  if (me.isError) return <Screen><ErrorState error={me.error} onRetry={() => void me.refetch()} /></Screen>
  if (!me.data) return <Screen><LoadingState /></Screen>
  const status = me.data.status
  if (status === 'Active' || status === 'PendingProfile') return <Redirect href="/" />
  const kind = status === 'Restricted' ? 'restricted' : status === 'Suspended' ? 'suspended' : 'closed'
  const allowed = kind === 'closed' ? [] : (t(`status.allowed.${kind}`, { returnObjects: true }) as string[])

  return (
    <Screen back={kind === 'restricted'} title={t(`status.title.${kind}`)}>
      <View style={styles.body} testID="account-status">
        <View style={styles.chip}><StatusChip tone={tones[kind]} label={t(`status.chip.${kind}`)} /></View>
        <AppText>{me.data.restriction?.reason ?? t('status.noReason')}</AppText>
        {allowed.length > 0 && (
          <Card>
            <AppText variant="h2">{t('status.canStillDo')}</AppText>
            {allowed.map((item) => <AppText key={item}>• {item}</AppText>)}
            <AppText tone="muted">{t('status.supportHours')}</AppText>
          </Card>
        )}
        {kind === 'restricted' && (
          <Button label={variant === 'provider' ? t('status.goToJobs') : t('status.goToBookings')}
            onPress={() => router.replace(variant === 'provider' ? '/(provider)/jobs' : '/(customer)/bookings')} testID="status-bookings" />
        )}
        <Button label={t('account.signOut')} variant="secondary" testID="status-sign-out"
          onPress={() => void signOut().then(() => router.replace('/welcome'))} />
      </View>
    </Screen>
  )
}

const styles = StyleSheet.create({
  body: { gap: space[3], paddingTop: space[3] },
  chip: { flexDirection: 'row' },
})
