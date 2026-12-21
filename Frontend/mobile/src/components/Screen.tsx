import type { ReactNode } from 'react'
import { RefreshControl, ScrollView, StyleSheet, View } from 'react-native'
import { SafeAreaView, type Edge } from 'react-native-safe-area-context'
import { useOnline } from '../lib/useOnline'
import { color, pagePadding, space } from '../theme'
import { AppText } from './AppText'
import { OfflineBanner } from './States'

export interface ScreenProps {
  title?: string
  children: ReactNode
  /** Pull to refresh. */
  onRefresh?: () => void
  refreshing?: boolean
  /** Screens under a tab bar don't pad the bottom edge (the bar does). */
  edges?: Edge[]
}

/**
 * The frame of every screen: safe areas, the offline notice, a scrolling column with the page padding and the
 * screen title as a heading.
 */
export function Screen({ title, children, onRefresh, refreshing = false, edges = ['top'] }: ScreenProps) {
  const online = useOnline()
  return (
    <SafeAreaView style={styles.safe} edges={edges}>
      {!online && <OfflineBanner />}
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled"
        refreshControl={onRefresh ? <RefreshControl refreshing={refreshing} onRefresh={onRefresh}
          colors={[color.primary]} tintColor={color.primary} /> : undefined}>
        {title && <AppText variant="h1">{title}</AppText>}
        <View style={styles.body}>{children}</View>
      </ScrollView>
    </SafeAreaView>
  )
}

const styles = StyleSheet.create({
  safe: { flex: 1, backgroundColor: color.bg },
  content: { padding: pagePadding, gap: space[4], paddingBottom: space[10] },
  body: { gap: space[4] },
})
