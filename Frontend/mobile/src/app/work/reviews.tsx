import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { ApiError, newIdempotencyKey } from '../../api/client'
import { receivedReviewsApi, type ReceivedReview, type ReceivedReviewPage } from '../../api/reviews'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Reply, Stars } from '../../components/ReviewParts'
import { Screen } from '../../components/Screen'
import { SignedInOnly } from '../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { LoadMore } from '../../components/LoadMore'
import { loadNext } from '../../lib/pagedList'
import { TextField } from '../../components/TextField'
import { errorText } from '../../lib/errorText'
import { formatDay, formatNumber, nepalDateOf } from '../../lib/format'
import { useOnline } from '../../lib/useOnline'
import { color, radius, space } from '../../theme'

const maxReply = 500
const minReply = 2

export default function ReviewsReceivedScreen() {
  return <SignedInOnly><ReviewsReceived /></SignedInOnly>
}

/**
 * P-19 Reviews received and P-24 Reviews of my jobs. Workers and company admins see the summary, every review (hidden
 * ones marked) and reply once in public; admins also see which member did the job. Members see only their own jobs'
 * visible reviews, read-only.
 */
function ReviewsReceived() {
  const { t, i18n } = useTranslation()
  const reviews = useInfiniteQuery({
    queryKey: ['received-reviews', i18n.language],
    queryFn: ({ pageParam }) => receivedReviewsApi.list(pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  if (reviews.isPending) return <Screen back><LoadingState /></Screen>
  if (reviews.isError) return <Screen back><ErrorState error={reviews.error} onRetry={() => void reviews.refetch()} /></Screen>
  const first = reviews.data.pages[0]
  const member = first.scope === 'member'
  const items = reviews.data.pages.flatMap((p) => p.items)
  return (
    <Screen back title={t(member ? 'reviews.received.memberTitle' : 'reviews.received.title')}
      onRefresh={() => void reviews.refetch()} refreshing={reviews.isRefetching} onEndReached={loadNext(reviews)}>
      <AppText tone="muted">{member ? t('reviews.received.memberIntro', { name: first.providerName }) : t('reviews.received.intro')}</AppText>
      <Overview page={first} />
      {items.length === 0
        ? <EmptyState message={`${t(member ? 'reviews.received.memberNone' : 'reviews.received.none')}. ${t('reviews.received.noneHint')}`} />
        : items.map((r) => <ReviewCard key={r.reviewId} review={r} page={first} />)}
      <LoadMore list={reviews} label={t('reviews.received.more')} />
    </Screen>
  )
}

/** The average (or "New" below 3 reviews), how many, and a bar for each number of stars. */
function Overview({ page }: { page: ReceivedReviewPage }) {
  const { t, i18n } = useTranslation()
  const { ratingAverage, ratingCount, distribution } = page.summary
  const n = (value: number) => formatNumber(value, i18n.language)
  return (
    <Card style={styles.overview} accessibilityLabel={t('reviews.received.average')}>
      <View style={styles.score}>
        <AppText variant="display" style={{ color: color.primary }} testID="average">{ratingAverage === null ? t('reviews.received.new') : n(ratingAverage)}</AppText>
        {ratingAverage !== null && <Stars rating={Math.round(ratingAverage)} />}
        <AppText variant="small" tone="muted">{t('reviews.received.count', { count: ratingCount, n: n(ratingCount) })}</AppText>
      </View>
      <View style={styles.bars}>
        {[5, 4, 3, 2, 1].map((stars) => {
          const count = distribution[String(stars)] ?? 0
          const share = ratingCount === 0 ? 0 : Math.round((count / ratingCount) * 100)
          return (
            <View key={stars} style={styles.bar} accessible accessibilityLabel={t('reviews.received.bar', { stars: n(stars), count: n(count) })}>
              <AppText variant="small" style={styles.barLabel}>{n(stars)} ★</AppText>
              <View style={styles.track}><View style={[styles.fill, { width: `${share}%` }]} /></View>
              <AppText variant="small" tone="muted" style={styles.barCount}>{n(count)}</AppText>
            </View>
          )
        })}
        {ratingAverage === null && ratingCount > 0 && <AppText variant="small" tone="muted">{t('reviews.received.newNote')}</AppText>}
      </View>
    </Card>
  )
}

function ReviewCard({ review: r, page }: { review: ReceivedReview; page: ReceivedReviewPage }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const [replying, setReplying] = useState(false)
  return (
    <Card style={styles.card} testID={`review-${r.reviewId}`}>
      <View style={styles.top}>
        <Stars rating={r.rating} />
        <AppText variant="small" tone="muted">{formatDay(nepalDateOf(r.createdAtUtc), i18n.language)}</AppText>
      </View>
      {r.isHidden
        ? <AppText tone="muted" style={styles.italic}>{t('reviews.received.hiddenReview')}</AppText>
        : r.comment && <AppText>{r.comment}</AppText>}
      <AppText variant="small" tone="muted">{r.customerFirstName ?? t('reviews.aCustomer')} · {r.service.name}</AppText>
      <Button variant="link" label={r.bookingNumber} onPress={() => router.push(`/work/job/${r.bookingId}`)} />
      {page.scope === 'company' && r.member !== null && (
        <AppText variant="small" tone="muted">{t('reviews.received.doneBy', { name: r.member.firstName ?? t('reviews.received.aTeamMember') })}</AppText>
      )}
      {r.reply && (r.reply.isHidden ? (
        <View style={styles.hiddenReply}>
          <AppText variant="small" tone="muted" style={styles.italic}>
            {t('reviews.received.hiddenReply')}{r.reply.hiddenReasonLabel ? ` ${t('reviews.received.hiddenReason', { reason: r.reply.hiddenReasonLabel })}` : ''}
          </AppText>
          <AppText>{r.reply.body}</AppText>
        </View>
      ) : <Reply reply={r.reply} name={page.providerName} />)}
      {r.allowedActions.includes('reply') && (replying
        ? <ReplyForm reviewId={r.reviewId} onClose={() => setReplying(false)} />
        : <Button variant="secondary" label={t('reviews.received.reply')} disabled={!online} onPress={() => setReplying(true)} testID="reply" />)}
    </Card>
  )
}

/** The public reply: write it, then confirm, because it can't be changed. */
function ReplyForm({ reviewId, onClose }: { reviewId: string; onClose: () => void }) {
  const { t } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [body, setBody] = useState('')
  const [confirming, setConfirming] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(newIdempotencyKey())
  const send = useMutation({
    mutationFn: () => receivedReviewsApi.reply(reviewId, body.trim(), key.current),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['received-reviews'] }),
    onError: (error) => {
      key.current = newIdempotencyKey()
      setConfirming(false)
      if (error instanceof ApiError && (error.code === 'REPLY_EXISTS' || error.code === 'REPLY_NOT_ALLOWED')) {
        // The list says what is true now: already answered (by someone else on the team), or hidden.
        void queryClient.invalidateQueries({ queryKey: ['received-reviews'] })
        onClose()
        return
      }
      setProblem(errorText(t, error))
    },
  })
  const check = () => {
    const missing = body.trim().length < minReply ? t('reviews.received.replyTooShort') : null
    setProblem(missing)
    if (!missing) setConfirming(true)
  }
  return (
    <View style={{ gap: space[3] }}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <TextField label={t('reviews.received.replyLabel')} helper={t('reviews.received.replyNote')} multiline maxLength={maxReply}
        value={body} editable={!confirming && !send.isPending} onChangeText={(v) => { setBody(v); setProblem(null) }} testID="reply-body" />
      {confirming ? (
        <ConfirmBox message={t('reviews.received.confirm')} confirmLabel={t('reviews.received.post')}
          busy={send.isPending} onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <>
          <Button label={t('reviews.received.post')} disabled={!online} onPress={check} testID="reply-post" />
          <Button variant="secondary" label={t('common.cancel')} onPress={onClose} />
        </>
      )}
    </View>
  )
}

const styles = StyleSheet.create({
  overview: { flexDirection: 'row', gap: space[4], alignItems: 'center' },
  score: { alignItems: 'center', gap: space[1], minWidth: 96 },
  bars: { flex: 1, gap: space[1] },
  bar: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  barLabel: { width: 32 },
  barCount: { width: 24, textAlign: 'right' },
  track: { flex: 1, height: 8, borderRadius: radius.full, backgroundColor: color.border, overflow: 'hidden' },
  fill: { height: 8, backgroundColor: color.accent ?? color.primary },
  card: { gap: space[2] },
  top: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  italic: { fontStyle: 'italic' },
  hiddenReply: { gap: space[1], paddingLeft: space[3], borderLeftWidth: 3, borderLeftColor: color.border },
})
