import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { people } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, KycStatusChip, StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { ageSince, date, words } from '../components/format'
import { PageHeader } from '../components/Page'
import { SearchForm } from '../components/SearchForm'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { roleLabels, userStatuses } from './labels'

type Item = Schemas['AdminUserItem']

const tabs = [
  { key: '', label: 'Everyone' },
  { key: 'Customer', label: 'Customers' },
  { key: 'IndividualWorker', label: 'Workers' },
  { key: 'CompanyAdmin', label: 'Company admins' },
  { key: 'CompanyMember', label: 'Company members' },
] as const

/** AD-07: customers and providers' people. Filters live in the address; the name / phone search is sent in the body. */
export default function UsersPage() {
  const navigate = useNavigate()
  const list = useListParams()
  const [search, setSearch] = useState('')
  const role = list.get('role') ?? ''
  const status = list.get('status')
  const from = list.get('from')
  const to = list.get('to')
  const dateError = from && to && from > to ? 'The start date must be on or before the end date.' : null

  const body: Schemas['UserSearchRequest'] = {
    q: search || null,
    filters: {
      role: role ? [role] : [], status: status ? [status] : [], kycStatus: list.get('kyc') ?? null,
      hasOpenFraudFlag: list.flag('flagged') || null, joinedFrom: from ?? null, joinedTo: to ?? null,
    },
    page: list.page, pageSize: list.pageSize, sort: list.get('sort') ?? 'createdAtUtc:desc',
  }
  const users = useQuery({
    queryKey: ['users', body],
    queryFn: () => people.searchUsers(body),
    enabled: !dateError,
    placeholderData: (previous) => previous,
  })

  const columns: Column<Item>[] = [
    {
      key: 'name', header: 'Name', sortKey: 'name:asc', cell: (r) => (
        <div className={styles.stack}><strong>{r.name ?? 'No name yet'}</strong><span className="muted">{r.phoneMasked}</span></div>
      ),
    },
    { key: 'roles', header: 'Roles', cell: (r) => (r.roles ?? []).map((x) => <Chip key={x} tone="neutral">{roleLabels[x] ?? words(x)}</Chip>) },
    { key: 'status', header: 'Account', cell: (r) => <StatusChip status={r.status} /> },
    { key: 'kyc', header: 'Verification', cell: (r) => r.kycStatus ? <KycStatusChip status={r.kycStatus} /> : <span className="muted">—</span> },
    { key: 'joined', header: 'Joined', sortKey: 'createdAtUtc:desc', cell: (r) => date(r.joinedAtUtc) },
    { key: 'active', header: 'Last active', cell: (r) => r.lastActiveAtUtc ? `${ageSince(r.lastActiveAtUtc)} ago` : <span className="muted">—</span> },
  ]

  const data = users.data
  const filtered = list.filtered || search !== ''
  return (
    <>
      <PageHeader title="Users" subtitle="Customers and the people behind providers. Staff accounts are not listed here." />
      <div className={styles.tabs} role="tablist" aria-label="Role">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={role === t.key} className={role === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ role: t.key || null })}>{t.label}</button>
        ))}
      </div>
      <div className={styles.filters}>
        <label className={styles.inline}>Account
          <select className={styles.selectInline} value={status ?? ''} onChange={(e) => list.update({ status: e.target.value })}>
            <option value="">Any</option>
            {userStatuses.map((s) => <option key={s} value={s}>{words(s)}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Verification
          <select className={styles.selectInline} value={list.get('kyc') ?? ''} onChange={(e) => list.update({ kyc: e.target.value })}>
            <option value="">Any</option>
            {['Submitted', 'UnderReview', 'ChangesRequested', 'Approved', 'Rejected'].map((s) => <option key={s} value={s}>{words(s)}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Joined from <input type="date" value={from ?? ''} onChange={(e) => list.update({ from: e.target.value })} /></label>
        <label className={styles.inline}>to <input type="date" value={to ?? ''} onChange={(e) => list.update({ to: e.target.value })} /></label>
        <label className={styles.inline}><input type="checkbox" checked={list.flag('flagged')} onChange={(e) => list.update({ flagged: e.target.checked ? 'true' : null })} />Open fraud flag</label>
        <SearchForm placeholder="Name, phone, last 4 digits" label="Search users" onSearch={(text) => { setSearch(text); list.update({}) }} />
      </div>
      {dateError && <p className={styles.filterError} role="alert">{dateError}</p>}

      {users.isLoading && <LoadingState rows={10} />}
      {users.error && !data && <ErrorState error={users.error} onRetry={() => users.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && (filtered
        ? <EmptyState message="No users match these filters." action={<Button variant="secondary" onClick={() => { setSearch(''); list.clear() }}>Clear filters</Button>} />
        : <EmptyState title="No users yet" message="People appear here when they sign up." />)}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Users" columns={columns} rows={data.items ?? []} rowKey={(r) => r.userPublicId!}
            onRowClick={(r) => navigate(`/people/users/${r.userPublicId}`)}
            sort={{ key: body.sort ?? '', descending: (body.sort ?? '').endsWith(':desc') }}
            onSort={(key) => list.update({ sort: key }, false)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}
