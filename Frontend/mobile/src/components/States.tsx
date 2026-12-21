import { ActivityIndicator, StyleSheet, View } from 'react-native'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../api/client'
import { errorText } from '../lib/errorText'
import { color, radius, space } from '../theme'
import { AppText } from './AppText'
import { Button } from './Button'

/** Shown while a screen's data is on the way (design system §5.2). */
export function LoadingState() {
  const { t } = useTranslation()
  return (
    <View style={styles.center} accessibilityRole="progressbar" accessibilityLabel={t('state.loading')}>
      <ActivityIndicator size="large" color={color.primary} />
      <AppText tone="muted">{t('state.loading')}</AppText>
    </View>
  )
}

/** A failed load: what happened, the reference to quote to support, and "Try again". */
export function ErrorState({ error, onRetry }: { error: unknown; onRetry: () => void }) {
  const { t } = useTranslation()
  const traceId = error instanceof ApiError ? error.traceId : null
  const network = error instanceof ApiError && error.isNetwork
  return (
    <View style={styles.box} accessibilityRole="alert">
      <AppText variant="h2">{t('state.errorTitle')}</AppText>
      <AppText>{network ? t('errors.network') : errorText(t, error)}</AppText>
      {traceId && !network && (
        <AppText variant="small" tone="muted" selectable>{t('state.errorBody')} {traceId}</AppText>
      )}
      <Button label={t('state.retry')} variant="secondary" onPress={onRetry} />
    </View>
  )
}

/** An empty list: a short message and, where useful, the next thing to do. */
export function EmptyState({ message, action }: { message: string; action?: { label: string; onPress: () => void } }) {
  return (
    <View style={styles.box}>
      <AppText tone="muted">{message}</AppText>
      {action && <Button label={action.label} variant="secondary" onPress={action.onPress} />}
    </View>
  )
}

/** The connection is gone: data may be old and changes wait (design system §5.2). */
export function OfflineBanner() {
  const { t } = useTranslation()
  return (
    <View style={styles.offline} accessibilityRole="alert" accessibilityLiveRegion="polite">
      <AppText variant="small" style={{ color: color.warning }}>{t('state.offline')}</AppText>
    </View>
  )
}

const styles = StyleSheet.create({
  center: { paddingVertical: space[12], alignItems: 'center', gap: space[3] },
  box: { backgroundColor: color.surface, borderRadius: radius.md, borderWidth: 1, borderColor: color.border,
    padding: space[4], gap: space[3] },
  offline: { backgroundColor: color.warningSubtle, paddingHorizontal: space[4], paddingVertical: space[2] },
})
