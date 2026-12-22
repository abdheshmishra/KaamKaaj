import { useInfiniteQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { quotesApi } from '../../api/quotes'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Screen } from '../../components/Screen'
import { SignedInOnly } from '../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { localDigits } from '../../i18n'
import { formatDay, nepalDateOf } from '../../lib/format'
import { RequestChip } from '../../quotes/quoteParts'
import { space } from '../../theme'

export default function QuoteRequestsScreen() {
  return <SignedInOnly><QuoteRequests /></SignedInOnly>
}

/** The customer's quote requests, newest first, with how many quotes and inspection offers each has. */
function QuoteRequests() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const list = useInfiniteQuery({
    queryKey: ['job-requests', lang],
    queryFn: ({ pageParam }) => quotesApi.list(pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  return (
    <Screen back title={t('requests.title')} onRefresh={() => void list.refetch()} refreshing={list.isRefetching}>
      {list.isPending ? <LoadingState />
        : list.isError ? <ErrorState error={list.error} onRetry={() => void list.refetch()} />
          : list.data.pages[0].items.length === 0
            ? <EmptyState message={t('requests.empty')} action={{ label: t('requests.browse'), onPress: () => router.navigate('/') }} />
            : (
              <>
                {list.data.pages.flatMap((page) => page.items).map((r) => (
                  <Pressable key={r.publicId} accessibilityRole="link" onPress={() => router.push(`/quotes/${r.publicId}`)}>
                    <Card>
                      <View style={styles.top}>
                        <AppText variant="bodyStrong" style={{ flex: 1 }}>{r.service.name}</AppText>
                        <RequestChip status={r.status} />
                      </View>
                      <AppText variant="small" tone="muted">
                        {t('requests.counts', { quotes: localDigits(r.quotesCount, lang), offers: localDigits(r.inspectionOffersCount, lang) })}
                        {' · '}{t('requests.until', { date: formatDay(nepalDateOf(r.expiresAtUtc), lang) })}
                      </AppText>
                    </Card>
                  </Pressable>
                ))}
                {list.hasNextPage && (
                  <Button variant="secondary" label={t('providers.loadMore')} busy={list.isFetchingNextPage} onPress={() => void list.fetchNextPage()} />
                )}
              </>
            )}
    </Screen>
  )
}

const styles = StyleSheet.create({ top: { flexDirection: 'row', alignItems: 'center', gap: space[2] } })
