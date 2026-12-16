import { useInfiniteQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { casesApi } from '../api/cases'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDayTime } from '../format/dates'
import tabStyles from '../pages/BookingsPage.module.css'
import { CaseStatusChip } from './CaseParts'
import { categoryLabel } from './categoryLabel'
import styles from './Cases.module.css'

type Group = 'open' | 'closed'

/** C-24 list: Open / Closed, newest first, with "New case" (C-23). */
export function MyCasesPage() {
  const { t } = useTranslation()
  const [group, setGroup] = useState<Group>('open')
  return (
    <>
      <p><Link to="/account">{t('account.title')}</Link></p>
      <h1>{t('cases.myTitle')}</h1>
      <p><Link className={buttonClass('secondary')} to="/cases/new">{t('cases.newCase')}</Link></p>
      <div role="tablist" aria-label={t('cases.myTitle')} className={tabStyles.tabs}>
        {(['open', 'closed'] as const).map((g) => (
          <button key={g} role="tab" type="button" id={`tab-${g}`} aria-selected={group === g} aria-controls="cases-panel"
            className={tabStyles.tab} onClick={() => setGroup(g)}>{t(`cases.tab.${g}`)}</button>
        ))}
      </div>
      <div role="tabpanel" id="cases-panel" aria-labelledby={`tab-${group}`}>
        <CaseList group={group} />
      </div>
    </>
  )
}

function CaseList({ group }: { group: Group }) {
  const { t, i18n } = useTranslation()
  const list = useInfiniteQuery({
    queryKey: ['cases', group, i18n.language],
    queryFn: ({ pageParam }) => casesApi.list(group, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  if (list.isPending) return <LoadingState />
  if (list.isError) return <ErrorState error={list.error} onRetry={() => void list.refetch()} />
  const items = list.data.pages.flatMap((p) => p.items)
  if (items.length === 0) {
    return <EmptyState message={t(`cases.empty_${group}`)}
      action={<Link className={buttonClass()} to="/cases/new">{t('cases.contactTitle')}</Link>} />
  }
  return (
    <>
      <ul className={styles.list}>
        {items.map((c) => (
          <li key={c.publicId}>
            <Link to={`/cases/${c.publicId}`} className={styles.row}>
              <span className={styles.top}>
                <strong>{c.caseNumber} · {t(`cases.type.${c.type}`)}</strong>
                <CaseStatusChip status={c.status} />
              </span>
              <span>{c.booking ? `${c.booking.bookingNumber} · ${c.booking.serviceName}` : t('cases.noBooking')}</span>
              {c.category && <span>{categoryLabel(t, c.category)}</span>}
              <span className={styles.muted}>
                {c.side === 'AboutMe' && <>{t('cases.aboutYou')} · </>}
                {t('cases.lastUpdate', { when: formatDayTime(c.lastUpdateAtUtc, i18n.language) })}
              </span>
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
  )
}
