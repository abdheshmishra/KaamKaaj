import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { refunds } from '../api/endpoints'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { StatusChip } from '../components/Chip'
import { SelectField, TextField } from '../components/Field'
import { dateTime, money, today } from '../components/format'
import { Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { LedgerTable, TransactionList } from './LedgerTable'
import { purposeLabels, refundMethodLabels, refundStatusLabels } from './labels'

type Action = 'approve' | 'decline' | 'manual' | null

/** AD-11 refund panel: approve an online refund, record a manual transfer for cash, or decline. */
export default function RefundDetailPage() {
  const { id = '' } = useParams()
  const online = useOnline()
  const canApprove = useCan('refunds.approve')
  const queryClient = useQueryClient()
  const detail = useQuery({ queryKey: ['refund', id], queryFn: () => refunds.detail(id) })
  const [action, setAction] = useState<Action>(null)
  const [transferType, setTransferType] = useState('Bank')
  const [reference, setReference] = useState('')
  const [transferDate, setTransferDate] = useState(today())

  if (detail.isLoading) return <LoadingState rows={8} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const { data: d, etag } = detail.data
  const r = d.refund!
  const manual = r.method === 'ManualTransfer'
  const canAct = canApprove && online
  const approvable = !manual && (r.status === 'Requested' || r.status === 'Failed')
  const recordable = manual && r.status === 'Requested'

  async function done(message: string) {
    showToast(message)
    setAction(null)
    await queryClient.invalidateQueries({ queryKey: ['refunds'] })
    await detail.refetch()
  }

  return (
    <>
      <p><Link to="/money/payments?tab=refunds">← Refunds</Link></p>
      <PageHeader title={`Refund ${money(r.amount)}`} subtitle={
        <span className={styles.headerMeta}>
          <StatusChip status={r.status} label={refundStatusLabels[r.status ?? '']} />
          <span>Booking {r.bookingNumber} · {refundMethodLabels[r.method ?? ''] ?? r.method} · requested {dateTime(r.requestedAtUtc)}</span>
        </span>
      } />
      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title="Refund">
            <dl className={styles.facts}>
              <dt>Amount</dt><dd>{money(r.amount)}</dd>
              <dt>Who pays</dt><dd>{r.faultParty === 'Provider' ? 'Provider — taken back from their payouts' : 'Platform'}</dd>
              <dt>Commission given back</dt><dd>{money(r.commissionReversed)}</dd>
              {r.reference && <><dt>Transfer reference</dt><dd>{r.reference}</dd></>}
              {d.note && <><dt>Note</dt><dd>{d.note}</dd></>}
              {r.recoverFromProvider && <><dt>Recovered so far</dt><dd>{money(d.recoveredSoFar)} · {money(d.remaining)} left</dd></>}
            </dl>
          </Card>
          <Card title="Ledger"><LedgerTable lines={d.ledger ?? []} /></Card>
        </div>
        <aside className={styles.side}>
          <Card title="Decision">
            <div className={styles.actionsGrid}>
              {approvable && <Button disabled={!canAct} onClick={() => setAction('approve')}>{r.status === 'Failed' ? 'Try the refund again' : 'Approve refund'}</Button>}
              {recordable && <Button disabled={!canAct} onClick={() => setAction('manual')}>Record manual refund</Button>}
              {r.status === 'Requested' && <Button variant="danger" disabled={!canAct} onClick={() => setAction('decline')}>Decline</Button>}
              {!approvable && !recordable && r.status !== 'Requested' && <p className="muted">Nothing to decide on this refund.</p>}
              {!canApprove && (approvable || recordable) && <p className="muted">Approving refunds needs the refund approval permission.</p>}
            </div>
          </Card>
          <Card title="Payment">
            <dl className={styles.facts}>
              <dt>For</dt><dd><Link to={`/money/payments/${d.payment?.paymentPublicId}`}>{purposeLabels[d.payment?.purpose ?? ''] ?? d.payment?.purpose}</Link></dd>
              <dt>Amount</dt><dd>{money(d.payment?.amount)}</dd>
              <dt>Method</dt><dd>{d.payment?.method}</dd>
              <dt>Status</dt><dd><StatusChip status={d.payment?.status} /></dd>
            </dl>
          </Card>
          <Card title="Payment company"><TransactionList items={d.transactions ?? []} /></Card>
        </aside>
      </div>

      <SensitiveDialog open={action === 'approve'} title="Approve refund" actionLabel="Approve refund"
        consequence={<>Refund <strong>{money(r.amount)}</strong> on booking {r.bookingNumber} through the payment company. The status updates when the company confirms. A failed refund can be tried again; it is never paid twice.</>}
        onClose={() => setAction(null)} onReload={() => detail.refetch()}
        onConfirm={async (reason, key) => { const res = await refunds.approve(id, reason, etag, key); await done(res.status === 'Processed' ? 'Refund sent' : `Refund ${refundStatusLabels[res.status ?? '']?.toLowerCase() ?? res.status}`) }} />

      <SensitiveDialog open={action === 'decline'} title="Decline refund" actionLabel="Decline" variant="danger"
        consequence={<>Decline the refund of {money(r.amount)} on booking {r.bookingNumber}. No money moves.</>}
        onClose={() => setAction(null)} onReload={() => detail.refetch()}
        onConfirm={async (reason, key) => { await refunds.decline(id, reason, etag, key); await done('Refund declined') }} />

      <SensitiveDialog open={action === 'manual'} title="Record manual refund" actionLabel="Record refund"
        canConfirm={reference.trim().length > 0 && !!transferDate && transferDate <= today()}
        consequence={<>Record that <strong>{money(r.amount)}</strong> was sent to the customer outside the platform.{r.recoverFromProvider ? ' This amount will be taken back from the provider\'s next payouts.' : ''} Only the transfer reference is kept — never an account number.</>}
        onClose={() => setAction(null)} onReload={() => detail.refetch()}
        onConfirm={async (reason, key) => {
          await refunds.recordManual(id, { transferType, transferReference: reference.trim(), transferDate, amount: r.amount }, reason, etag, key)
          await done('Manual refund recorded')
        }}>
        <SelectField label="Sent by" value={transferType} onChange={(e) => setTransferType(e.target.value)}>
          <option value="Bank">Bank transfer</option><option value="Wallet">Wallet</option>
        </SelectField>
        <TextField label="Transfer reference" value={reference} maxLength={100} onChange={(e) => setReference(e.target.value)} />
        <TextField label="Transfer date" type="date" value={transferDate} max={today()} onChange={(e) => setTransferDate(e.target.value)} />
        <p className="muted">Amount: {money(r.amount)} (the refund's amount).</p>
      </SensitiveDialog>
    </>
  )
}
