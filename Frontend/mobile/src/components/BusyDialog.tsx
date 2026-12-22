import { useMutationState } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ActivityIndicator, Modal, StyleSheet, View } from 'react-native'
import { color, elevation1, radius, space } from '../theme'
import { AppText } from './AppText'
import { ProgressBar } from './ProgressBar'

/**
 * "Please wait" over the whole app while an action that must not be interrupted is going to the server (sending a
 * booking, accepting a job, sending the application …): the screen can't be tapped twice or left half-way. Actions
 * opt in with `meta: { blocking: '<text key>' }` on their mutation. Shown only after a short moment, so quick
 * saves don't flash.
 */
export function BusyDialog() {
  const { t } = useTranslation()
  const pending = useMutationState({
    filters: { status: 'pending', predicate: (m) => typeof m.meta?.blocking === 'string' },
    select: (m) => m.meta?.blocking as string,
  })
  const message = pending.at(-1)
  const [visible, setVisible] = useState(false)
  useEffect(() => {
    if (!message) {
      const hide = setTimeout(() => setVisible(false), 0)
      return () => clearTimeout(hide)
    }
    const show = setTimeout(() => setVisible(true), 350)
    return () => clearTimeout(show)
  }, [message])
  const open = visible && !!message
  return (
    <Modal transparent visible={open} animationType="fade" statusBarTranslucent onRequestClose={() => undefined}>
      <View style={styles.backdrop}>
        <View style={[styles.card, elevation1]} accessibilityRole="alert" accessibilityLiveRegion="polite" testID="busy-dialog">
          <ActivityIndicator size="large" color={color.primary} />
          <AppText variant="bodyStrong" style={{ textAlign: 'center' }}>{t(message ?? 'mobile.busy.saving')}</AppText>
          <AppText variant="small" tone="muted" style={{ textAlign: 'center' }}>{t('mobile.busy.keepOpen')}</AppText>
          <ProgressBar label={t(message ?? 'mobile.busy.saving')} />
        </View>
      </View>
    </Modal>
  )
}

const styles = StyleSheet.create({
  backdrop: { flex: 1, backgroundColor: 'rgba(20, 26, 46, 0.45)', alignItems: 'center', justifyContent: 'center', padding: space[6] },
  card: { backgroundColor: color.surface, borderRadius: radius.lg, padding: space[6], gap: space[3], alignItems: 'center',
    width: '100%', maxWidth: 340 },
})
