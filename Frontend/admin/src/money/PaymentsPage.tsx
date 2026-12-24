import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { payments, refunds, type PaymentFilters, type RefundFilters } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { dateTime, money } from '../components/format'
import { PageHeader } from '../components/Page'
import { SearchForm } from '../components/SearchForm'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { Reconciliation } from './Reconciliation'
import { paymentStatusLabels, purposeLabels, refundMethodLabels, refundStatusLabels } from './labels'

const tabs = [
  { key: 'payments', label: 'Payments' },
  { key: 'differences', label: 'Reconciliation' },
  { key: 'refunds', label: 'Refunds' },
] as const

/** AD-17: payments, reconciliation differences and refunds. Ledger lines are on each payment and refund. */
export default function PaymentsPage() {
  const list = useListParams()
  const tab = list.get('tab') ?? 'payments'
  return (
    <>
      <PageHeader title="Payments" subtitle="Money in, differences with the payment company, and refunds. Ledger entries are never edited." />
      <div className={styles.tabs} role="tablist" aria-label="Payments view">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={tab === t.key} className={tab === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ tab: t.key === 'payments' ? null : t.key, status: null, method: null, purpose: null, type: null, date: null, faultParty: null })}>{t.label}</button>
        ))}
      </div>
      {tab === 'payments' && <PaymentList />}
      {tab === 'differences' && <Reconciliation />}
      {tab === 'refunds' && <RefundList />}
    </>
  )
}

function PaymentList() {
  const navigate = useNavigate()
  const list = useListParams()
  const [text, setText] = useState('')
  const filters: PaymentFilters = {
    status: list.get('status'), method: list.get('method'), purpose: list.get('purpose'), page: list.page, pageSize: list.pageSize,
  }
  const result = useQuery({
    queryKey: ['payments', filters, text],
    queryFn: () => (text ? payments.search(text, filters) : payments.list(filters)),
    placeholderData: (p) => p,
  })
  const columns: Column<Schemas['AdminPaymentListItem']>[] = [
    { key: 'booking', header: 'Booking', cell: (r) => <div className={styles.stack}><strong className={styles.ref}>{r.bookingNumber}</strong><span className="muted">{purposeLabels[r.purpose ?? ''] ?? r.purpose}</span></div> },
    { key: 'method', header: 'Method', cell: (r) => r.method === 'Online' ? `Online${r.onlineProvider ? ` · ${r.onlineProvider}` : ''}` : 'Cash' },
    { key: 'amount', header: 'Amount', align: 'right', cell: (r) => money(r.amount) },
    { key: 'status', header: 'Status', cell: (r) => <StatusChip status={r.status} label={paymentStatusLabels[r.status ?? '']} /> },
    { key: 'tries', header: 'Tries', align: 'right', cell: (r) => r.attemptCount },
    { key: 'verified', header: 'Confirmed', cell: (r) => <div className={styles.stack}><span>{dateTime(r.verifiedAtUtc)}</span>{r.receiptNumber && <span className="muted">Receipt {r.receiptNumber}</span>}</div> },
  ]
  const data = result.data
  return (
    <>
      <div className={styles.filters}>
        <label className={styles.inline}>Status
          <select className={styles.selectInline} value={filters.status ?? ''} onChange={(e) => list.update({ status: e.target.value })}>
            <option value="">Any</option>
            {Object.entries(paymentStatusLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Method
          <select className={styles.selectInline} value={filters.method ?? ''} onChange={(e) => list.update({ method: e.target.value })}>
            <option value="">Any</option><option value="Cash">Cash</option><option value="Online">Online</option>
          </select>
        </label>
        <label className={styles.inline}>For
          <select className={styles.selectInline} value={filters.purpose ?? ''} onChange={(e) => list.update({ purpose: e.target.value })}>
            <option value="">Anything</option>
            {Object.entries(purposeLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
        <SearchForm label="Search payments" placeholder="Booking no., receipt no., reference" onSearch={(t) => { setText(t); list.update({}) }} />
      </div>
      {result.isLoading && <LoadingState rows={8} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && <EmptyState message={list.filtered || text ? 'No payments match.' : 'No payments yet.'}
        action={list.filtered || text ? <Button variant="secondary" onClick={() => { setText(''); list.clear() }}>Clear filters</Button> : undefined} />}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Payments" columns={columns} rows={data.items ?? []} rowKey={(r) => r.paymentPublicId!}
            onRowClick={(r) => navigate(`/money/payments/${r.paymentPublicId}`)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}

function RefundList() {
  const navigate = useNavigate()
  const list = useListParams()
  const canApprove = useCan('refunds.approve')
  const status = list.get('status') ?? 'Requested'
  const filters: RefundFilters = { status: status === 'all' ? undefined : status, faultParty: list.get('faultParty'), page: list.page, pageSize: list.pageSize }
  const result = useQuery({ queryKey: ['refunds', filters], queryFn: () => refunds.list(filters), placeholderData: (p) => p })
  const columns: Column<Schemas['RefundListItem']>[] = [
    { key: 'booking', header: 'Booking', cell: (r) => <strong className={styles.ref}>{r.bookingNumber}</strong> },
    { key: 'amount', header: 'Amount', align: 'right', cell: (r) => money(r.amount) },
    { key: 'route', header: 'Route', cell: (r) => <div className={styles.stack}><span>{refundMethodLabels[r.method ?? ''] ?? r.method}</span>{r.reference && <span className="muted">Ref. {r.reference}</span>}</div> },
    { key: 'fault', header: 'Who pays', cell: (r) => r.faultParty === 'Provider' ? 'Provider' : 'Platform' },
    { key: 'status', header: 'Status', cell: (r) => <div className={styles.stack}><StatusChip status={r.status} label={refundStatusLabels[r.status ?? '']} />
      {r.recovery === 'PendingRecovery' && <StatusChip status="PendingRecovery" label="Recovering from provider" />}</div> },
    { key: 'requested', header: 'Requested', cell: (r) => dateTime(r.requestedAtUtc) },
  ]
  const data = result.data
  return (
    <>
      <div className={styles.filters}>
        <label className={styles.inline}>Status
          <select className={styles.selectInline} value={status} onChange={(e) => list.update({ status: e.target.value === 'Requested' ? null : e.target.value })}>
            {Object.entries(refundStatusLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            <option value="all">All</option>
          </select>
        </label>
        <label className={styles.inline}>Who pays
          <select className={styles.selectInline} value={filters.faultParty ?? ''} onChange={(e) => list.update({ faultParty: e.target.value })}>
            <option value="">Either</option><option value="Provider">Provider</option><option value="Platform">Platform</option>
          </select>
        </label>
      </div>
      {!canApprove && <p className="muted">You can see refunds; approving them needs the refund approval permission.</p>}
      {result.isLoading && <LoadingState rows={6} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && <EmptyState message={status === 'Requested' ? 'No refunds are waiting for approval. Refunds come from resolved cases.' : 'No refunds match.'} />}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Refunds" columns={columns} rows={data.items ?? []} rowKey={(r) => r.refundPublicId!}
            onRowClick={(r) => navigate(`/money/refunds/${r.refundPublicId}`)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}
