import { useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { reviewsApi } from '../api/reviews'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDay } from '../format/dates'
import { nepalDateOf } from '../format/format'
import { Reply, Stars } from './ReviewParts'
import styles from './Reviews.module.css'

/**
 * C-30 My reviews: jobs still waiting for a review (with the last day to write one), then the reviews written, newest
 * first, with the provider's reply and a "Not shown publicly" tag when moderators hid one (no reason, F-10).
 */
export function MyReviewsPage() {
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
    <>
      <p><Link to="/account">{t('account.title')}</Link></p>
      <h1>{t('reviews.myTitle')}</h1>

      {waiting.length > 0 && (
        <section aria-labelledby="waiting-title">
          <h2 id="waiting-title">{t('reviews.waiting')}</h2>
          <ul className={styles.list}>
            {waiting.map((p) => (
              <li key={p.bookingId} className={styles.card}>
                <div className={styles.top}>
                  <strong>{p.provider.displayName}</strong>
                  <span className={styles.muted}>{t('reviews.reviewBy', { date: day(p.reviewDueAtUtc) })}</span>
                </div>
                <span className={styles.muted}>{p.service.name} · {p.bookingNumber}</span>
                {online
                  ? <Link className={buttonClass('secondary')} to={`/bookings/${p.bookingId}/review`}>{t('reviews.write')}</Link>
                  : <span className={styles.muted}>{t('service.offline')}</span>}
              </li>
            ))}
          </ul>
        </section>
      )}

      <section aria-labelledby="mine-title">
        <h2 id="mine-title">{t('reviews.yours')}</h2>
        {mine.isPending ? <LoadingState />
          : mine.isError ? <ErrorState error={mine.error} onRetry={() => void mine.refetch()} />
            : mine.data.pages[0].items.length === 0 ? <EmptyState message={t('reviews.noneWritten')} /> : (
              <>
                <ul className={styles.list}>
                  {mine.data.pages.flatMap((page) => page.items).map((r) => (
                    <li key={r.reviewId} className={styles.card}>
                      <div className={styles.top}>
                        <Link to={`/providers/${r.provider.publicId}`}><strong>{r.provider.displayName}</strong></Link>
                        <Stars rating={r.rating} />
                      </div>
                      <span className={styles.muted}>
                        {r.service.name} · <Link to={`/bookings/${r.booking.publicId}`}>{r.booking.bookingNumber}</Link>
                        {' · '}{t('reviews.writtenOn', { date: day(r.createdAtUtc) })}
                      </span>
                      {r.comment && <p className={styles.comment}>{r.comment}</p>}
                      {r.isHidden && <span className={styles.tag}>{t('reviews.hidden')}</span>}
                      {r.reply && <Reply reply={r.reply} name={r.provider.displayName} />}
                    </li>
                  ))}
                </ul>
                {mine.hasNextPage && (
                  <Button variant="secondary" onClick={() => void mine.fetchNextPage()} disabled={mine.isFetchingNextPage}>
                    {t('providers.loadMore')}
                  </Button>
                )}
              </>
            )}
      </section>
    </>
  )
}
