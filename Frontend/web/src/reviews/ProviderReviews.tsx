import { useInfiniteQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { reviewsApi } from '../api/reviews'
import { Button } from '../components/Button'
import { ErrorState, LoadingState } from '../components/States'
import { formatDay } from '../format/dates'
import { nepalDateOf } from '../format/format'
import { Reply, Stars } from './ReviewParts'
import styles from './Reviews.module.css'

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
  if (items.length === 0) return <p>{t('provider.noReviews')}</p>

  return (
    <>
      <ul className={styles.list}>
        {items.map((r, index) => (
          <li key={`${r.createdAtUtc}-${index}`} className={styles.card}>
            <div className={styles.top}>
              <Stars rating={r.rating} />
              <span className={styles.muted}>{formatDay(nepalDateOf(r.createdAtUtc), lang)}</span>
            </div>
            {r.comment && <p className={styles.comment}>{r.comment}</p>}
            <span className={styles.muted}>{r.reviewerFirstName ?? t('reviews.aCustomer')} · {r.serviceName}</span>
            {r.reply && <Reply reply={r.reply} name={providerName} />}
          </li>
        ))}
      </ul>
      {reviews.hasNextPage && (
        <Button variant="secondary" onClick={() => void reviews.fetchNextPage()} disabled={reviews.isFetchingNextPage}>
          {t('reviews.seeAll')}
        </Button>
      )}
    </>
  )
}
