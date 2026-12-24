import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { fraud, type FlagFilters } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { ageSince, dateTime, words } from '../components/format'
import { PageHeader } from '../components/Page'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { flagTypeLabels, targetLabels } from './labels'

type Item = Schemas['AdminFlagItem']

const tabs = [{ key: 'Open', label: 'Open' }, { key: 'Actioned', label: 'Actioned' }, { key: 'Dismissed', label: 'Dismissed' }, { key: 'all', label: 'All' }] as const

/** AD-12: fraud flags from the rules and from staff; newest first. */
export default function FraudFlagsPage() {
  const navigate = useNavigate()
  const list = useListParams()
  const status = list.get('status') ?? 'Open'
  const filters: FlagFilters = {
    status: status === 'all' ? undefined : status, source: list.get('source'), severity: list.get('severity'),
    targetType: list.get('targetType'), from: list.get('from'), to: list.get('to'), page: list.page, pageSize: list.pageSize,
  }
  const result = useQuery({ queryKey: ['flags', filters], queryFn: () => fraud.list(filters), placeholderData: (p) => p })

  const columns: Column<Item>[] = [
    { key: 'type', header: 'Flag', cell: (r) => <div className={styles.stack}><strong>{flagTypeLabels[r.flagType ?? ''] ?? words(r.flagType)}</strong><span className="muted">{r.source === 'Rule' ? 'Automatic rule' : 'Added by staff'}</span></div> },
    { key: 'target', header: 'About', cell: (r) => <div className={styles.stack}><span>{r.target?.label ?? '—'}</span><span className="muted">{targetLabels[r.target?.type ?? ''] ?? r.target?.type}</span></div> },
    { key: 'severity', header: 'Severity', cell: (r) => <StatusChip status={r.severity} /> },
    { key: 'status', header: 'Status', cell: (r) => <StatusChip status={r.status} /> },
    { key: 'created', header: 'Raised', cell: (r) => <div className={styles.stack}><span>{dateTime(r.createdAtUtc)}</span><span className="muted">{ageSince(r.createdAtUtc)} ago</span></div> },
  ]

  const data = result.data
  return (
    <>
      <PageHeader title="Fraud flags" subtitle={data?.openCount != null ? `${data.openCount} open. A flag blocks nothing by itself — decide the action on the person or provider.` : undefined} />
      <div className={styles.tabs} role="tablist" aria-label="Flag status">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={status === t.key} className={status === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ status: t.key === 'Open' ? null : t.key })}>{t.label}{t.key === 'Open' && data?.openCount ? <> <Chip tone="danger">{data.openCount}</Chip></> : null}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <label className={styles.inline}>Source
          <select className={styles.selectInline} value={filters.source ?? ''} onChange={(e) => list.update({ source: e.target.value })}>
            <option value="">Any</option><option value="Rule">Automatic rule</option><option value="Admin">Staff</option>
          </select>
        </label>
        <label className={styles.inline}>Severity
          <select className={styles.selectInline} value={filters.severity ?? ''} onChange={(e) => list.update({ severity: e.target.value })}>
            <option value="">Any</option><option value="High">High</option><option value="Medium">Medium</option><option value="Low">Low</option>
          </select>
        </label>
        <label className={styles.inline}>About
          <select className={styles.selectInline} value={filters.targetType ?? ''} onChange={(e) => list.update({ targetType: e.target.value })}>
            <option value="">Anything</option><option value="User">A person</option><option value="Provider">A provider</option><option value="Booking">A booking</option>
          </select>
        </label>
        <label className={styles.inline}>From <input type="date" value={filters.from ?? ''} onChange={(e) => list.update({ from: e.target.value })} /></label>
        <label className={styles.inline}>to <input type="date" value={filters.to ?? ''} onChange={(e) => list.update({ to: e.target.value })} /></label>
      </div>

      {result.isLoading && <LoadingState rows={8} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && (list.filtered
        ? <EmptyState message="No flags match these filters." action={<Button variant="secondary" onClick={list.clear}>Clear filters</Button>} />
        : <EmptyState title="No open flags" message="Flags appear here when a rule notices a pattern or staff add one." />)}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Fraud flags" columns={columns} rows={data.items ?? []} rowKey={(r) => r.flagPublicId!}
            onRowClick={(r) => navigate(`/trust/flags/${r.flagPublicId}`)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}
