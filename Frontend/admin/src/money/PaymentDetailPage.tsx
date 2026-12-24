import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { payments } from '../api/endpoints'
import { StatusChip } from '../components/Chip'
import { dateTime, money } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { LedgerTable, TransactionList } from './LedgerTable'
import { paymentStatusLabels, purposeLabels, refundMethodLabels, refundStatusLabels } from './labels'

/** AD-17: one payment — amounts, messages from the payment company, refunds and its ledger entries. */
export default function PaymentDetailPage() {
  const { id = '' } = useParams()
  const detail = useQuery({ queryKey: ['payment', id], queryFn: () => payments.detail(id) })
  if (detail.isLoading) return <LoadingState rows={8} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const d = detail.data
  const p = d.payment!
  const cashDiffers = d.cashRecordedAmount != null && d.customerConfirmedAmount != null && d.cashRecordedAmount !== d.customerConfirmedAmount

  return (
    <>
      <p><Link to="/money/payments">← Payments</Link></p>
      <PageHeader title={`${purposeLabels[p.purpose ?? ''] ?? p.purpose} · ${money(p.amount)}`} subtitle={
        <span className={styles.headerMeta}>
          <StatusChip status={p.status} label={paymentStatusLabels[p.status ?? '']} />
          <span>Booking <Link to={`/bookings/${d.bookingPublicId}`}>{p.bookingNumber}</Link></span>
          <span>· {p.method === 'Online' ? `Online${p.onlineProvider ? ` (${p.onlineProvider})` : ''}` : 'Cash'}</span>
        </span>
      } />
      {cashDiffers && <Banner tone="warning">The provider recorded {money(d.cashRecordedAmount)} in cash but the customer confirmed {money(d.customerConfirmedAmount)}. Settle it on the Reconciliation tab.</Banner>}
      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title="Ledger"><LedgerTable lines={d.ledger ?? []} /></Card>
          <Card title="Refunds">
            {(d.refunds?.length ?? 0) === 0 ? <p className="muted">No refunds.</p> : (
              <ul className={styles.list}>
                {d.refunds!.map((r) => (
                  <li key={r.refundPublicId}>
                    <span><Link to={`/money/refunds/${r.refundPublicId}`}>{money(r.amount)}</Link> · {refundMethodLabels[r.method ?? ''] ?? r.method}</span>
                    <StatusChip status={r.status} label={refundStatusLabels[r.status ?? '']} />
                  </li>
                ))}
              </ul>
            )}
          </Card>
        </div>
        <aside className={styles.side}>
          <Card title="Amounts">
            <dl className={styles.facts}>
              <dt>Amount</dt><dd>{money(p.amount)}</dd>
              {d.cashRecordedAmount != null && <><dt>Cash recorded</dt><dd>{money(d.cashRecordedAmount)}</dd></>}
              {d.customerConfirmedAmount != null && <><dt>Customer confirmed</dt><dd>{money(d.customerConfirmedAmount)}</dd></>}
              <dt>Paid</dt><dd>{dateTime(d.paidAtUtc)}</dd>
              <dt>Confirmed</dt><dd>{dateTime(p.verifiedAtUtc)}</dd>
              <dt>Tries</dt><dd>{p.attemptCount}</dd>
              {p.receiptNumber && <><dt>Receipt</dt><dd>{p.receiptNumber}</dd></>}
            </dl>
          </Card>
          <Card title="Payment company"><TransactionList items={d.transactions ?? []} /></Card>
        </aside>
      </div>
    </>
  )
}
