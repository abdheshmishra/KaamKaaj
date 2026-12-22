import { useTranslation } from 'react-i18next'
import { ActivityIndicator, StyleSheet, View } from 'react-native'
import { color, space } from '../theme'
import type { PagedList } from '../lib/pagedList'
import { AppText } from './AppText'
import { Button } from './Button'

/**
 * The end of a long list. The next page loads by itself when the person scrolls near the bottom (lazy loading,
 * `Screen`'s `onEndReached` with `loadNext` from lib/pagedList); while it comes, "Loading more…" with a spinner; the button stays for
 * screen readers and when loading by itself failed.
 */
export function LoadMore({ list, label }: { list: PagedList; label?: string }) {
  const { t } = useTranslation()
  if (!list.hasNextPage) return null
  if (list.isFetchingNextPage) {
    return (
      <View style={styles.row} accessibilityRole="progressbar" accessibilityLabel={t('mobile.loadingMore')} testID="loading-more">
        <ActivityIndicator color={color.primary} />
        <AppText tone="muted">{t('mobile.loadingMore')}</AppText>
      </View>
    )
  }
  return <Button variant="secondary" label={label ?? t('providers.loadMore')} onPress={() => void list.fetchNextPage()} testID="load-more" />
}


const styles = StyleSheet.create({
  row: { flexDirection: 'row', justifyContent: 'center', alignItems: 'center', gap: space[2], paddingVertical: space[3] },
})
