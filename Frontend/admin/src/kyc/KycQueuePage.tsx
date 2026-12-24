import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { kyc, type KycFilters } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, KycStatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { ageSince, date } from '../components/format'
import { PageHeader } from '../components/Page'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import styles from './Kyc.module.css'

type Item = Schemas['KycQueueItem']

const tabs = [
  { key: '', label: 'All' },
  { key: 'Individual', label: 'Workers' },
  { key: 'Company', label: 'Companies' },
  { key: 'Member', label: 'Company members' },
] as const

const statuses = ['Submitted', 'UnderReview', 'ChangesRequested', 'Approved', 'Rejected'] as const
const statusLabels: Record<string, string> = {
  Submitted: 'Submitted', UnderReview: 'Under review', ChangesRequested: 'Changes requested', Approved: 'Approved', Rejected: 'Rejected',
}
const defaultStatuses = ['Submitted', 'UnderReview']

const typeLabels: Record<string, string> = { Individual: 'Worker', Company: 'Company', Member: 'Company member', IdChange: 'ID change' }

/** AD-02: verification queue. Non-personal filters live in the address bar; name / phone search goes in a POST body. */
export default function KycQueuePage() {
  const navigate = useNavigate()
  const online = useOnline()
  const [params, setParams] = useSearchParams()
  const [searchText, setSearchText] = useState('')
  const [search, setSearch] = useState('')
  const [searchError, setSearchError] = useState<string | null>(null)

  const filters: KycFilters = {
    type: params.get('type') ?? undefined,
    status: params.has('status') ? (params.get('status') === 'all' ? [] : (params.get('status') ?? '').split(',').filter(Boolean)) : defaultStatuses,
    from: params.get('from') ?? undefined,
    to: params.get('to') ?? undefined,
    rereview: params.get('rereview') === 'true',
    idChanged: params.get('idChanged') === 'true',
    newestFirst: params.get('sort') === 'newest',
    page: Number(params.get('page') ?? 1) || 1,
    pageSize: params.get('pageSize') === '50' ? 50 : 20,
  }
  const dateError = filters.from && filters.to && filters.from > filters.to ? 'The start date must be on or before the end date.' : null

  const list = useQuery({
    queryKey: ['kyc', filters, search],
    queryFn: () => (search ? kyc.search(search, filters) : kyc.list(filters)),
    enabled: !dateError,
    placeholderData: (previous) => previous,
  })

  function update(changes: Record<string, string | null>, resetPage = true) {
    const next = new URLSearchParams(params)
    for (const [key, value] of Object.entries(changes)) {
      if (value === null || value === '') next.delete(key)
      else next.set(key, value)
    }
    if (resetPage) next.delete('page')
    setParams(next, { replace: true })
  }

  function toggleStatus(status: string) {
    const current = new Set(filters.status)
    if (current.has(status)) current.delete(status)
    else current.add(status)
    update({ status: [...current].join(',') || 'all' })
  }

  function submitSearch(event: FormEvent) {
    event.preventDefault()
    const text = searchText.trim()
    if (text && text.length < 2) {
      setSearchError('Type at least 2 characters.')
      return
    }
    setSearchError(null)
    setSearch(text)
    update({}, true)
  }

  const filtered = params.toString() !== '' || search !== ''
  const columns: Column<Item>[] = [
    { key: 'ref', header: 'Application', cell: (r) => <span className={styles.ref}>{r.applicationPublicId?.slice(0, 8).toUpperCase()}</span> },
    {
      key: 'applicant', header: 'Applicant', cell: (r) => (
        <div className={styles.applicant}>
          <strong>{r.applicantName ?? '—'}</strong>
          <span className="muted">{r.companyName ? (r.type === 'Company' ? r.companyName : `Member of ${r.companyName}`) : r.phoneMasked}</span>
        </div>
      ),
    },
    { key: 'type', header: 'Type', cell: (r) => <Chip tone="neutral">{r.isCompanyAdminIdCheck ? 'Company admin' : typeLabels[r.type ?? ''] ?? r.type}</Chip> },
    { key: 'status', header: 'Status', cell: (r) => <KycStatusChip status={r.status} /> },
    {
      key: 'submitted', header: 'Submitted', sortKey: 'submitted', cell: (r) => (
        <div className={styles.applicant}><span>{date(r.submittedAtUtc)}</span><span className="muted">{ageSince(r.submittedAtUtc)} ago</span></div>
      ),
    },
    {
      key: 'rereview', header: 'Re-review', cell: (r) => r.rereview
        ? <Chip tone={r.bookable ? 'info' : 'warning'}>{r.bookable ? 'Bookable' : 'Not bookable — ID changed'}</Chip>
        : <span className="muted">—</span>,
    },
    { key: 'reviewer', header: 'Reviewer', cell: (r) => r.reviewerName ?? <span className="muted">—</span> },
    { key: 'docs', header: 'Documents', align: 'right', cell: (r) => <span className="num">{r.documentCount}</span> },
  ]

  const data = list.data
  return (
    <>
      <PageHeader title="Verification queue" subtitle="Oldest first by default. Pick an application to review it." />
      <div className={styles.tabs} role="tablist" aria-label="Application type">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={(filters.type ?? '') === t.key}
            className={(filters.type ?? '') === t.key ? styles.tabOn : ''} onClick={() => update({ type: t.key || null })}>{t.label}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <fieldset className={styles.statusSet} disabled={!online}>
          <legend className="visually-hidden">Status</legend>
          {statuses.map((s) => (
            <label key={s} className={filters.status?.includes(s) ? styles.pillOn : styles.pill}>
              <input type="checkbox" checked={filters.status?.includes(s) ?? false} onChange={() => toggleStatus(s)} />{statusLabels[s]}
            </label>
          ))}
        </fieldset>
        <label className={styles.inline}>From <input type="date" value={filters.from ?? ''} onChange={(e) => update({ from: e.target.value })} /></label>
        <label className={styles.inline}>To <input type="date" value={filters.to ?? ''} onChange={(e) => update({ to: e.target.value })} /></label>
        <label className={styles.inline}><input type="checkbox" checked={filters.rereview} onChange={(e) => update({ rereview: e.target.checked ? 'true' : null })} />Re-review only</label>
        <label className={styles.inline}><input type="checkbox" checked={filters.idChanged} onChange={(e) => update({ idChanged: e.target.checked ? 'true' : null })} />ID document changed</label>
        <form className={styles.search} onSubmit={submitSearch} role="search">
          <input type="search" placeholder="Name, phone last 4, reference, reg. no." value={searchText}
            onChange={(e) => setSearchText(e.target.value)} aria-label="Search applications" />
          <Button type="submit" small variant="secondary" disabled={!online}>Search</Button>
        </form>
      </div>
      {(dateError || searchError) && <p className={styles.filterError} role="alert">{dateError ?? searchError}</p>}

      {list.isLoading && <LoadingState rows={10} />}
      {list.error && !data && <ErrorState error={list.error} onRetry={() => list.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && (filtered
        ? <EmptyState message="No applications match these filters." action={<Button variant="secondary" onClick={() => { setSearch(''); setSearchText(''); setParams({}, { replace: true }) }}>Clear filters</Button>} />
        : <EmptyState title="No applications waiting" message="New applications appear here when providers submit them." />)}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Verification applications" columns={columns} rows={data.items ?? []} rowKey={(r) => r.applicationPublicId!}
            onRowClick={(r) => navigate(`/kyc/${r.applicationPublicId}`)}
            sort={{ key: 'submitted', descending: filters.newestFirst ?? false }}
            onSort={() => update({ sort: filters.newestFirst ? null : 'newest' }, false)} />
          <Pager page={filters.page} pageSize={filters.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => update({ page: String(page) }, false)} onPageSize={(size) => update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}
