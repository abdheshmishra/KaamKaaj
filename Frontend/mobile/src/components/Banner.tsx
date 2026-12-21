import { StyleSheet, View } from 'react-native'
import { color, radius, space } from '../theme'
import { AppText } from './AppText'

const tones = {
  info: { bg: color.infoSubtle, fg: color.info },
  success: { bg: color.successSubtle, fg: color.success },
  warning: { bg: color.warningSubtle, fg: color.warning },
  danger: { bg: color.dangerSubtle, fg: color.danger },
} as const

/** A message strip; errors and warnings are announced to screen readers. */
export function Banner({ tone = 'info', children }: { tone?: keyof typeof tones; children: string }) {
  const t = tones[tone]
  return (
    <View accessibilityRole={tone === 'danger' ? 'alert' : 'summary'} accessibilityLiveRegion="polite"
      style={[styles.banner, { backgroundColor: t.bg, borderLeftColor: t.fg }]}>
      <AppText style={{ color: t.fg }}>{children}</AppText>
    </View>
  )
}

const styles = StyleSheet.create({
  banner: { borderRadius: radius.sm, borderLeftWidth: 4, padding: space[3] },
})
