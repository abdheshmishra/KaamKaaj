import { Pressable, ScrollView, StyleSheet, View } from 'react-native'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'

export interface ChoiceOption {
  value: string
  label: string
  detail?: string
  disabled?: boolean
}

/** A list of radio rows with a title and an optional second line (addresses, payment). */
export function ChoiceList({ label, options, value, onChange, testID, hideLabel }: {
  label?: string
  /** The label is read out but not shown (the card already has a heading). */
  hideLabel?: boolean
  options: ChoiceOption[]
  value: string | undefined
  onChange: (value: string) => void
  testID?: string
}) {
  return (
    <View accessibilityRole="radiogroup" accessibilityLabel={label} style={styles.list} testID={testID}>
      {label && !hideLabel && <AppText variant="bodyStrong">{label}</AppText>}
      {options.map((o) => {
        const selected = o.value === value
        return (
          <Pressable key={o.value} accessibilityRole="radio" accessibilityState={{ selected, disabled: o.disabled }}
            disabled={o.disabled} onPress={() => onChange(o.value)} testID={testID ? `${testID}-${o.value}` : undefined}
            style={[styles.row, selected && styles.rowSelected, o.disabled && styles.off]}>
            <View style={[styles.dot, selected && styles.dotSelected]}>{selected && <View style={styles.dotInner} />}</View>
            <View style={styles.text}>
              <AppText variant="bodyStrong">{o.label}</AppText>
              {o.detail && <AppText variant="small" tone="muted">{o.detail}</AppText>}
            </View>
          </Pressable>
        )
      })}
    </View>
  )
}

/** A row of chips that scrolls sideways (days), or wraps (times). */
export function Chips({ label, options, value, onChange, wrap, testID }: {
  label: string
  options: ChoiceOption[]
  value: string | undefined
  onChange: (value: string) => void
  wrap?: boolean
  testID?: string
}) {
  const chips = options.map((o) => {
    const selected = o.value === value
    return (
      <Pressable key={o.value} accessibilityRole="radio" accessibilityState={{ selected, disabled: o.disabled }}
        accessibilityLabel={o.detail ? `${o.label}, ${o.detail}` : o.label}
        disabled={o.disabled} onPress={() => onChange(o.value)} testID={testID ? `${testID}-${o.value}` : undefined}
        style={[styles.chip, wrap && styles.chipGrid, selected && styles.chipSelected, o.disabled && styles.chipOff]}>
        <AppText variant="small" style={{ fontWeight: '600' }} tone={selected ? 'onPrimary' : o.disabled ? 'muted' : 'default'}>{o.label}</AppText>
        {o.detail && <AppText variant="caption" tone={selected ? 'onPrimary' : 'muted'}>{o.detail}</AppText>}
      </Pressable>
    )
  })
  return wrap
    ? <View accessibilityRole="radiogroup" accessibilityLabel={label} style={styles.wrap}>{chips}</View>
    : (
      <ScrollView horizontal showsHorizontalScrollIndicator={false} accessibilityRole="radiogroup" accessibilityLabel={label}
        contentContainerStyle={styles.scroll}>
        {chips}
      </ScrollView>
    )
}

const styles = StyleSheet.create({
  list: { gap: space[2] },
  row: { flexDirection: 'row', alignItems: 'center', gap: space[3], minHeight: touchTarget + 8, padding: space[3],
    borderRadius: radius.md, borderWidth: 1, borderColor: color.border, backgroundColor: color.surface },
  rowSelected: { borderColor: color.primary, borderWidth: 2, backgroundColor: color.primarySubtle },
  off: { opacity: 0.55 },
  dot: { width: 22, height: 22, borderRadius: 11, borderWidth: 2, borderColor: color.borderStrong, alignItems: 'center', justifyContent: 'center' },
  dotSelected: { borderColor: color.primary },
  dotInner: { width: 10, height: 10, borderRadius: 5, backgroundColor: color.primary },
  text: { flex: 1, gap: 2 },
  scroll: { gap: space[2], paddingVertical: space[1] },
  wrap: { flexDirection: 'row', flexWrap: 'wrap', gap: space[2] },
  chip: { minHeight: touchTarget, minWidth: 76, paddingHorizontal: space[3], paddingVertical: space[2], borderRadius: radius.md,
    borderWidth: 1, borderColor: color.borderStrong, backgroundColor: color.surface, alignItems: 'center', justifyContent: 'center' },
  chipGrid: { width: '31.5%', minWidth: 0 },
  chipSelected: { backgroundColor: color.primary, borderColor: color.primary },
  chipOff: { backgroundColor: color.bg, borderStyle: 'dashed' },
})
