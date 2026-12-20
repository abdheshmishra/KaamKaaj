import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { companyApi } from '../api/company'
import { workApi } from '../api/work'
import { dutyKey, jobsKey } from './queryKeys'
import { useMe } from '../auth/useMe'
import { ApplicationHome } from '../apply/ApplicationHome'
import { mainApplication, useApplication, useMyApplications } from '../apply/useApplication'
import { Banner } from '../components/Form'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { nepalDateOf, nepalToday } from '../format/format'
import { localDigits } from '../i18n'
import { JobCard } from './JobParts'
import styles from './Work.module.css'

/**
 * Provider home. Until the sign-up is approved it shows the application (jobs and duty are refused before then);
 * a re-review round of an approved provider keeps the normal home (D-079).
 */
export function WorkHomePage() {
  const me = useMe()
  const mine = useMyApplications()
  const main = mine.data ? mainApplication(mine.data.items, me.data?.activeRole) : undefined
  const pending = main && main.status !== 'Approved' ? main : undefined
  const app = useApplication(pending?.applicationId)
  if (mine.isError) return <ErrorState error={mine.error} onRetry={() => void mine.refetch()} />
  if (mine.isPending || (pending && app.isPending)) return <LoadingState />
  if (app.isError) return <ErrorState error={app.error} onRetry={() => void app.refetch()} />
  if (app.data && !app.data.data.isReReview) return <ApplicationHome app={app.data.data} />
  return <WorkHome />
}

/**
 * Approved provider home (P-10 header, D-076): greeting, on/off duty, how many new requests and jobs, and today's
 * jobs. Company admins have no duty switch or personal inbox: they see the company inbox counts and their team
 * (CO-05, CO-03).
 */
function WorkHome() {
  const { t, i18n } = useTranslation()
  const me = useMe()
  const role = me.data?.activeRole
  const firstName = me.data?.fullName?.trim().split(/\s+/)[0]
  const hasInbox = role === 'IndividualWorker'
  const company = role === 'CompanyAdmin'
  const hasDuty = role === 'IndividualWorker' || role === 'CompanyMember'
  const inbox = useQuery({ queryKey: jobsKey('inbox'), queryFn: () => workApi.jobs('inbox'), enabled: hasInbox })
  // A company has no own 'today' list: today's jobs are its active jobs that start today (Nepal time).
  const today = useQuery({
    queryKey: company ? ['work', 'jobs', 'company', 'active', 'today'] : jobsKey('today'),
    queryFn: company
      ? async () => {
        const list = await companyApi.jobs('active')
        return { ...list, items: list.items.filter((job) => job.slotStartUtc && nepalDateOf(job.slotStartUtc) === nepalToday()) }
      }
      : () => workApi.jobs('today'),
    enabled: role !== undefined,
  })
  const upcoming = useQuery({ queryKey: jobsKey('upcoming'), queryFn: () => workApi.jobs('upcoming'), enabled: !company })
  const companyNew = useQuery({ queryKey: ['work', 'jobs', 'company', 'new', 'home'], queryFn: () => companyApi.jobs('new'), enabled: company })
  const companyAction = useQuery({ queryKey: ['work', 'jobs', 'company', 'needs-action', 'home'], queryFn: () => companyApi.jobs('needs-action'), enabled: company })
  const newCount = inbox.data
    ? inbox.data.items.length + (inbox.data.jobRequests ?? []).filter((r) => r.myResponse === 'Pending').length
    : null

  const companyNewCount = companyNew.data
    ? companyNew.data.items.length + (companyNew.data.jobRequests ?? []).filter((r) => r.myResponse === 'Pending').length
    : undefined
  const tiles: { view: string; label: string; count: number | null | undefined }[] = company ? [
    { view: 'new', label: t('company.tab.new'), count: companyNewCount },
    { view: 'needs-action', label: t('company.tab.needs-action'), count: companyAction.data?.items.length },
    { view: 'today', label: t('work.tab.today'), count: today.data?.items.length },
  ] : [
    ...(hasInbox ? [{ view: 'inbox' as const, label: t('work.tab.inbox'), count: newCount }] : []),
    { view: 'today', label: t('work.tab.today'), count: today.data?.items.length },
    { view: 'upcoming', label: t('work.tab.upcoming'), count: upcoming.data?.items.length },
  ]

  return (
    <>
      <section className={styles.hero} aria-labelledby="work-title">
        <p className={styles.kicker}>{t('work.kicker')}</p>
        <h1 id="work-title">{firstName ? t('home.greeting', { name: firstName }) : t('work.title')}</h1>
        {hasDuty ? <DutySwitch /> : <p>{t('work.adminIntro')}</p>}
        {company && <p style={{ marginTop: 'var(--space-3)' }}><Link className={styles.dutyButton} to="/work/team">{t('company.team.open')}</Link></p>}
      </section>

      <ul className={styles.stats}>
        {tiles.map((tile) => (
          <li key={tile.view}>
            <Link className={styles.stat} to={`/work/jobs?tab=${company && tile.view === 'today' ? 'active' : tile.view}`}>
              <span className={styles.statCount} aria-hidden={tile.count === undefined || tile.count === null}>
                {tile.count === undefined || tile.count === null ? '…' : localDigits(tile.count, i18n.language)}
              </span>
              <span>{tile.label}</span>
            </Link>
          </li>
        ))}
      </ul>

      <section aria-labelledby="today-title">
        <h2 id="today-title">{t('work.todayTitle')}</h2>
        {today.isPending ? <LoadingState /> : today.isError
          ? <ErrorState error={today.error} onRetry={() => void today.refetch()} />
          : today.data.items.length === 0 ? <EmptyState message={t('work.empty.today')} />
            : <ul className={styles.list}>{today.data.items.map((job) => <li key={job.publicId}><JobCard job={job} /></li>)}</ul>}
      </section>
    </>
  )
}

/** On duty = new requests can reach me (FR-WRK-009). Saved with the version the API sent (If-Match). */
function DutySwitch() {
  const { t } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const duty = useQuery({ queryKey: dutyKey, queryFn: workApi.duty })
  const save = useMutation({
    mutationFn: (isOnDuty: boolean) => workApi.setDuty(isOnDuty, duty.data?.etag ?? null),
    onSuccess: (fresh) => {
      queryClient.setQueryData(dutyKey, fresh)
      void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
    },
  })

  if (duty.isPending) return <p>{t('state.loading')}</p>
  if (duty.isError) return <ErrorState error={duty.error} onRetry={() => void duty.refetch()} />
  const on = duty.data.data.isOnDuty
  return (
    <div className={styles.duty}>
      <p className={styles.dutyState} role="status">
        <span className={`${styles.dot} ${on ? styles.dotOn : ''}`} aria-hidden="true" />
        {t(on ? 'work.duty.on' : 'work.duty.off')}
      </p>
      <button type="button" className={styles.dutyButton} aria-pressed={on} disabled={!online || save.isPending}
        onClick={() => save.mutate(!on)}>
        {t(on ? 'work.duty.goOff' : 'work.duty.goOn')}
      </button>
      {save.isError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
    </div>
  )
}
