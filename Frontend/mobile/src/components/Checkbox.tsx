import { Pressable, StyleSheet, View } from 'react-native'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'

/** A tick box with its label; the whole row is the touch target. */
export function Checkbox({ label, checked, onChange, disabled, testID }: {
  label: string; checked: boolean; onChange: (checked: boolean) => void; disabled?: boolean; testID?: string
}) {
  return (
    <Pressable accessibilityRole="checkbox" accessibilityState={{ checked, disabled }} disabled={disabled}
      onPress={() => onChange(!checked)} style={[styles.row, disabled && styles.off]} testID={testID}>
      <View style={[styles.box, checked && styles.checked]}>
        {checked && <AppText variant="small" tone="onPrimary">✓</AppText>}
      </View>
      <AppText style={styles.label}>{label}</AppText>
    </Pressable>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: space[3], minHeight: touchTarget },
  box: { width: 24, height: 24, borderRadius: radius.sm, borderWidth: 2, borderColor: color.borderStrong,
    alignItems: 'center', justifyContent: 'center', backgroundColor: color.surface },
  checked: { backgroundColor: color.primary, borderColor: color.primary },
  label: { flex: 1 },
  off: { opacity: 0.7 },
})
