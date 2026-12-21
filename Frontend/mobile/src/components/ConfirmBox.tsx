import { StyleSheet, View } from 'react-native'
import { useTranslation } from 'react-i18next'
import { color, radius, space } from '../theme'
import { AppText } from './AppText'
import { Button } from './Button'

/** "Are you sure?" in place, before an action that sends or deletes something. */
export function ConfirmBox({ message, confirmLabel, onConfirm, onCancel, busy, danger }: {
  message: string
  confirmLabel: string
  onConfirm: () => void
  onCancel: () => void
  busy?: boolean
  danger?: boolean
}) {
  const { t } = useTranslation()
  return (
    <View style={styles.box} accessibilityRole="alert">
      <AppText variant="bodyStrong">{message}</AppText>
      <Button label={confirmLabel} variant={danger ? 'danger' : 'primary'} busy={busy} onPress={onConfirm} testID="confirm-yes" />
      <Button label={t('common.cancel')} variant="secondary" disabled={busy} onPress={onCancel} />
    </View>
  )
}

const styles = StyleSheet.create({
  box: { gap: space[3], padding: space[4], borderRadius: radius.md, borderWidth: 2, borderColor: color.primary,
    backgroundColor: color.primarySubtle },
})
