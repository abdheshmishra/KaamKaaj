import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { people } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { count, words } from '../components/format'
import { PageHeader } from '../components/Page'
import { SearchForm } from '../components/SearchForm'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { providerStatuses } from './labels'

type Item = Schemas['AdminProviderItem']

const tabs = [
  { key: '', label: 'All providers' },
  { key: 'Individual', label: 'Individual workers' },
  { key: 'Company', label: 'Companies' },
] as const

/** AD-07: providers — individual workers and companies. */
export default function ProvidersPage() {
  const navigate = useNavigate()
  const list = useListParams()
  const [search, setSearch] = useState('')
  const type = list.get('type') ?? ''
  const status = list.get('status')

  const body: Schemas['ProviderSearchRequest'] = {
    q: search || null,
    filters: { type: type ? [type] : [], status: status ? [status] : [], categoryId: null, wardId: null },
    page: list.page, pageSize: list.pageSize,
  }
  const providers = useQuery({ queryKey: ['providers', body], queryFn: () => people.searchProviders(body), placeholderData: (p) => p })

  const columns: Column<Item>[] = [
    { key: 'name', header: 'Provider', cell: (r) => <strong>{r.displayName}</strong> },
    { key: 'type', header: 'Type', cell: (r) => <Chip tone="neutral">{r.type === 'Company' ? `Company · ${r.memberCount ?? 0} members` : 'Individual'}</Chip> },
    { key: 'status', header: 'Status', cell: (r) => <StatusChip status={r.status} /> },
    {
      key: 'rating', header: 'Rating', align: 'right', cell: (r) => r.ratingCount
        ? <span className="num">★ {r.ratingAverage?.toFixed(1)} <span className="muted">({count(r.ratingCount)})</span></span>
        : <span className="muted">No ratings</span>,
    },
    { key: 'jobs', header: 'Jobs done', align: 'right', cell: (r) => <span className="num">{count(r.completedJobCount)}</span> },
    { key: 'badges', header: 'Badges', cell: (r) => (r.badges?.length ? r.badges.map((b) => <Chip key={b} tone="success">{words(b)}</Chip>) : <span className="muted">—</span>) },
  ]

  const data = providers.data
  return (
    <>
      <PageHeader title="Providers & companies" subtitle="Approved and applying providers. Verification decisions are in the verification queue." />
      <div className={styles.tabs} role="tablist" aria-label="Provider type">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={type === t.key} className={type === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ type: t.key || null })}>{t.label}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <label className={styles.inline}>Status
          <select className={styles.selectInline} value={status ?? ''} onChange={(e) => list.update({ status: e.target.value })}>
            <option value="">Any</option>
            {providerStatuses.map((s) => <option key={s} value={s}>{words(s)}</option>)}
          </select>
        </label>
        <SearchForm placeholder="Name, company, registration no." label="Search providers" onSearch={(text) => { setSearch(text); list.update({}) }} />
      </div>

      {providers.isLoading && <LoadingState rows={10} />}
      {providers.error && !data && <ErrorState error={providers.error} onRetry={() => providers.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && (list.filtered || search
        ? <EmptyState message="No providers match these filters." action={<Button variant="secondary" onClick={() => { setSearch(''); list.clear() }}>Clear filters</Button>} />
        : <EmptyState title="No providers yet" message="Providers appear here when they apply." />)}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Providers" columns={columns} rows={data.items ?? []} rowKey={(r) => r.providerPublicId!}
            onRowClick={(r) => navigate(`/people/providers/${r.providerPublicId}`)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}
