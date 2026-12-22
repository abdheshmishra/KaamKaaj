import { useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { reviewsApi } from '../../api/reviews'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Reply, Stars, Tag } from '../../components/ReviewParts'
import { Screen } from '../../components/Screen'
import { SignedInOnly } from '../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { formatDay, nepalDateOf } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'
import { space } from '../../theme'

export default function MyReviewsScreen() {
  return <SignedInOnly><MyReviews /></SignedInOnly>
}

/**
 * C-30 My reviews: jobs still waiting for a review (with the last day to write one), then the reviews written,
 * newest first, with the provider's reply and "Not shown publicly" when moderators hid one (F-10).
 */
function MyReviews() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const day = (utc: string) => formatDay(nepalDateOf(utc), lang)
  const pending = useQuery({ queryKey: ['pending-reviews', lang], queryFn: () => reviewsApi.pending() })
  const mine = useInfiniteQuery({
    queryKey: ['my-reviews', lang],
    queryFn: ({ pageParam }) => reviewsApi.mine(pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  const waiting = pending.data?.items ?? []

  return (
    <Screen back title={t('reviews.myTitle')} onRefresh={() => { void pending.refetch(); void mine.refetch() }} refreshing={mine.isRefetching}>
      {waiting.length > 0 && (
        <>
          <AppText variant="h2">{t('reviews.waiting')}</AppText>
          {waiting.map((p) => (
            <Card key={p.bookingId}>
              <AppText variant="bodyStrong">{p.provider.displayName}</AppText>
              <AppText variant="small" tone="muted">{p.service.name} · {p.bookingNumber}</AppText>
              <AppText variant="small" tone="muted">{t('reviews.reviewBy', { date: day(p.reviewDueAtUtc) })}</AppText>
              {online
                ? <Button variant="secondary" label={t('reviews.write')} onPress={() => router.push(`/booking/${p.bookingId}/review`)} />
                : <AppText variant="small" tone="muted">{t('service.offline')}</AppText>}
            </Card>
          ))}
        </>
      )}
      <AppText variant="h2">{t('reviews.yours')}</AppText>
      {mine.isPending ? <LoadingState />
        : mine.isError ? <ErrorState error={mine.error} onRetry={() => void mine.refetch()} />
          : mine.data.pages[0].items.length === 0 ? <EmptyState message={t('reviews.noneWritten')} /> : (
            <>
              {mine.data.pages.flatMap((page) => page.items).map((r) => (
                <Card key={r.reviewId}>
                  <View style={styles.top}>
                    <Button variant="link" label={r.provider.displayName} onPress={() => router.push(`/provider/${r.provider.publicId}`)} />
                    <Stars rating={r.rating} />
                  </View>
                  <AppText variant="small" tone="muted">{r.service.name} · {r.booking.bookingNumber} · {t('reviews.writtenOn', { date: day(r.createdAtUtc) })}</AppText>
                  {r.comment && <AppText>{r.comment}</AppText>}
                  {r.isHidden && <Tag>{t('reviews.hidden')}</Tag>}
                  {r.reply && <Reply reply={r.reply} name={r.provider.displayName} />}
                  <Button variant="link" label={t('detail.title', { number: r.booking.bookingNumber })}
                    onPress={() => router.push(`/booking/${r.booking.publicId}`)} />
                </Card>
              ))}
              {mine.hasNextPage && (
                <Button variant="secondary" label={t('providers.loadMore')} busy={mine.isFetchingNextPage} onPress={() => void mine.fetchNextPage()} />
              )}
            </>
          )}
    </Screen>
  )
}

const styles = StyleSheet.create({
  top: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: space[2] },
})
