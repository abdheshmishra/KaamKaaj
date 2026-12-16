import { useInfiniteQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { bookingsApi, type BookingGroup, type BookingStatus } from '../api/bookings'
import { StatusChip } from '../booking/StatusChip'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDayTime } from '../format/dates'
import { formatMoney } from '../format/format'
import styles from './BookingsPage.module.css'

const groups: BookingGroup[] = ['upcoming', 'past', 'cancelled']
/** Statuses where the customer has something to do (C-25 "Action needed"). */
const needsCustomer: BookingStatus[] = ['QuotationPending', 'WorkSubmitted']

/** C-25 My bookings: Upcoming / Past / Cancelled, 20 at a time. Quote requests join with step 5.5. */
export function BookingsPage() {
  const { t } = useTranslation()
  const [group, setGroup] = useState<BookingGroup>('upcoming')
  return (
    <>
      <h1>{t('bookings.title')}</h1>
      <p><Link to="/quotes">{t('requests.title')}</Link></p>
      <div role="tablist" aria-label={t('bookings.title')} className={styles.tabs}>
        {groups.map((g) => (
          <button key={g} role="tab" type="button" id={`tab-${g}`} aria-selected={group === g} aria-controls="bookings-panel"
            className={styles.tab} onClick={() => setGroup(g)}>{t(`bookings.${g}`)}</button>
        ))}
      </div>
      <div role="tabpanel" id="bookings-panel" aria-labelledby={`tab-${group}`}>
        <BookingList group={group} />
      </div>
    </>
  )
}

function BookingList({ group }: { group: BookingGroup }) {
  const { t, i18n } = useTranslation()
  const list = useInfiniteQuery({
    queryKey: ['bookings', group, i18n.language],
    queryFn: ({ pageParam }) => bookingsApi.list(group, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  if (list.isPending) return <LoadingState />
  if (list.isError) return <ErrorState error={list.error} onRetry={() => void list.refetch()} />
  const items = list.data.pages.flatMap((p) => p.items)
  if (items.length === 0) {
    return <EmptyState message={t(`bookings.empty_${group}`)}
      action={group === 'upcoming' ? <Link className={buttonClass()} to="/">{t('bookings.emptyAction')}</Link> : undefined} />
  }
  return (
    <>
      <ul className={styles.list}>
        {items.map((b) => (
          <li key={b.publicId}>
            <Link to={`/bookings/${b.publicId}`} className={styles.row}>
              <span className={styles.main}>
                <strong>{b.service.name}</strong>
                <span className={styles.muted}>{b.provider.displayName} · {formatDayTime(b.slotStartUtc, i18n.language)}</span>
              </span>
              <span className={styles.side}>
                <StatusChip status={b.status} />
                {b.amount !== null && <span className={styles.amount}>{formatMoney(b.amount, i18n.language)}</span>}
                {(b.actionNeeded || needsCustomer.includes(b.status)) && <span className={styles.action}>{t('bookings.actionNeeded')}</span>}
              </span>
            </Link>
          </li>
        ))}
      </ul>
      {list.hasNextPage && (
        <Button variant="secondary" disabled={list.isFetchingNextPage} onClick={() => void list.fetchNextPage()}>
          {list.isFetchingNextPage ? t('state.loading') : t('providers.loadMore')}
        </Button>
      )}
    </>
  )
}
