import { router } from 'expo-router'
import { ChevronLeft } from 'lucide-react-native'
import { useRef, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { KeyboardAvoidingView, Pressable, RefreshControl, ScrollView, StyleSheet, View, type ScrollViewInstance } from 'react-native'
import { SafeAreaView, type Edge } from 'react-native-safe-area-context'
import { useOnline } from '../lib/useOnline'
import { color, pagePadding, space, touchTarget } from '../theme'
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
  /** A "Back" link above the title, for screens opened on top of a tab. */
  back?: boolean
  /** Kept under the scrolling content, e.g. the main action of a form. */
  footer?: ReactNode
  /** Long lists: called when the person scrolls near the bottom, to load the next page (lazy loading). */
  onEndReached?: () => void
  /** Chats: start at the bottom and follow new content there (newest last). */
  stickToBottom?: boolean
}

/** How close to the bottom (in points) the next page starts loading. */
const endThreshold = 600

/**
 * The frame of every screen: safe areas, the offline notice, a scrolling column with the page padding and the
 * screen title as a heading. While the keyboard is open the screen ends above it, so the field being typed in and
 * the footer (e.g. the chat's message box and Send) stay in sight: the apps are drawn edge to edge, so Android no
 * longer shrinks the window for the keyboard by itself.
 */
export function Screen({ title, children, onRefresh, refreshing = false, edges = ['top'], back, footer, onEndReached, stickToBottom }: ScreenProps) {
  const scroll = useRef<ScrollViewInstance>(null)
  const online = useOnline()
  const { t } = useTranslation()
  return (
    <SafeAreaView style={styles.safe} edges={edges}>
      <KeyboardAvoidingView behavior="padding" style={styles.fill}>
        {!online && <OfflineBanner />}
        <ScrollView ref={scroll} onContentSizeChange={stickToBottom ? () => scroll.current?.scrollToEnd({ animated: false }) : undefined}
          onLayout={stickToBottom ? () => scroll.current?.scrollToEnd({ animated: false }) : undefined}
          contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled" testID="screen-scroll"
          scrollEventThrottle={200}
          onScroll={onEndReached ? ({ nativeEvent: e }) => {
            if (e.layoutMeasurement.height + e.contentOffset.y >= e.contentSize.height - endThreshold) onEndReached()
          } : undefined}
          refreshControl={onRefresh ? <RefreshControl refreshing={refreshing} onRefresh={onRefresh}
            colors={[color.primary]} tintColor={color.primary} /> : undefined}>
          {back && (
            <Pressable accessibilityRole="button" onPress={() => (router.canGoBack() ? router.back() : router.replace('/'))}
              style={styles.back} hitSlop={8} testID="back">
              <ChevronLeft color={color.primary} size={22} />
              <AppText variant="bodyStrong" tone="primary">{t('common.back')}</AppText>
            </Pressable>
          )}
          {title && <AppText variant="h1">{title}</AppText>}
          <View style={styles.body}>{children}</View>
        </ScrollView>
        {footer && <View style={styles.footer}>{footer}</View>}
      </KeyboardAvoidingView>
    </SafeAreaView>
  )
}

const styles = StyleSheet.create({
  safe: { flex: 1, backgroundColor: color.bg },
  fill: { flex: 1 },
  content: { padding: pagePadding, gap: space[4], paddingBottom: space[10] },
  body: { gap: space[4] },
  back: { flexDirection: 'row', alignItems: 'center', minHeight: touchTarget, alignSelf: 'flex-start', marginLeft: -space[1] },
  footer: { padding: pagePadding, paddingTop: space[3], borderTopWidth: 1, borderTopColor: color.border,
    backgroundColor: color.surface, gap: space[2] },
})
