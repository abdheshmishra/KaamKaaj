import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError } from '../api/client'
import { bookingsApi } from '../api/bookings'
import { reviewsApi } from '../api/reviews'
import { Button } from '../components/Button'
import { Banner, TextArea } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDay, formatDayTime } from '../format/dates'
import { nepalDateOf } from '../format/format'
import { Reply, Stars, StarPicker } from './ReviewParts'
import styles from './Reviews.module.css'

const maxComment = 1000

/**
 * C-21 Write a review: 1 to 5 stars and an optional comment for a completed job, within 14 days, once. A review can't
 * be changed afterwards. Already reviewed → the review as written; too late or not completed → why not.
 */
export function WriteReviewPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [rating, setRating] = useState(0)
  const [comment, setComment] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(crypto.randomUUID())
  const booking = useQuery({ queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId) })
  const written = useQuery({
    queryKey: ['my-reviews', 'for-booking', bookingId, lang],
    queryFn: async () => (await reviewsApi.mine()).items.find((r) => r.booking.publicId === bookingId) ?? null,
    enabled: booking.data?.reviewed === true,
  })

  const send = useMutation({
    mutationFn: () => reviewsApi.write(bookingId,
      { rating, ...(comment.trim() ? { comment: comment.trim() } : {}) }, idempotencyKey.current),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void queryClient.invalidateQueries({ queryKey: ['my-reviews'] })
      void queryClient.invalidateQueries({ queryKey: ['pending-reviews'] })
      void navigate(`/bookings/${bookingId}`, { replace: true, state: { reviewed: true } })
    },
    onError: (error) => {
      idempotencyKey.current = crypto.randomUUID()
      if (error instanceof ApiError && (error.code === 'DUPLICATE_REVIEW' || error.code === 'REVIEW_WINDOW_CLOSED'
        || error.code === 'REVIEW_NOT_ALLOWED')) {
        // The booking says what is true now: reviewed, too late, or not completed.
        void booking.refetch()
        return
      }
      setProblem(errorText(t, error))
    },
  })

  if (booking.isPending) return <LoadingState />
  if (booking.isError) return <ErrorState error={booking.error} onRetry={() => void booking.refetch()} />
  const b = booking.data
  const name = b.provider.displayName
  const back = <Link to={`/bookings/${bookingId}`}>{t('cancel.backToBooking')}</Link>
  const header = (
    <>
      <h1>{t('reviews.writeTitle', { name })}</h1>
      <p className={styles.muted}>{b.service.name} · {formatDayTime(b.slotStartUtc, lang)}</p>
    </>
  )

  if (b.reviewed) {
    const mine = written.data
    return (
      <>
        {header}
        <Banner tone="info">{t('reviews.already')}</Banner>
        {written.isPending ? <LoadingState /> : mine && (
          <div className={styles.card}>
            <Stars rating={mine.rating} />
            {mine.comment && <p className={styles.comment}>{mine.comment}</p>}
            {mine.isHidden && <span className={styles.tag}>{t('reviews.hidden')}</span>}
            {mine.reply && <Reply reply={mine.reply} name={name} />}
          </div>
        )}
        <p>{back}</p>
      </>
    )
  }

  if (!b.allowedActions.includes('review')) {
    const ended = b.status === 'Completed' && b.reviewDueAtUtc
    return (
      <>
        {header}
        <EmptyState message={ended
          ? t('reviews.windowClosed', { date: formatDay(nepalDateOf(b.reviewDueAtUtc!), lang) })
          : t('reviews.notYet')} action={back} />
      </>
    )
  }

  function submit() {
    const missing = rating === 0 ? t('reviews.chooseStars') : null
    setProblem(missing)
    if (!missing) send.mutate()
  }

  return (
    <>
      {header}
      {problem && <Banner tone="danger">{problem}</Banner>}
      <StarPicker value={rating} onChange={(n) => { setRating(n); setProblem(null) }} />
      <div className={formStyles.form}>
        <TextArea label={t('reviews.comment')} helper={t('reviews.commentHelper')} maxLength={maxComment}
          value={comment} onChange={(e) => setComment(e.target.value)} />
        {b.provider.type === 'Company' && <p className={formStyles.helper}>{t('reviews.companyNote', { name })}</p>}
        {b.reviewDueAtUtc && <p className={formStyles.helper}>{t('reviews.until', { date: formatDay(nepalDateOf(b.reviewDueAtUtc), lang) })}</p>}
        <p className={formStyles.helper}>{t('reviews.final')}</p>
        <div className={formStyles.actions}>
          <Button onClick={submit} disabled={!online || send.isPending}>
            {send.isPending ? t('common.sending') : t('reviews.submit')}
          </Button>
          {back}
        </div>
        {!online && <p className={formStyles.helper}>{t('service.offline')}</p>}
      </div>
    </>
  )
}
