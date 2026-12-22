import { useInfiniteQuery } from '@tanstack/react-query'
import { Star } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { Pressable, StyleSheet, View } from 'react-native'
import { reviewsApi, type ReviewReply } from '../api/reviews'
import { localDigits } from '../i18n'
import { formatDay, nepalDateOf } from '../lib/format'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'
import { Button } from './Button'
import { ErrorState, LoadingState } from './States'

/** Five stars, the first `rating` filled, read out as "4 out of 5 stars". */
export function Stars({ rating, size = 16 }: { rating: number; size?: number }) {
  const { t, i18n } = useTranslation()
  return (
    <View style={styles.stars} accessibilityRole="image" accessibilityLabel={t('reviews.starsLabel', { n: localDigits(rating, i18n.language) })}>
      {[1, 2, 3, 4, 5].map((n) => (
        <Star key={n} size={size} color={color.accent} fill={n <= rating ? color.accent : 'transparent'} />
      ))}
    </View>
  )
}

/** Five big stars to tap, with the meaning of the chosen number underneath. */
export function StarPicker({ value, onChange }: { value: number; onChange: (rating: number) => void }) {
  const { t, i18n } = useTranslation()
  return (
    <View style={{ gap: space[2] }}>
      <AppText variant="bodyStrong">{t('reviews.ratingLegend')}</AppText>
      <View accessibilityRole="radiogroup" accessibilityLabel={t('reviews.ratingLegend')} style={styles.picker}>
        {[1, 2, 3, 4, 5].map((n) => (
          <Pressable key={n} accessibilityRole="radio" accessibilityState={{ selected: value === n }}
            accessibilityLabel={t('reviews.starsLabel', { n: localDigits(n, i18n.language) })}
            onPress={() => onChange(n)} style={styles.pick} testID={`star-${n}`}>
            <Star size={36} color={color.accent} fill={n <= value ? color.accent : 'transparent'} />
          </Pressable>
        ))}
      </View>
      <AppText tone="muted" accessibilityLiveRegion="polite">{value ? t(`reviews.meaning.${value}`) : ' '}</AppText>
    </View>
  )
}

/** The provider's public answer, set in under the review. */
export function Reply({ reply, name }: { reply: ReviewReply; name: string }) {
  const { t, i18n } = useTranslation()
  return (
    <View style={styles.reply}>
      <AppText variant="small" tone="muted">{t('reviews.replyFrom', { name })} · {formatDay(nepalDateOf(reply.createdAtUtc), i18n.language)}</AppText>
      <AppText>{reply.body}</AppText>
    </View>
  )
}

/** A small grey tag ("Not shown publicly"). */
export function Tag({ children }: { children: string }) {
  return <View style={styles.tag}><AppText variant="caption" tone="muted">{children}</AppText></View>
}

/**
 * Reviews on C-07: the newest 5, then "See all reviews" loads 20 at a time. Reviewers by first name only; hidden
 * reviews and replies never come from the server (FR-REV-005).
 */
export function ProviderReviews({ providerId, providerName }: { providerId: string; providerName: string }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const reviews = useInfiniteQuery({
    queryKey: ['provider-reviews', providerId, lang],
    queryFn: ({ pageParam }) => reviewsApi.forProvider(providerId, pageParam, pageParam ? 20 : 5),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  if (reviews.isPending) return <LoadingState />
  if (reviews.isError) return <ErrorState error={reviews.error} onRetry={() => void reviews.refetch()} />
  const items = reviews.data.pages.flatMap((page) => page.items)
  if (items.length === 0) return <AppText tone="muted">{t('provider.noReviews')}</AppText>
  return (
    <View style={{ gap: space[3] }} testID="provider-reviews">
      {items.map((r, index) => (
        <View key={`${r.createdAtUtc}-${index}`} style={[styles.item, index > 0 && styles.divider]}>
          <View style={styles.top}>
            <Stars rating={r.rating} />
            <AppText variant="small" tone="muted">{formatDay(nepalDateOf(r.createdAtUtc), lang)}</AppText>
          </View>
          {r.comment && <AppText>{r.comment}</AppText>}
          <AppText variant="small" tone="muted">{r.reviewerFirstName ?? t('reviews.aCustomer')} · {r.serviceName}</AppText>
          {r.reply && <Reply reply={r.reply} name={providerName} />}
        </View>
      ))}
      {reviews.hasNextPage && (
        <Button variant="secondary" label={t('reviews.seeAll')} busy={reviews.isFetchingNextPage} onPress={() => void reviews.fetchNextPage()} />
      )}
    </View>
  )
}


const styles = StyleSheet.create({
  stars: { flexDirection: 'row', gap: 2 },
  picker: { flexDirection: 'row', gap: space[1] },
  pick: { minWidth: touchTarget + 4, minHeight: touchTarget + 4, alignItems: 'center', justifyContent: 'center' },
  reply: { gap: 2, marginTop: space[1], paddingLeft: space[3], borderLeftWidth: 3, borderLeftColor: color.primarySubtle },
  tag: { alignSelf: 'flex-start', backgroundColor: color.bg, borderRadius: radius.full, paddingHorizontal: space[2], paddingVertical: 2 },
  item: { gap: space[1] },
  divider: { borderTopWidth: 1, borderTopColor: color.border, paddingTop: space[3] },
  top: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
})
