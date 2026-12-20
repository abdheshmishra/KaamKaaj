import { useInfiniteQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router'
import { ApiError } from '../api/client'
import { buttonClass } from '../components/buttonClass'
import { companyApi, companyJobViews, type CompanyJobView } from '../api/company'
import { workApi, type JobView } from '../api/work'
import { useMe } from '../auth/useMe'
import { Button } from '../components/Button'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import tabs from '../pages/BookingsPage.module.css'
import { JobCard, RequestCard } from './JobParts'
import styles from './Work.module.css'

/**
 * P-10 My jobs: New (individual workers: booking requests and quote requests), Today, Upcoming, Past. Each opens
 * its detail to answer (P-11) and do the job (P-13). Company admins see the company inbox instead (CO-05): New ·
 * Needs action (choose a member, extra work flagged) · Active · Past.
 */
export function WorkJobsPage() {
  const { t } = useTranslation()
  const me = useMe()
  const [params, setParams] = useSearchParams()
  const company = me.data?.activeRole === 'CompanyAdmin'
  const views: (JobView | CompanyJobView)[] = company ? companyJobViews : me.data?.activeRole === 'IndividualWorker'
    ? ['inbox', 'today', 'upcoming', 'past'] : ['today', 'upcoming', 'past']
  const asked = params.get('tab') as JobView | CompanyJobView | null
  const view = asked && views.includes(asked) ? asked : views[0]

  return (
    <>
      <h1>{t('work.jobsTitle')}</h1>
      <div role="tablist" aria-label={t('work.jobsTitle')} className={tabs.tabs}>
        {views.map((v) => (
          <button key={v} role="tab" type="button" id={`tab-${v}`} aria-selected={view === v} aria-controls="jobs-panel"
            className={tabs.tab} onClick={() => setParams({ tab: v }, { replace: true })}>{t(company ? `company.tab.${v}` : `work.tab.${v}`)}</button>
        ))}
      </div>
      <div role="tabpanel" id="jobs-panel" aria-labelledby={`tab-${view}`}>
        <JobList view={view} company={company} />
      </div>
    </>
  )
}

function JobList({ view, company }: { view: JobView | CompanyJobView; company: boolean }) {
  const { t } = useTranslation()
  const list = useInfiniteQuery({
    queryKey: ['work', 'jobs', company ? 'company' : 'own', view, 'all'],
    queryFn: ({ pageParam }) => company ? companyApi.jobs(view as CompanyJobView, pageParam) : workApi.jobs(view as JobView, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  if (list.isPending) return <LoadingState />
  if (list.error instanceof ApiError && list.error.code === 'PROVIDER_NOT_APPROVED') {
    return <EmptyState message={t('work.empty.notApproved')} action={<Link className={buttonClass()} to="/work/apply">{t('apply.home.seeApplication')}</Link>} />
  }
  if (list.isError) return <ErrorState error={list.error} onRetry={() => void list.refetch()} />
  const items = list.data.pages.flatMap((p) => p.items)
  const requests = list.data.pages[0].jobRequests ?? []
  const onDuty = list.data.pages[0].onDuty
  if (items.length === 0 && requests.length === 0) {
    return <EmptyState message={t(company ? `company.empty.${view}` : view === 'inbox' && !onDuty ? 'work.empty.offDuty' : `work.empty.${view}`)} />
  }
  return (
    <>
      {requests.length > 0 && (
        <section aria-labelledby="requests-title">
          <h2 id="requests-title">{t('work.quoteRequests')}</h2>
          <ul className={styles.list}>{requests.map((r) => <li key={r.publicId}><RequestCard request={r} /></li>)}</ul>
        </section>
      )}
      {items.length > 0 && (
        <section aria-labelledby={view === 'inbox' || (company && view === 'new' && requests.length > 0) ? 'bookings-title' : undefined}>
          {(view === 'inbox' || (company && view === 'new' && requests.length > 0)) && <h2 id="bookings-title">{t('work.bookingRequests')}</h2>}
          <ul className={styles.list}>{items.map((job) => <li key={job.publicId}><JobCard job={job} /></li>)}</ul>
        </section>
      )}
      {list.hasNextPage && (
        <Button variant="secondary" disabled={list.isFetchingNextPage} onClick={() => void list.fetchNextPage()}>
          {t('work.loadMore')}
        </Button>
      )}
    </>
  )
}
