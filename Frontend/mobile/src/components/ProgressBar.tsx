import { useEffect, useState } from 'react'
import { Animated, Easing, StyleSheet, View } from 'react-native'
import { color, radius } from '../theme'

/**
 * A thin bar showing how far something has got (design system §5.2). With `value` (0…1) it fills to that point;
 * without it, a short piece slides along while the length isn't known.
 */
export function ProgressBar({ value, label, testID }: { value?: number; label: string; testID?: string }) {
  const known = typeof value === 'number'
  const percent = known ? Math.round(Math.max(0, Math.min(1, value)) * 100) : undefined
  const [slide] = useState(() => new Animated.Value(0))
  useEffect(() => {
    if (known) return
    const loop = Animated.loop(Animated.timing(slide, { toValue: 1, duration: 1100, easing: Easing.inOut(Easing.ease), useNativeDriver: false }))
    loop.start()
    return () => loop.stop()
  }, [known, slide])
  return (
    <View style={styles.track} accessibilityRole="progressbar" accessibilityLabel={label} testID={testID}
      accessibilityValue={known ? { min: 0, max: 100, now: percent } : undefined}>
      {known
        ? <View style={[styles.fill, { width: `${percent}%` }]} />
        : <Animated.View style={[styles.fill, styles.piece,
            { left: slide.interpolate({ inputRange: [0, 1], outputRange: ['-35%', '100%'] }) }]} />}
    </View>
  )
}

const styles = StyleSheet.create({
  track: { height: 6, borderRadius: radius.full, backgroundColor: color.primarySubtle, overflow: 'hidden', width: '100%' },
  fill: { height: '100%', borderRadius: radius.full, backgroundColor: color.primary },
  piece: { position: 'absolute', width: '35%' },
})
