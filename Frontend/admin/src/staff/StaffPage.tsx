import { useQuery } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { staff } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { dateTime } from '../components/format'
import { PageHeader } from '../components/Page'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { roleLabels } from './labels'

type Row = Schemas['StaffListItem']

/** AD-16 staff list: role, permissions count, status and last sign-in. */
export default function StaffPage() {
  const navigate = useNavigate()
  const list = useListParams()
  const filters = { role: list.get('role'), status: list.get('status'), page: list.page, pageSize: list.pageSize }
  const result = useQuery({ queryKey: ['staff', filters], queryFn: () => staff.list(filters), placeholderData: (p) => p })
  const columns: Column<Row>[] = [
    { key: 'name', header: 'Name', cell: (r) => <div className={styles.stack}><strong>{r.name}{r.isMe && <> <Chip>You</Chip></>}</strong><span className="muted">{r.email}</span></div> },
    { key: 'role', header: 'Role', cell: (r) => roleLabels[r.role ?? ''] ?? r.role },
    { key: 'permissions', header: 'Permissions', align: 'right', cell: (r) => r.permissions?.length ?? 0 },
    { key: 'status', header: 'Status', cell: (r) => <span className={styles.toolbar}><StatusChip status={r.status} />
      {r.passwordSetupPending && <Chip tone="warning">Password not set</Chip>}
      {r.lockedUntilUtc && new Date(r.lockedUntilUtc) > new Date() && <Chip tone="danger">Locked</Chip>}</span> },
    { key: 'login', header: 'Last sign-in', cell: (r) => dateTime(r.lastLoginAtUtc) },
  ]
  const data = result.data
  return (
    <>
      <PageHeader title="Staff" subtitle="Admins and support agents. Every change asks for a reason and is logged."
        actions={<Button onClick={() => navigate('/staff/new')}>Add staff member</Button>} />
      <div className={styles.filters}>
        <label className={styles.inline}>Role
          <select className={styles.selectInline} value={filters.role ?? ''} onChange={(e) => list.update({ role: e.target.value })}>
            <option value="">Any</option><option value="Admin">Admin</option><option value="SupportAgent">Support agent</option>
          </select>
        </label>
        <label className={styles.inline}>Status
          <select className={styles.selectInline} value={filters.status ?? ''} onChange={(e) => list.update({ status: e.target.value })}>
            <option value="">Any</option><option value="Active">Active</option><option value="Deactivated">Deactivated</option>
          </select>
        </label>
      </div>
      {result.isLoading && <LoadingState rows={5} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && <EmptyState message="No staff match these filters." />}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Staff" columns={columns} rows={data.items ?? []} rowKey={(r) => r.userPublicId!}
            onRowClick={(r) => navigate(`/staff/${r.userPublicId}`)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}
