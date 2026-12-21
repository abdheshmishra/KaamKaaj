import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'

export interface ButtonProps {
  label: string
  onPress: () => void
  variant?: 'primary' | 'secondary' | 'danger' | 'link'
  disabled?: boolean
  busy?: boolean
  testID?: string
}

/** Primary, secondary, danger and link buttons (design system §3); at least 44 px tall. */
export function Button({ label, onPress, variant = 'primary', disabled, busy, testID }: ButtonProps) {
  const off = disabled || busy
  const link = variant === 'link'
  return (
    <Pressable accessibilityRole="button" accessibilityState={{ disabled: off, busy }} disabled={off}
      onPress={onPress} testID={testID} hitSlop={link ? 8 : 0}
      style={({ pressed }) => [link ? styles.link : styles.base, !link && styles[variant],
        pressed && !link && (variant === 'primary' ? styles.primaryPressed : styles.pressed), off && styles.off]}>
      <View style={styles.row}>
        {busy && <ActivityIndicator color={variant === 'primary' || variant === 'danger' ? color.onPrimary : color.primary} />}
        <AppText variant="bodyStrong" style={link && styles.linkText}
          tone={variant === 'primary' || variant === 'danger' ? 'onPrimary' : 'primary'}>{label}</AppText>
      </View>
    </Pressable>
  )
}

const styles = StyleSheet.create({
  base: { minHeight: touchTarget + 4, borderRadius: radius.md, paddingHorizontal: space[5], justifyContent: 'center', alignItems: 'center' },
  primary: { backgroundColor: color.primary },
  primaryPressed: { backgroundColor: color.primaryHover },
  secondary: { backgroundColor: color.surface, borderWidth: 1, borderColor: color.borderStrong },
  danger: { backgroundColor: color.danger },
  pressed: { backgroundColor: color.primarySubtle },
  off: { opacity: 0.5 },
  link: { minHeight: touchTarget, justifyContent: 'center', alignSelf: 'flex-start' },
  linkText: { textDecorationLine: 'underline' },
  row: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
})
