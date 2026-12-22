import { Pressable, StyleSheet, View } from 'react-native'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'

/** Tabs inside a screen (Upcoming · Past · Cancelled). */
export function Segments<T extends string>({ label, options, value, onChange, testID }: {
  label: string
  options: { value: T; label: string }[]
  value: T
  onChange: (value: T) => void
  testID?: string
}) {
  return (
    <View accessibilityRole="tablist" accessibilityLabel={label} style={styles.bar}>
      {options.map((o) => {
        const selected = o.value === value
        return (
          <Pressable key={o.value} accessibilityRole="tab" accessibilityState={{ selected }} onPress={() => onChange(o.value)}
            style={[styles.tab, selected && styles.selected]} testID={testID ? `${testID}-${o.value}` : undefined}>
            <AppText variant="small" style={{ fontWeight: '600' }} tone={selected ? 'onPrimary' : 'default'} numberOfLines={1}>{o.label}</AppText>
          </Pressable>
        )
      })}
    </View>
  )
}

const styles = StyleSheet.create({
  bar: { flexDirection: 'row', backgroundColor: color.surface, borderRadius: radius.full, borderWidth: 1,
    borderColor: color.border, padding: 3, gap: 3 },
  tab: { flex: 1, minHeight: touchTarget - 6, borderRadius: radius.full, alignItems: 'center', justifyContent: 'center',
    paddingHorizontal: space[2] },
  selected: { backgroundColor: color.primary },
})
