import { useInfiniteQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { quotesApi } from '../api/quotes'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDay } from '../format/dates'
import { nepalDateOf } from '../format/format'
import { localDigits } from '../i18n'
import { RequestChip } from './QuoteParts'
import styles from './Quotes.module.css'

/** The customer's quote requests, newest first, with how many quotes and inspection offers each has (C-25 companion). */
export function QuoteRequestsPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const list = useInfiniteQuery({
    queryKey: ['job-requests', lang],
    queryFn: ({ pageParam }) => quotesApi.list(pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })

  return (
    <>
      <p><Link to="/bookings">{t('bookings.title')}</Link></p>
      <h1>{t('requests.title')}</h1>
      {list.isPending ? <LoadingState />
        : list.isError ? <ErrorState error={list.error} onRetry={() => void list.refetch()} />
          : list.data.pages[0].items.length === 0
            ? <EmptyState message={t('requests.empty')} action={<Link className={buttonClass()} to="/">{t('requests.browse')}</Link>} />
            : (
              <>
                <ul className={styles.list}>
                  {list.data.pages.flatMap((page) => page.items).map((r) => (
                    <li key={r.publicId}>
                      <Link className={styles.row} to={`/quotes/${r.publicId}`}>
                        <span className={styles.rowMain}>
                          <strong>{r.service.name}</strong>
                          <span className={styles.muted}>
                            {t('requests.counts', { quotes: localDigits(r.quotesCount, lang), offers: localDigits(r.inspectionOffersCount, lang) })}
                            {' · '}{t('requests.until', { date: formatDay(nepalDateOf(r.expiresAtUtc), lang) })}
                          </span>
                        </span>
                        <RequestChip status={r.status} />
                      </Link>
                    </li>
                  ))}
                </ul>
                {list.hasNextPage && (
                  <Button variant="secondary" onClick={() => void list.fetchNextPage()} disabled={list.isFetchingNextPage}>
                    {t('providers.loadMore')}
                  </Button>
                )}
              </>
            )}
    </>
  )
}
