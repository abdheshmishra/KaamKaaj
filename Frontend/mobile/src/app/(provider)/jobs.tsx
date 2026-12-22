import { useInfiniteQuery } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../../api/client'
import { companyApi, companyJobViews, type CompanyJobView } from '../../api/company'
import { workApi, type JobView } from '../../api/work'
import { useMe } from '../../auth/useMe'
import { AppText } from '../../components/AppText'
import { Button } from '../../components/Button'
import { Screen } from '../../components/Screen'
import { Segments } from '../../components/Segments'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { useRefreshOnFocus } from '../../lib/useRefreshOnFocus'
import { JobCard, RequestCard } from '../../work/jobParts'

type View = JobView | CompanyJobView

/**
 * P-10 My jobs: New (individual workers: booking requests and quote requests), Today, Upcoming, Past. Each opens
 * its detail to answer (P-11) and do the job (P-13). Company admins see the company inbox instead (CO-05): New ·
 * Needs action · Active · Past.
 */
export default function Jobs() {
  const { t } = useTranslation()
  const me = useMe()
  const { tab, at } = useLocalSearchParams<{ tab?: string; at?: string }>()
  const role = me.data?.activeRole
  const company = role === 'CompanyAdmin'
  const views: View[] = company ? companyJobViews : role === 'IndividualWorker' ? ['inbox', 'today', 'upcoming', 'past'] : ['today', 'upcoming', 'past']
  // A tile on Home opens a tab (tab + the moment it was tapped); a tab picked here wins until the next tile tap.
  const opened = `${tab}-${at}`
  const [picked, setPicked] = useState<{ opened: string; view: View } | null>(null)
  const wanted = picked?.opened === opened ? picked.view : (tab as View | undefined)
  const shown = wanted && views.includes(wanted) ? wanted : views[0]
  const setView = (view: View) => setPicked({ opened, view })

  return (
    <Screen title={t('work.jobsTitle')}>
      {!me.data ? <LoadingState /> : (
        <>
          <Segments label={t('work.jobsTitle')} value={shown} onChange={setView} testID="view"
            options={views.map((v) => ({ value: v, label: t(company ? `company.tab.${v}` : `work.tab.${v}`) }))} />
          <JobList key={`${company}-${shown}`} view={shown} company={company} />
        </>
      )}
    </Screen>
  )
}

function JobList({ view, company }: { view: View; company: boolean }) {
  const { t } = useTranslation()
  const list = useInfiniteQuery({
    queryKey: ['work', 'jobs', company ? 'company' : 'own', view, 'all'],
    queryFn: ({ pageParam }) => company ? companyApi.jobs(view as CompanyJobView, pageParam) : workApi.jobs(view as JobView, pageParam),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  })
  useRefreshOnFocus(list.refetch)
  if (list.isPending) return <LoadingState />
  if (list.error instanceof ApiError && list.error.code === 'PROVIDER_NOT_APPROVED') {
    return <EmptyState message={t('work.empty.notApproved')} action={{ label: t('apply.home.seeApplication'), onPress: () => router.push('/apply/review') }} />
  }
  if (list.isError) return <ErrorState error={list.error} onRetry={() => void list.refetch()} />
  const items = list.data.pages.flatMap((p) => p.items)
  const requests = list.data.pages[0].jobRequests ?? []
  const onDuty = list.data.pages[0].onDuty
  if (items.length === 0 && requests.length === 0) {
    return <EmptyState message={t(company ? `company.empty.${view}` : view === 'inbox' && !onDuty ? 'work.empty.offDuty' : `work.empty.${view}`)} />
  }
  const headed = view === 'inbox' || (company && view === 'new' && requests.length > 0)
  return (
    <>
      {requests.length > 0 && <AppText variant="h2">{t('work.quoteRequests')}</AppText>}
      {requests.map((r) => <RequestCard key={r.publicId} request={r} />)}
      {items.length > 0 && headed && <AppText variant="h2">{t('work.bookingRequests')}</AppText>}
      {items.map((job) => <JobCard key={job.publicId} job={job} />)}
      {list.hasNextPage && (
        <Button variant="secondary" label={t('work.loadMore')} busy={list.isFetchingNextPage} onPress={() => void list.fetchNextPage()} />
      )}
    </>
  )
}
