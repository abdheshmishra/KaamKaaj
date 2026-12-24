import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { support, type SupportFilters } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { ageSince } from '../components/format'
import { PageHeader } from '../components/Page'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { caseStatusLabels, caseTypeLabels, roleLabels } from '../cases/labels'
import { SlaChip } from '../cases/SlaChip'

type Item = Schemas['SupportCaseItem']

const tabs = [
  { key: 'needs-response', label: 'Needs my response' },
  { key: 'awaiting-information', label: 'Waiting for information' },
  { key: 'recommended', label: 'Recommended' },
  { key: 'closed', label: 'Closed' },
] as const

/** SP-01: the cases assigned to me, most urgent first. */
export default function MyCasesPage() {
  const navigate = useNavigate()
  const list = useListParams()
  const tab = list.get('tab') ?? 'needs-response'
  const filters: SupportFilters = { tab, type: list.get('type'), sla: list.get('sla'), page: list.page, pageSize: list.pageSize }
  const result = useQuery({ queryKey: ['my-cases', filters], queryFn: () => support.list(filters), placeholderData: (p) => p })

  const columns: Column<Item>[] = [
    { key: 'case', header: 'Case', cell: (r) => <div className={styles.stack}><strong className={styles.ref}>{r.caseNumber}</strong><span className="muted">{caseTypeLabels[r.type ?? ''] ?? r.type}</span></div> },
    { key: 'booking', header: 'Booking', cell: (r) => r.bookingNumber ? <span className={styles.ref}>{r.bookingNumber}</span> : <span className="muted">—</span> },
    { key: 'raised', header: 'Raised by', cell: (r) => <div className={styles.stack}><span>{r.raisedBy?.firstName ?? '—'}</span><span className="muted">{roleLabels[r.raisedBy?.role ?? ''] ?? r.raisedBy?.role}</span></div> },
    { key: 'status', header: 'Status', cell: (r) => <StatusChip status={r.status} label={caseStatusLabels[r.status ?? '']} /> },
    { key: 'sla', header: 'Resolution target', cell: (r) => <SlaChip dueUtc={r.resolutionDueAtUtc} status={r.slaStatus} /> },
    { key: 'updated', header: 'Last update', cell: (r) => r.lastUpdateAtUtc ? `${ageSince(r.lastUpdateAtUtc)} ago` : '—' },
  ]

  const data = result.data
  return (
    <>
      <PageHeader title="My cases" subtitle="Cases assigned to you. Answer, ask for information, and recommend an outcome — an admin decides." />
      <div className={styles.tabs} role="tablist" aria-label="Case group">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={tab === t.key} className={tab === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ tab: t.key === 'needs-response' ? null : t.key })}>{t.label}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <label className={styles.inline}>Type
          <select className={styles.selectInline} value={filters.type ?? ''} onChange={(e) => list.update({ type: e.target.value })}>
            <option value="">Any</option>
            {Object.entries(caseTypeLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Timing
          <select className={styles.selectInline} value={filters.sla ?? ''} onChange={(e) => list.update({ sla: e.target.value })}>
            <option value="">Any</option><option value="Overdue">Overdue</option><option value="AtRisk">At risk</option><option value="OnTime">On time</option>
          </select>
        </label>
      </div>

      {result.isLoading && <LoadingState rows={8} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && (list.get('type') || list.get('sla')
        ? <EmptyState message="No cases match these filters." action={<Button variant="secondary" onClick={() => list.update({ type: null, sla: null })}>Clear filters</Button>} />
        : <EmptyState title="Nothing here" message={tab === 'needs-response' ? 'No case is waiting for you. New ones appear when an admin assigns them.' : 'No cases in this group.'} />)}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="My cases" columns={columns} rows={data.items ?? []} rowKey={(r) => r.casePublicId!}
            onRowClick={(r) => navigate(`/support/cases/${r.casePublicId}`)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}
