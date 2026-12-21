import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { ApiError } from '../api/client'
import { receivedReviewsApi, type ReceivedReview, type ReceivedReviewPage } from '../api/reviews'
import { Button } from '../components/Button'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, TextArea } from '../components/Form'
import { errorText } from '../components/errorText'
import { formStyles } from '../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDay } from '../format/dates'
import { formatNumber, nepalDateOf } from '../format/format'
import { Reply, Stars } from './ReviewParts'
import styles from './Reviews.module.css'

const maxReply = 500
const minReply = 2

/**
 * P-19 Reviews received and P-24 Reviews of my jobs, one page for both. Individual workers and company admins see
 * the summary (hidden reviews not counted), every review, hidden ones marked, and reply once in public; company admins
 * also see which member did the job. Company members see only their own jobs' visible reviews, read-only.
 */
export function ReviewsReceivedPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const reviews = useInfiniteQuery({
    queryKey: ['received-reviews', lang],
    queryFn: ({ pageParam }) => receivedReviewsApi.list(pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })

  if (reviews.isPending) return <LoadingState />
  if (reviews.isError) return <ErrorState error={reviews.error} onRetry={() => void reviews.refetch()} />
  const first = reviews.data.pages[0]
  const member = first.scope === 'member'
  const items = reviews.data.pages.flatMap((p) => p.items)

  return (
    <>
      <p><Link to="/work/profile">{t('nav.profile')}</Link></p>
      <h1>{t(member ? 'reviews.received.memberTitle' : 'reviews.received.title')}</h1>
      <p className={styles.muted}>
        {member ? t('reviews.received.memberIntro', { name: first.providerName }) : t('reviews.received.intro')}
      </p>
      <Overview page={first} />
      {items.length === 0
        ? <EmptyState message={`${t(member ? 'reviews.received.memberNone' : 'reviews.received.none')}. ${t('reviews.received.noneHint')}`} />
        : (
          <ul className={styles.list}>
            {items.map((r) => <ReviewCard key={r.reviewId} review={r} page={first} />)}
          </ul>
        )}
      {reviews.hasNextPage && (
        <Button variant="secondary" onClick={() => void reviews.fetchNextPage()} disabled={reviews.isFetchingNextPage}>
          {t('reviews.received.more')}
        </Button>
      )}
    </>
  )
}

/** The average (or "New" below 3 reviews), how many, and a bar for each number of stars. */
function Overview({ page }: { page: ReceivedReviewPage }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { ratingAverage, ratingCount, distribution } = page.summary
  const n = (value: number) => formatNumber(value, lang)
  return (
    <section className={styles.overview} aria-label={t('reviews.received.average')}>
      <div className={styles.bigScore}>
        {ratingAverage === null
          ? <span className={styles.bigNew}>{t('reviews.received.new')}</span>
          : <span className={styles.bigNumber}>{n(ratingAverage)}</span>}
        {ratingAverage !== null && <Stars rating={Math.round(ratingAverage)} />}
        <span className={styles.muted}>{t('reviews.received.count', { count: ratingCount, n: n(ratingCount) })}</span>
      </div>
      <div>
        <ul className={styles.bars}>
          {[5, 4, 3, 2, 1].map((stars) => {
            const count = distribution[String(stars)] ?? 0
            const share = ratingCount === 0 ? 0 : Math.round((count / ratingCount) * 100)
            return (
              <li key={stars} className={styles.bar} aria-label={t('reviews.received.bar', { stars: n(stars), count: n(count) })}>
                <span aria-hidden="true">{n(stars)} ★</span>
                <span className={styles.track} aria-hidden="true"><span className={styles.fill} style={{ width: `${share}%` }} /></span>
                <span className={styles.count} aria-hidden="true">{n(count)}</span>
              </li>
            )
          })}
        </ul>
        {ratingAverage === null && ratingCount > 0 && <p className={styles.muted}>{t('reviews.received.newNote')}</p>}
      </div>
    </section>
  )
}

function ReviewCard({ review: r, page }: { review: ReceivedReview; page: ReceivedReviewPage }) {
  const { t, i18n } = useTranslation()
  const [replying, setReplying] = useState(false)
  const day = formatDay(nepalDateOf(r.createdAtUtc), i18n.language)
  return (
    <li className={styles.card}>
      <div className={styles.top}>
        <Stars rating={r.rating} />
        <span className={styles.muted}>{day}</span>
      </div>
      {r.isHidden
        ? <p className={styles.hiddenNote}>{t('reviews.received.hiddenReview')}</p>
        : r.comment && <p className={styles.comment}>{r.comment}</p>}
      <span className={styles.muted}>
        {r.customerFirstName ?? t('reviews.aCustomer')} · {r.service.name}
        {' · '}<Link to={`/work/jobs/${r.bookingId}`}>{r.bookingNumber}</Link>
      </span>
      {page.scope === 'company' && r.member !== null && (
        <span className={styles.muted}>{t('reviews.received.doneBy', { name: r.member.firstName ?? t('reviews.received.aTeamMember') })}</span>
      )}
      {r.reply && (r.reply.isHidden
        ? (
          <div className={styles.reply}>
            <p className={styles.hiddenNote}>
              {t('reviews.received.hiddenReply')}
              {r.reply.hiddenReasonLabel && <> {t('reviews.received.hiddenReason', { reason: r.reply.hiddenReasonLabel })}</>}
            </p>
            <p className={styles.comment}>{r.reply.body}</p>
          </div>
        )
        : <Reply reply={r.reply} name={page.providerName} />)}
      {r.allowedActions.includes('reply') && (replying
        ? <ReplyForm reviewId={r.reviewId} onClose={() => setReplying(false)} />
        : <ReplyButton onClick={() => setReplying(true)} />)}
    </li>
  )
}

function ReplyButton({ onClick }: { onClick: () => void }) {
  const { t } = useTranslation()
  const online = useOnline()
  return (
    <div>
      <Button variant="secondary" onClick={onClick} disabled={!online}>{t('reviews.received.reply')}</Button>
      {!online && <span className={styles.muted}> {t('service.offline')}</span>}
    </div>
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
  const idempotencyKey = useRef(crypto.randomUUID())
  const send = useMutation({
    mutationFn: () => receivedReviewsApi.reply(reviewId, body.trim(), idempotencyKey.current),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['received-reviews'] }),
    onError: (error) => {
      idempotencyKey.current = crypto.randomUUID()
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

  function check() {
    const missing = body.trim().length < minReply ? t('reviews.received.replyTooShort') : null
    setProblem(missing)
    if (!missing) setConfirming(true)
  }

  return (
    <div className={styles.replyForm}>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <TextArea label={t('reviews.received.replyLabel')} helper={t('reviews.received.replyNote')} maxLength={maxReply}
        rows={3} value={body} disabled={confirming || send.isPending}
        onChange={(e) => { setBody(e.target.value); setProblem(null) }} />
      {confirming
        ? (
          <ConfirmBox message={t('reviews.received.confirm')} confirmLabel={t('reviews.received.post')}
            busy={send.isPending} onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
        )
        : (
          <div className={formStyles.actions}>
            <Button onClick={check} disabled={!online}>{t('reviews.received.post')}</Button>
            <Button variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          </div>
        )}
    </div>
  )
}
