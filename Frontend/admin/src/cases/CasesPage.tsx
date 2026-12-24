import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { cases, type CaseFilters } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { ageSince, minutesUntil } from '../components/format'
import { PageHeader } from '../components/Page'
import { SearchForm } from '../components/SearchForm'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { AssignDialog } from './CaseDialogs'
import { caseStatusLabels, caseTypeLabels, roleLabels } from './labels'
import { SlaChip } from './SlaChip'

type Item = Schemas['AdminCaseItem']

const tabs = [
  { key: 'unassigned', label: 'Unassigned' },
  { key: 'open', label: 'Open' },
  { key: 'escalated', label: 'Escalated' },
  { key: 'resolved', label: 'Resolved' },
  { key: 'rejected', label: 'Rejected' },
  { key: 'all', label: 'All' },
] as const

/** AD-09: the case queue — most urgent first by resolution target; assign one or many to support agents. */
export default function CasesPage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const canAssign = useCan('cases.assign')
  const list = useListParams()
  const [search, setSearch] = useState('')
  const [selected, setSelected] = useState<Set<string>>(new Set())
  const [assigning, setAssigning] = useState(false)
  const status = list.get('status')
  const tab = list.get('tab') ?? (status || list.get('assignee') ? undefined : 'open')

  const filters: CaseFilters = {
    tab, status, type: list.get('type'), raisedBy: list.get('raisedBy'), assignee: list.get('assignee'),
    slaAtRisk: list.flag('slaAtRisk') || undefined, from: list.get('from'), to: list.get('to'),
    sort: list.get('sort') ?? 'resolutionDueAtUtc:asc', page: list.page, pageSize: list.pageSize,
  }
  const result = useQuery({
    queryKey: ['cases', filters, search],
    queryFn: () => (search ? cases.search(search, filters) : cases.list(filters)),
    placeholderData: (p) => p,
  })

  function toggle(id: string) {
    const next = new Set(selected)
    if (next.has(id)) next.delete(id)
    else next.add(id)
    setSelected(next)
  }

  const rows = result.data?.items ?? []
  const assignable = rows.filter((r) => !['Resolved', 'Rejected'].includes(r.status ?? ''))
  const columns: Column<Item>[] = [
    ...(canAssign ? [{
      key: 'pick', header: 'Select', width: '56px', cell: (r: Item) => assignable.includes(r) ? (
        <input type="checkbox" aria-label={`Select ${r.caseNumber}`} checked={selected.has(r.casePublicId!)}
          onClick={(e) => e.stopPropagation()} onKeyDown={(e) => e.stopPropagation()} onChange={() => toggle(r.casePublicId!)} />
      ) : null,
    }] : []),
    { key: 'case', header: 'Case', cell: (r) => <div className={styles.stack}><strong className={styles.ref}>{r.caseNumber}</strong><span className="muted">{caseTypeLabels[r.type ?? ''] ?? r.type}</span></div> },
    { key: 'booking', header: 'Booking', cell: (r) => r.bookingNumber ? <span className={styles.ref}>{r.bookingNumber}</span> : <span className="muted">—</span> },
    { key: 'raised', header: 'Raised by', cell: (r) => <div className={styles.stack}><span>{r.raisedBy?.firstName ?? '—'}</span><span className="muted">{roleLabels[r.raisedBy?.role ?? ''] ?? r.raisedBy?.role}</span></div> },
    {
      key: 'status', header: 'Status', cell: (r) => (
        <span>
          <StatusChip status={r.status} label={caseStatusLabels[r.status ?? '']} />
          {r.escalated && <> <Chip tone="danger">Escalated</Chip></>}
          {r.recommendation && <> <Chip tone="brand">Recommended</Chip></>}
          {r.paymentsPaused && <> <Chip tone="warning">Payout paused</Chip></>}
        </span>
      ),
    },
    { key: 'agent', header: 'Agent', cell: (r) => r.assignedAgent?.name ?? <span className="muted">Unassigned</span> },
    {
      key: 'sla', header: 'Resolution target', sortKey: 'resolutionDueAtUtc', cell: (r) => (
        <div className={styles.stack}>
          <SlaChip dueUtc={r.resolutionDueAtUtc} overdue={r.overdue} />
          {!r.firstRespondedAtUtc && r.firstResponseDueAtUtc && <span className="muted">No first reply · {minutesUntil(r.firstResponseDueAtUtc) < 0 ? `late ${ageSince(r.firstResponseDueAtUtc)}` : 'due soon'}</span>}
        </div>
      ),
    },
  ]

  const sortKey = (filters.sort ?? '').split(':')[0]
  const descending = (filters.sort ?? '').endsWith(':desc')
  const data = result.data
  const picked = [...selected].filter((id) => assignable.some((r) => r.casePublicId === id))
  return (
    <>
      <PageHeader title="Cases" subtitle="Problems, disputes and support requests. Most urgent first." />
      <div className={styles.tabs} role="tablist" aria-label="Case group">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={tab === t.key} className={tab === t.key ? styles.tabOn : ''}
            onClick={() => { setSelected(new Set()); list.update({ tab: t.key, status: null, assignee: null }) }}>{t.label}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <label className={styles.inline}>Type
          <select className={styles.selectInline} value={filters.type ?? ''} onChange={(e) => list.update({ type: e.target.value })}>
            <option value="">Any</option>
            {Object.entries(caseTypeLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Raised by
          <select className={styles.selectInline} value={filters.raisedBy ?? ''} onChange={(e) => list.update({ raisedBy: e.target.value })}>
            <option value="">Anyone</option><option value="Customer">Customer</option><option value="Provider">Provider</option><option value="System">System</option>
          </select>
        </label>
        <label className={styles.inline}><input type="checkbox" checked={list.flag('slaAtRisk')} onChange={(e) => list.update({ slaAtRisk: e.target.checked ? 'true' : null })} />Late or at risk</label>
        <SearchForm placeholder="Case no., booking no., name" label="Search cases" onSearch={(text) => { setSearch(text); list.update({}) }} />
      </div>
      {(status || list.get('assignee')) && (
        <p className="muted">Showing {status ? `status ${status.split(',').map((s) => caseStatusLabels[s] ?? s).join(', ')}` : ''}{list.get('assignee') === 'none' ? ' · not assigned' : ''}. <Button small variant="ghost" onClick={() => list.update({ status: null, assignee: null, tab: 'open' })}>Show the open tab</Button></p>
      )}
      {canAssign && picked.length > 0 && (
        <div className={styles.toolbar} role="region" aria-label="Selected cases">
          <strong>{picked.length} selected</strong>
          <Button small onClick={() => setAssigning(true)}>Assign to an agent</Button>
          <Button small variant="ghost" onClick={() => setSelected(new Set())}>Clear selection</Button>
        </div>
      )}

      {result.isLoading && <LoadingState rows={10} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && rows.length === 0 && (list.filtered || search
        ? <EmptyState message="No cases match these filters." action={<Button variant="secondary" onClick={() => { setSearch(''); list.clear() }}>Clear filters</Button>} />
        : <EmptyState title="No open cases" message="New problems and support requests appear here." />)}
      {data && rows.length > 0 && (
        <>
          <DataTable caption="Cases" columns={columns} rows={rows} rowKey={(r) => r.casePublicId!}
            onRowClick={(r) => navigate(`/cases/${r.casePublicId}`)}
            sort={{ key: sortKey, descending }}
            onSort={(key) => list.update({ sort: `${key}:${key === sortKey && !descending ? 'desc' : 'asc'}` }, false)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
      <AssignDialog open={assigning} label={`${picked.length} case${picked.length === 1 ? '' : 's'}`} onClose={() => setAssigning(false)}
        onAssign={async (agentId, note, key) => {
          const answer = await cases.assignMany(picked, agentId, note, key)
          const failed = answer.failed?.length ?? 0
          showToast(failed ? `${answer.assigned?.length ?? 0} assigned · ${failed} could not be (already settled or changed)` : `${answer.assigned?.length ?? 0} assigned`, failed ? 'info' : 'success')
          setSelected(new Set())
          await queryClient.invalidateQueries({ queryKey: ['cases'] })
        }} />
    </>
  )
}
