import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { dashboard } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip } from '../components/Chip'
import { TextField } from '../components/Field'
import { addDays, age, count, dateTime, money, today, words } from '../components/format'
import { PageHeader } from '../components/Page'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import styles from './Dashboard.module.css'

type Range = 'today' | '7' | '30' | 'custom'

const cardText: Record<string, { label: string; tone: string }> = {
  pendingKyc: { label: 'Pending verification', tone: 'brand' },
  openCases: { label: 'Open disputes & complaints', tone: 'danger' },
  unassignedCases: { label: 'Unassigned cases', tone: 'warning' },
  completionFollowUps: { label: 'Completion follow-ups', tone: 'warning' },
  companyJobsUnassigned: { label: 'Company jobs without a member (< 2 h)', tone: 'danger' },
  paymentExceptions: { label: 'Payment exceptions', tone: 'warning' },
  payoutsDue: { label: 'Payouts due', tone: 'info' },
  openFraudFlags: { label: 'Open fraud flags', tone: 'danger' },
}

/** Lists built so far; the other cards link once their screens exist (steps 10.7, 10.8). */
/** Screens built so far for each drill-down resource; the rest (payments, payouts) come with step 10.8. */
const drillDownScreens: Record<string, string> = {
  bookings: '/bookings', cases: '/cases', 'fraud-flags': '/trust/flags',
  'payments/reconciliation': '/money/payments?tab=differences', 'payouts/balances': '/money/payouts?tab=balances',
}

function drillDownPath(card: Schemas['DashboardCard']): string | null {
  if (card.key === 'pendingKyc') return '/kyc'
  const screen = drillDownScreens[card.drillDown?.resource ?? '']
  if (!screen) return null
  const query = typeof card.drillDown?.query === 'string' ? card.drillDown.query : ''
  return query ? `${screen}${screen.includes('?') ? '&' : '?'}${query}` : screen
}

const statusLabels: Record<string, string> = {
  Requested: 'Waiting for provider', Assigned: 'Assigned', Accepted: 'Confirmed', WorkerEnRoute: 'On the way', Arrived: 'Arrived',
  Inspection: 'Inspecting', QuotationPending: 'Quote sent', QuotationApproved: 'Quote approved', InProgress: 'In progress',
  WorkSubmitted: 'Waiting for customer confirmation', Disputed: 'Problem reported',
}
const statusTone: Record<string, string> = { Requested: 'warning', WorkSubmitted: 'warning', QuotationPending: 'warning', Disputed: 'danger' }

function rangeDates(range: Range, custom: { from: string; to: string }): { from: string; to: string } {
  const end = today()
  if (range === 'today') return { from: end, to: end }
  if (range === '7') return { from: addDays(end, -6), to: end }
  if (range === '30') return { from: addDays(end, -29), to: end }
  return custom
}

function customError(from: string, to: string): string | null {
  if (!from || !to) return 'Choose both dates.'
  if (from > to) return 'The start date must be on or before the end date.'
  if (to > today()) return "The end date can't be in the future."
  const days = (new Date(to).getTime() - new Date(from).getTime()) / 86_400_000 + 1
  if (days > 366) return 'Choose at most 366 days.'
  return null
}

/** AD-01: needs-action queues now, KPIs for the chosen range, and active bookings by status. */
export default function DashboardPage() {
  const online = useOnline()
  const [range, setRange] = useState<Range>('30')
  const [custom, setCustom] = useState({ from: addDays(today(), -6), to: today() })
  const invalid = range === 'custom' ? customError(custom.from, custom.to) : null
  const { from, to } = rangeDates(range, custom)
  const view = useQuery({
    queryKey: ['dashboard', from, to], queryFn: () => dashboard.get(from, to), enabled: !invalid, placeholderData: (previous) => previous,
  })

  const data = view.data
  const cards = data?.needsAction ?? []
  const kpis = data?.kpis ?? {}
  const statuses = data?.activeByStatus ?? []
  const maxStatus = Math.max(1, ...statuses.map((s) => s.count ?? 0))
  const nothingPending = cards.length > 0 && cards.every((c) => (c.count ?? 0) === 0)

  return (
    <>
      <PageHeader title="Dashboard"
        subtitle={data ? `Last updated ${dateTime(data.generatedAtUtc)}` : 'Kathmandu time'}
        actions={<>
          <div className={styles.segments} role="group" aria-label="Date range">
            {([['today', 'Today'], ['7', 'Last 7 days'], ['30', 'Last 30 days'], ['custom', 'Custom']] as [Range, string][]).map(([value, label]) => (
              <button key={value} type="button" aria-pressed={range === value} className={range === value ? styles.on : ''}
                onClick={() => setRange(value)}>{label}</button>
            ))}
          </div>
          <Button variant="secondary" small onClick={() => view.refetch()} busy={view.isFetching} disabled={!online || !!invalid}
            aria-label="Refresh">↻ Refresh</Button>
        </>} />

      {range === 'custom' && (
        <div className={styles.custom}>
          <TextField label="From" type="date" value={custom.from} max={today()} onChange={(e) => setCustom({ ...custom, from: e.target.value })} />
          <TextField label="To" type="date" value={custom.to} max={today()} onChange={(e) => setCustom({ ...custom, to: e.target.value })} />
          {invalid && <p className={styles.invalid} role="alert">{invalid}</p>}
        </div>
      )}

      {view.isLoading && <LoadingState rows={8} />}
      {view.error && !data && <ErrorState error={view.error} onRetry={() => view.refetch()} />}

      {data && (
        <>
          {cards.length > 0 && (
            <section aria-labelledby="needs-action">
              <div className={styles.sectionHead}>
                <h2 id="needs-action">Needs action</h2>
                {nothingPending && <Chip tone="success">No pending work</Chip>}
              </div>
              <div className={styles.cards}>
                {cards.map((card) => {
                  const text = cardText[card.key ?? ''] ?? { label: words(card.key), tone: 'info' }
                  const path = drillDownPath(card)
                  const body = (
                    <>
                      <span className={styles.cardLabel}>{text.label}</span>
                      <span className={`${styles.cardCount} num`}>{count(card.count)}</span>
                      <span className={styles.cardMeta}>
                        {card.split && Object.keys(card.split).length > 0
                          ? Object.entries(card.split).filter(([, n]) => n > 0).map(([k, n]) => `${words(k)} ${n}`).join(' · ') || 'None waiting'
                          : (card.count ?? 0) > 0 && card.oldestAgeMinutes != null ? `Oldest ${age(card.oldestAgeMinutes)}` : (card.count ? '' : 'None waiting')}
                        {card.split && card.oldestAgeMinutes != null && (card.count ?? 0) > 0 ? ` · oldest ${age(card.oldestAgeMinutes)}` : ''}
                      </span>
                    </>
                  )
                  const className = `${styles.card} ${styles[`tone_${text.tone}`]} ${(card.count ?? 0) === 0 ? styles.zero : ''}`
                  return path
                    ? <Link key={card.key} to={path} className={`${className} ${styles.linkCard}`}>{body}</Link>
                    : <div key={card.key} className={className}>{body}</div>
                })}
              </div>
            </section>
          )}

          <section aria-labelledby="kpis">
            <h2 id="kpis" className={styles.sectionTitle}>Key figures <span className="muted">· {from === to ? from : `${from} to ${to}`}</span></h2>
            <div className={styles.kpis}>
              {'newUsers' in kpis && <Kpi label="New users" value={count(kpis.newUsers.value)} />}
              {'completedBookings' in kpis && <Kpi label="Completed bookings" value={count(kpis.completedBookings.value)} />}
              {'gmv' in kpis && <Kpi label="Gross value (GMV)" value={money(kpis.gmv.value)} accent />}
              {'cancellations' in kpis && (
                <Kpi label="Cancellations" value={count(kpis.cancellations.value)}
                  note={Object.entries(kpis.cancellations.byParty ?? {}).map(([party, n]) => `${party} ${n}`).join(' · ') || 'None'} />
              )}
              {'activeBookings' in kpis && <Kpi label="Active bookings" value={count(kpis.activeBookings.value)} note="Right now" />}
            </div>
          </section>

          {'activeBookings' in kpis && (
            <section className={styles.panel} aria-labelledby="by-status">
              <h2 id="by-status">Active bookings by status</h2>
              {statuses.length === 0 ? <p className="muted">No active bookings right now.</p> : (
                <table className={styles.statusTable}>
                  <caption className="visually-hidden">Active bookings by status</caption>
                  <tbody>
                    {statuses.map((s) => (
                      <tr key={s.status}>
                        <th scope="row"><Chip tone={(statusTone[s.status ?? ''] ?? 'info') as 'info'}>{statusLabels[s.status ?? ''] ?? words(s.status)}</Chip></th>
                        <td className={styles.barCell}><span className={styles.bar} style={{ width: `${((s.count ?? 0) / maxStatus) * 100}%` }} /></td>
                        <td className="num">{count(s.count)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </section>
          )}
          <p className={styles.footnote}>Figures are calculated from booking, payment and user records.</p>
        </>
      )}
    </>
  )
}

function Kpi({ label, value, note, accent = false }: { label: string; value: string; note?: string; accent?: boolean }) {
  return (
    <div className={`${styles.kpi} ${accent ? styles.kpiAccent : ''}`}>
      <span className={styles.kpiLabel}>{label}</span>
      <span className={`${styles.kpiValue} num`}>{value}</span>
      {note && <span className={styles.kpiNote}>{note}</span>}
    </div>
  )
}
