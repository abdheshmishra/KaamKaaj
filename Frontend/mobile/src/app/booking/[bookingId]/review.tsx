import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi } from '../../../api/bookings'
import { ApiError, newIdempotencyKey } from '../../../api/client'
import { reviewsApi } from '../../../api/reviews'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { Card } from '../../../components/Card'
import { Reply, StarPicker, Stars, Tag } from '../../../components/ReviewParts'
import { Screen } from '../../../components/Screen'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../../components/States'
import { TextField } from '../../../components/TextField'
import { errorText } from '../../../lib/errorText'
import { bookingFlashKey, flash } from '../../../lib/flash'
import { formatDay, formatDayTime, nepalDateOf } from '../../../lib/format'
import { useOnline } from '../../../lib/useOnline'

const maxComment = 1000

export default function WriteReviewScreen() {
  return <SignedInOnly><WriteReview /></SignedInOnly>
}

/**
 * C-21 Write a review: 1 to 5 stars and an optional comment for a completed job, within 14 days, once; it can't be
 * changed afterwards. Already reviewed → the review as written; too late or not completed → why not.
 */
function WriteReview() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [rating, setRating] = useState(0)
  const [comment, setComment] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(newIdempotencyKey())
  const booking = useQuery({ queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId) })
  const written = useQuery({
    queryKey: ['my-reviews', 'for-booking', bookingId, lang],
    queryFn: async () => (await reviewsApi.mine()).items.find((r) => r.booking.publicId === bookingId) ?? null,
    enabled: booking.data?.reviewed === true,
  })

  const send = useMutation({
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: () => reviewsApi.write(bookingId, { rating, ...(comment.trim() ? { comment: comment.trim() } : {}) }, idempotencyKey.current),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void queryClient.invalidateQueries({ queryKey: ['my-reviews'] })
      void queryClient.invalidateQueries({ queryKey: ['pending-reviews'] })
      flash.set(bookingFlashKey(bookingId), { reviewed: true })
      router.back()
    },
    onError: (error) => {
      idempotencyKey.current = newIdempotencyKey()
      if (error instanceof ApiError && ['DUPLICATE_REVIEW', 'REVIEW_WINDOW_CLOSED', 'REVIEW_NOT_ALLOWED'].includes(error.code)) {
        void booking.refetch() // The booking says what is true now: reviewed, too late, or not completed.
        return
      }
      setProblem(errorText(t, error))
    },
  })

  if (booking.isPending) return <Screen back><LoadingState /></Screen>
  if (booking.isError) return <Screen back><ErrorState error={booking.error} onRetry={() => void booking.refetch()} /></Screen>
  const b = booking.data
  const name = b.provider.displayName
  const title = t('reviews.writeTitle', { name })
  const sub = <AppText tone="muted">{b.service.name} · {formatDayTime(b.slotStartUtc, lang)}</AppText>

  if (b.reviewed) {
    const mine = written.data
    return (
      <Screen back title={title}>
        {sub}
        <Banner tone="info">{t('reviews.already')}</Banner>
        {written.isPending ? <LoadingState /> : mine && (
          <Card>
            <Stars rating={mine.rating} />
            {mine.comment && <AppText>{mine.comment}</AppText>}
            {mine.isHidden && <Tag>{t('reviews.hidden')}</Tag>}
            {mine.reply && <Reply reply={mine.reply} name={name} />}
          </Card>
        )}
      </Screen>
    )
  }

  if (!b.allowedActions.includes('review')) {
    const ended = b.status === 'Completed' && b.reviewDueAtUtc
    return (
      <Screen back title={title}>
        {sub}
        <EmptyState message={ended ? t('reviews.windowClosed', { date: formatDay(nepalDateOf(b.reviewDueAtUtc!), lang) }) : t('reviews.notYet')}
          action={{ label: t('cancel.backToBooking'), onPress: () => router.back() }} />
      </Screen>
    )
  }

  function submit() {
    const missing = rating === 0 ? t('reviews.chooseStars') : null
    setProblem(missing)
    if (!missing) send.mutate()
  }

  return (
    <Screen back title={title}
      footer={<Button label={send.isPending ? t('common.sending') : t('reviews.submit')} onPress={submit}
        disabled={!online} busy={send.isPending} testID="send-review" />}>
      {sub}
      {problem && <Banner tone="danger">{problem}</Banner>}
      <StarPicker value={rating} onChange={(n) => { setRating(n); setProblem(null) }} />
      <TextField label={t('reviews.comment')} helper={t('reviews.commentHelper')} maxLength={maxComment} multiline
        value={comment} onChangeText={setComment} testID="comment" />
      {b.provider.type === 'Company' && <AppText variant="small" tone="muted">{t('reviews.companyNote', { name })}</AppText>}
      {b.reviewDueAtUtc && <AppText variant="small" tone="muted">{t('reviews.until', { date: formatDay(nepalDateOf(b.reviewDueAtUtc), lang) })}</AppText>}
      <AppText variant="small" tone="muted">{t('reviews.final')}</AppText>
      {!online && <AppText variant="small" tone="muted">{t('service.offline')}</AppText>}
    </Screen>
  )
}
