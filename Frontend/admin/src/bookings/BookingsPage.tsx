import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { bookings, type BookingFilters } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { dateTime, money } from '../components/format'
import { PageHeader } from '../components/Page'
import { SearchForm } from '../components/SearchForm'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { bookingStatusLabels, bookingTypeLabels } from './labels'

type Item = Schemas['AdminBookingItem']

const tabs: { key: string; label: string; set: Record<string, string | null> }[] = [
  { key: 'all', label: 'All', set: {} },
  { key: 'active', label: 'Active', set: { active: 'true' } },
  { key: 'confirm', label: 'Waiting for confirmation', set: { status: 'WorkSubmitted' } },
  { key: 'disputed', label: 'Problem reported', set: { status: 'Disputed' } },
  { key: 'completed', label: 'Completed', set: { status: 'Completed' } },
  { key: 'cancelled', label: 'Cancelled', set: { status: 'Cancelled' } },
]

function tabOf(get: (k: string) => string | undefined): string {
  if (get('active') === 'true') return 'active'
  const status = get('status')
  return { WorkSubmitted: 'confirm', Disputed: 'disputed', Completed: 'completed', Cancelled: 'cancelled' }[status ?? ''] ?? (status ? '' : 'all')
}

/** AD-08: all bookings, filtered in the address (shareable); a name / phone / booking number search goes in the body. */
export default function BookingsPage() {
  const navigate = useNavigate()
  const list = useListParams()
  const [search, setSearch] = useState('')
  const from = list.get('createdFrom')
  const to = list.get('createdTo')
  const dateError = from && to && from > to ? 'The start date must be on or before the end date.' : null
  const num = (k: string) => (list.get(k) ? Number(list.get(k)) : undefined)

  const filters: BookingFilters = {
    status: list.get('status'), type: list.get('type'), paymentMethod: list.get('paymentMethod'), providerType: list.get('providerType'),
    createdFrom: from, createdTo: to, hasOpenCase: list.flag('hasOpenCase') || undefined,
    unpaidCancellationFee: list.flag('unpaidCancellationFee') || undefined, active: list.flag('active') || undefined,
    awaitingConfirmationHours: num('awaitingConfirmationHours'), unassignedWithinHours: num('unassignedWithinHours'),
    wardId: num('wardId'), municipalityId: num('municipalityId'),
    sort: list.get('sort') ?? 'createdAtUtc:desc', page: list.page, pageSize: list.pageSize,
  }
  const result = useQuery({
    queryKey: ['bookings', filters, search],
    queryFn: () => (search ? bookings.search(search, filters) : bookings.list(filters)),
    enabled: !dateError,
    placeholderData: (p) => p,
  })

  const columns: Column<Item>[] = [
    { key: 'number', header: 'Booking', cell: (r) => <div className={styles.stack}><strong className={styles.ref}>{r.bookingNumber}</strong><span className="muted">{r.service}</span></div> },
    { key: 'customer', header: 'Customer', cell: (r) => r.customerName ?? '—' },
    { key: 'provider', header: 'Provider', cell: (r) => <div className={styles.stack}><span>{r.providerName ?? '—'}</span>{r.memberName && <span className="muted">{r.memberName}</span>}</div> },
    { key: 'slot', header: 'Slot', sortKey: 'slotStartUtc', cell: (r) => dateTime(r.slotStartUtc) },
    {
      key: 'status', header: 'Status', cell: (r) => (
        <span><StatusChip status={r.status} label={bookingStatusLabels[r.status ?? '']} />{r.hasOpenCase && <> <Chip tone="danger">Open case</Chip></>}</span>
      ),
    },
    { key: 'total', header: 'Total', align: 'right', cell: (r) => <div className={styles.stack}><span className="num">{money(r.total)}</span><span className="muted">{r.paymentMethod}{r.paymentStatus ? ` · ${r.paymentStatus}` : ''}</span></div> },
    { key: 'created', header: 'Created', sortKey: 'createdAtUtc', cell: (r) => dateTime(r.createdAtUtc) },
  ]

  const sortKey = (filters.sort ?? '').split(':')[0]
  const descending = (filters.sort ?? '').endsWith(':desc')
  const current = tabOf(list.get)
  const data = result.data
  return (
    <>
      <PageHeader title="Bookings" subtitle="Every booking. Pick one to see its timeline, money and cases." />
      <div className={styles.tabs} role="tablist" aria-label="Booking group">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={current === t.key} className={current === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ status: null, active: null, awaitingConfirmationHours: null, unassignedWithinHours: null, ...t.set })}>{t.label}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <label className={styles.inline}>Type
          <select className={styles.selectInline} value={filters.type ?? ''} onChange={(e) => list.update({ type: e.target.value })}>
            <option value="">Any</option>
            {Object.entries(bookingTypeLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Payment
          <select className={styles.selectInline} value={filters.paymentMethod ?? ''} onChange={(e) => list.update({ paymentMethod: e.target.value })}>
            <option value="">Any</option><option value="Cash">Cash</option><option value="Online">Online</option>
          </select>
        </label>
        <label className={styles.inline}>Provider
          <select className={styles.selectInline} value={filters.providerType ?? ''} onChange={(e) => list.update({ providerType: e.target.value })}>
            <option value="">Any</option><option value="Individual">Individual</option><option value="Company">Company</option>
          </select>
        </label>
        <label className={styles.inline}>Created from <input type="date" value={from ?? ''} onChange={(e) => list.update({ createdFrom: e.target.value })} /></label>
        <label className={styles.inline}>to <input type="date" value={to ?? ''} onChange={(e) => list.update({ createdTo: e.target.value })} /></label>
        <label className={styles.inline}><input type="checkbox" checked={list.flag('hasOpenCase')} onChange={(e) => list.update({ hasOpenCase: e.target.checked ? 'true' : null })} />Open case</label>
        <label className={styles.inline}><input type="checkbox" checked={list.flag('unpaidCancellationFee')} onChange={(e) => list.update({ unpaidCancellationFee: e.target.checked ? 'true' : null })} />Unpaid cancellation fee</label>
        <SearchForm placeholder="Booking no., name, phone" label="Search bookings" onSearch={(text) => { setSearch(text); list.update({}) }} />
      </div>
      {filters.unassignedWithinHours && <p className="muted">Company jobs with no team member, starting within {filters.unassignedWithinHours} hours.</p>}
      {filters.awaitingConfirmationHours && <p className="muted">Waiting for the customer to confirm for more than {filters.awaitingConfirmationHours} hours.</p>}
      {dateError && <p className={styles.filterError} role="alert">{dateError}</p>}

      {result.isLoading && <LoadingState rows={10} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && (list.filtered || search
        ? <EmptyState message="No bookings match these filters." action={<Button variant="secondary" onClick={() => { setSearch(''); list.clear() }}>Clear filters</Button>} />
        : <EmptyState title="No bookings yet" message="Bookings appear here when customers book." />)}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Bookings" columns={columns} rows={data.items ?? []} rowKey={(r) => r.bookingPublicId!}
            onRowClick={(r) => navigate(`/bookings/${r.bookingPublicId}`)}
            sort={{ key: sortKey, descending }}
            onSort={(key) => list.update({ sort: `${key}:${key === sortKey && !descending ? 'desc' : key === sortKey ? 'asc' : 'desc'}` }, false)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}
