import { ChevronDown, Check } from 'lucide-react-native'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { FlatList, Modal, Pressable, StyleSheet, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'

/** A field that opens a list to pick one option (district, ward, sort order). */
export function SelectField({ label, value, options, onChange, placeholder, disabled, error, testID }: {
  label: string
  value: string | undefined
  options: { value: string; label: string }[]
  onChange: (value: string) => void
  placeholder?: string
  disabled?: boolean
  error?: string
  testID?: string
}) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)
  const chosen = options.find((o) => o.value === value)
  return (
    <View style={styles.field}>
      <AppText variant="small" style={{ fontWeight: '600' }}>{label}</AppText>
      <Pressable accessibilityRole="button" accessibilityLabel={`${label}: ${chosen?.label ?? placeholder ?? t('addresses.choose')}`}
        accessibilityHint={error} accessibilityState={{ disabled }} disabled={disabled} onPress={() => setOpen(true)}
        testID={testID} style={[styles.box, error ? styles.boxError : null, disabled && styles.off]}>
        <AppText style={styles.value} tone={chosen ? 'default' : 'muted'}>{chosen?.label ?? placeholder ?? t('addresses.choose')}</AppText>
        <ChevronDown color={color.textMuted} size={20} />
      </Pressable>
      {error && <AppText variant="small" tone="danger">{error}</AppText>}
      <Modal visible={open} animationType="slide" transparent onRequestClose={() => setOpen(false)}>
        <Pressable style={styles.shade} onPress={() => setOpen(false)} accessibilityLabel={t('common.cancel')} />
        <SafeAreaView edges={['bottom']} style={styles.sheet}>
          <AppText variant="h2" style={styles.sheetTitle}>{label}</AppText>
          <FlatList data={options} keyExtractor={(o) => o.value} style={{ maxHeight: 420 }}
            renderItem={({ item }) => (
              <Pressable accessibilityRole="radio" accessibilityState={{ selected: item.value === value }}
                testID={testID ? `${testID}-${item.value}` : undefined}
                onPress={() => { onChange(item.value); setOpen(false) }} style={styles.option}>
                <AppText style={styles.value}>{item.label}</AppText>
                {item.value === value && <Check color={color.primary} size={20} />}
              </Pressable>
            )} />
        </SafeAreaView>
      </Modal>
    </View>
  )
}

const styles = StyleSheet.create({
  field: { gap: space[1] },
  box: { flexDirection: 'row', alignItems: 'center', minHeight: touchTarget + 4, borderWidth: 1, borderColor: color.borderStrong,
    borderRadius: radius.sm, backgroundColor: color.surface, paddingHorizontal: space[3], gap: space[2] },
  boxError: { borderColor: color.danger, borderWidth: 2 },
  off: { opacity: 0.55 },
  value: { flex: 1 },
  shade: { flex: 1, backgroundColor: 'rgba(15, 23, 42, 0.4)' },
  sheet: { backgroundColor: color.surface, borderTopLeftRadius: radius.lg, borderTopRightRadius: radius.lg, paddingBottom: space[4] },
  sheetTitle: { padding: space[4] },
  option: { flexDirection: 'row', alignItems: 'center', minHeight: touchTarget + 4, paddingHorizontal: space[4],
    borderTopWidth: 1, borderTopColor: color.border },
})
