import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { payouts } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { date, dateTime, money } from '../components/format'
import { Card, PageHeader } from '../components/Page'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { accountStatusLabels, settlementMethodLabels } from './labels'

type Row = Schemas['EarningRow']

/** AD-19 provider statement: per booking gross, commission, net, payment and payout status — the figures the provider sees. */
export default function ProviderStatementPage() {
  const { id = '' } = useParams()
  const list = useListParams()
  const range = { from: list.get('from'), to: list.get('to') }
  const result = useQuery({
    queryKey: ['statement', id, range, list.page, list.pageSize],
    queryFn: () => payouts.statement(id, { ...range, page: list.page, pageSize: list.pageSize }),
    placeholderData: (p) => p,
  })
  if (result.isLoading) return <LoadingState rows={8} />
  if (result.error || !result.data) return <ErrorState error={result.error} onRetry={() => result.refetch()} />
  const d = result.data
  const s = d.summary
  const columns: Column<Row>[] = [
    { key: 'booking', header: 'Booking', cell: (r) => <div className={styles.stack}><Link to={`/bookings/${r.bookingPublicId}`}>{r.bookingNumber}</Link><span className="muted">{r.service}{r.member?.firstName ? ` · ${r.member.firstName}` : ''}</span></div> },
    { key: 'done', header: 'Completed', cell: (r) => dateTime(r.completedAtUtc) },
    { key: 'method', header: 'Paid by', cell: (r) => r.method },
    { key: 'gross', header: 'Gross', align: 'right', cell: (r) => money(r.gross) },
    { key: 'commission', header: 'Commission', align: 'right', cell: (r) => `${money(r.commission)} (${r.commissionPercent}%)` },
    { key: 'net', header: 'Net', align: 'right', cell: (r) => <strong>{money(r.net)}</strong> },
    { key: 'status', header: 'Payment · payout', cell: (r) => <div className={styles.stack}><StatusChip status={r.paymentStatus} /><span className="muted">{r.payoutStatus ?? '—'}{r.payoutDate ? ` · ${date(r.payoutDate)}` : ''}</span></div> },
  ]
  return (
    <>
      <p><Link to="/money/payouts?tab=balances">← Provider balances</Link></p>
      <PageHeader title="Provider statement" subtitle={s ? `${date(s.from)} – ${date(s.to)}` : undefined} />
      <div className={styles.filters}>
        <label className={styles.inline}>From <input type="date" value={range.from ?? ''} onChange={(e) => list.update({ from: e.target.value })} /></label>
        <label className={styles.inline}>to <input type="date" value={range.to ?? ''} onChange={(e) => list.update({ to: e.target.value })} /></label>
      </div>
      {s && (
        <div className={styles.grid2}>
          <Card title="This period">
            <dl className={styles.facts}>
              <dt>Gross</dt><dd>{money(s.gross)}</dd>
              <dt>Commission</dt><dd>{money(s.commission)}</dd>
              <dt>Net</dt><dd>{money(s.net)}</dd>
              <dt>Cash commission owed</dt><dd>{money(s.cashCommissionOwed)}</dd>
            </dl>
          </Card>
          {s.nextPayout && (
            <Card title="Next payout">
              <dl className={styles.facts}>
                <dt>Expected</dt><dd>{date(s.nextPayout.expectedDate)}</dd>
                <dt>For</dt><dd>{date(s.nextPayout.periodStart)} – {date(s.nextPayout.periodEnd)}</dd>
                <dt>Estimate</dt><dd>{money(s.nextPayout.estimatedAmount)}</dd>
                {s.nextPayout.heldAmount ? <><dt>Held</dt><dd>{money(s.nextPayout.heldAmount)}</dd></> : null}
                <dt>Payout account</dt><dd>{s.nextPayout.payoutAccountStatus && s.nextPayout.payoutAccountStatus !== 'Missing' ? accountStatusLabels[s.nextPayout.payoutAccountStatus] ?? s.nextPayout.payoutAccountStatus : 'None'}</dd>
              </dl>
            </Card>
          )}
        </div>
      )}
      <Card title="Bookings">
        {(d.items?.length ?? 0) === 0 ? <EmptyState message="No completed bookings in this period." /> : (
          <>
            <DataTable caption="Earnings by booking" columns={columns} rows={d.items ?? []} rowKey={(r) => r.bookingPublicId!} />
            <Pager page={list.page} pageSize={list.pageSize} total={d.totalCount ?? 0}
              onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
          </>
        )}
      </Card>
      {((d.deductions?.length ?? 0) > 0 || (s?.settlements?.length ?? 0) > 0) && (
        <div className={styles.grid2}>
          <Card title="Taken from payouts">
            {(d.deductions?.length ?? 0) === 0 ? <p className="muted">Nothing.</p> : (
              <ul className={styles.list}>{d.deductions!.map((x, i) => <li key={i}><span>{x.type} {x.bookingNumber ? `· ${x.bookingNumber}` : ''}</span><span>{money(x.amount)}{x.payoutDate ? ` · ${date(x.payoutDate)}` : ''}</span></li>)}</ul>
            )}
          </Card>
          <Card title="Commission paid in">
            {(s?.settlements?.length ?? 0) === 0 ? <p className="muted">Nothing.</p> : (
              <ul className={styles.list}>{s!.settlements!.map((x, i) => <li key={i}><span>{money(x.amount)} · {settlementMethodLabels[x.method ?? ''] ?? x.method}{x.reference ? ` · ${x.reference}` : ''}</span><span className="muted">{dateTime(x.recordedAtUtc)}</span></li>)}</ul>
            )}
          </Card>
        </div>
      )}
    </>
  )
}
