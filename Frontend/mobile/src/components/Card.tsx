import { StyleSheet, View, type ViewProps } from 'react-native'
import { color, elevation1, radius, space } from '../theme'

/** A white card with the soft indigo shadow (design system §2.3). */
export function Card({ style, ...rest }: ViewProps) {
  return <View style={[styles.card, elevation1, style]} {...rest} />
}

const styles = StyleSheet.create({
  card: { backgroundColor: color.surface, borderRadius: radius.md, borderWidth: 1, borderColor: color.border,
    padding: space[4], gap: space[2] },
})
