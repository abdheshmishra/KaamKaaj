import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { newIdempotencyKey } from '../api/client'
import { payouts } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { DataTable, type Column } from '../components/DataTable'
import { Dialog } from '../components/Dialog'
import { TextField } from '../components/Field'
import { date, money, today } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { lineStatusLabels, runStatusLabels } from './labels'

type Line = Schemas['PayoutRunLine']

/** AD-19 run detail: check the draft, approve it, record each transfer (or failure), then close the run. */
export default function PayoutRunPage() {
  const { id = '' } = useParams()
  const online = useOnline()
  const canManage = useCan('payouts.manage')
  const queryClient = useQueryClient()
  const detail = useQuery({ queryKey: ['payout-run', id], queryFn: () => payouts.run(id) })
  const [approving, setApproving] = useState(false)
  const [cancelling, setCancelling] = useState(false)
  const [closing, setClosing] = useState(false)
  const [paying, setPaying] = useState<Line | null>(null)
  const [failing, setFailing] = useState<Line | null>(null)

  if (detail.isLoading) return <LoadingState rows={8} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const { data: run, etag } = detail.data
  const lines = run.lines ?? []
  const held = lines.filter((l) => l.status === 'Held')
  const pending = lines.filter((l) => l.status === 'Pending')
  const payable = lines.filter((l) => l.status !== 'Held')
  const act = canManage && online

  async function refresh(message: string) {
    showToast(message)
    await queryClient.invalidateQueries({ queryKey: ['payout-runs'] })
    await detail.refetch()
  }

  const columns: Column<Line>[] = [
    { key: 'provider', header: 'Provider', cell: (l) => <div className={styles.stack}><strong>{l.provider?.displayName}</strong><span className="muted">{l.provider?.type === 'Company' ? 'Company' : 'Individual'}</span></div> },
    { key: 'gross', header: 'Earned', align: 'right', cell: (l) => money(l.grossPayable) },
    { key: 'cash', header: 'Cash commission', align: 'right', cell: (l) => (l.cashCommissionDeducted ? `− ${money(l.cashCommissionDeducted)}` : '') },
    { key: 'recovery', header: 'Refund recovery', align: 'right', cell: (l) => (l.refundRecoveryDeducted ? `− ${money(l.refundRecoveryDeducted)}` : '') },
    { key: 'amount', header: 'To pay', align: 'right', cell: (l) => <strong>{money(l.amount)}</strong> },
    { key: 'account', header: 'Account', cell: (l) => l.account
      ? <div className={styles.stack}><span>{l.account.accountNumberMasked}</span>{l.account.holderNameMismatch && <Chip tone="danger">Name differs</Chip>}</div>
      : <Chip tone="danger">No payout account</Chip> },
    { key: 'status', header: 'Status', cell: (l) => <div className={styles.stack}><StatusChip status={l.status} label={lineStatusLabels[l.status ?? '']} />
      {l.holdReason && <span className="muted">{l.holdReason}</span>}{l.transferReference && <span className="muted">Ref. {l.transferReference}</span>}</div> },
    { key: 'act', header: '', cell: (l) => (
      <div className={styles.toolbar}>
        {run.status === 'Approved' && l.status === 'Pending' && <Button small disabled={!act} onClick={() => setPaying(l)}>Record transfer</Button>}
        {run.status === 'Approved' && (l.status === 'Pending' || l.status === 'Paid') && <Button small variant="secondary" disabled={!act} onClick={() => setFailing(l)}>Mark failed</Button>}
      </div>
    ) },
  ]

  return (
    <>
      <p><Link to="/money/payouts">← Payouts</Link></p>
      <PageHeader title={`Payout ${date(run.periodStart)} – ${date(run.periodEnd)}`} subtitle={
        <span className={styles.headerMeta}>
          <StatusChip status={run.status} label={runStatusLabels[run.status ?? '']} />
          <span>Pay on {date(run.payoutDate)} · {payable.length} providers · {money(run.totalAmount)}{held.length ? ` · ${held.length} held` : ''}</span>
        </span>
      } actions={canManage ? (
        <div className={styles.toolbar}>
          {run.status === 'Draft' && <Button variant="secondary" disabled={!online} onClick={() => setCancelling(true)}>Cancel run</Button>}
          {run.status === 'Draft' && <Button disabled={!online} onClick={() => setApproving(true)}>Approve run</Button>}
          {run.status === 'Approved' && <Button disabled={!online || pending.length > 0} onClick={() => setClosing(true)}>Close run</Button>}
        </div>
      ) : undefined} />
      {run.status === 'Draft' && <Banner>Draft: nothing is paid. Check the lines, then approve. Held lines (open dispute or payout account under review) are left out. If the amounts changed, cancel the run and prepare the week again.</Banner>}
      {run.status === 'Cancelled' && <Banner>This draft was cancelled; nothing was paid. The week can be prepared again.</Banner>}
      {run.status === 'Approved' && pending.length > 0 && <Banner>Make each transfer outside the platform, then record its reference here. {pending.length} still to record.</Banner>}
      {run.status === 'Approved' && pending.length === 0 && <Banner>Every line is recorded. Close the run to finish it; failed lines carry over to the next run.</Banner>}
      <Card>
        {lines.length === 0 ? <p className="muted">No provider was owed money for this week.</p>
          : <DataTable caption="Payout lines" columns={columns} rows={lines} rowKey={(l) => l.payoutPublicId!} />}
      </Card>

      <SensitiveDialog open={approving} title="Approve payout" actionLabel="Approve payout"
        consequence={<>Approve the payout of <strong>{money(run.totalAmount)}</strong> to {payable.length} providers for {date(run.periodStart)} – {date(run.periodEnd)}.{held.length ? ` ${held.length} held lines are left out.` : ''} If the amounts changed since the draft was made, the server refuses.</>}
        onClose={() => setApproving(false)} onReload={() => detail.refetch()}
        onConfirm={async (reason, key) => { await payouts.approve(id, run.totalAmount ?? 0, reason, etag, key); setApproving(false); await refresh('Payout approved') }} />

      <SensitiveDialog open={cancelling} title="Cancel payout run" actionLabel="Cancel run" variant="danger"
        consequence={<>Cancel the draft for {date(run.periodStart)} – {date(run.periodEnd)}. Nothing has been paid; its lines are removed and the week can be prepared again with today's amounts.</>}
        onClose={() => setCancelling(false)} onReload={() => detail.refetch()}
        onConfirm={async (reason, key) => { await payouts.cancel(id, reason, etag, key); setCancelling(false); await refresh('Payout run cancelled') }} />

      <SensitiveDialog open={!!failing} title="Mark transfer failed" actionLabel="Mark failed" variant="danger"
        consequence={<>Mark the transfer of {money(failing?.amount)} to {failing?.provider?.displayName} as failed. The amount carries over to the next run.</>}
        onClose={() => setFailing(null)} onReload={() => detail.refetch()}
        onConfirm={async (reason, key) => { await payouts.markFailed(id, failing!.payoutPublicId!, reason, failing!.etag ?? null, key); setFailing(null); await refresh('Marked failed') }} />

      {paying && <TransferDialog line={paying} runId={id} onClose={() => setPaying(null)} onDone={async () => { setPaying(null); await refresh('Transfer recorded') }} />}
      <CloseDialog open={closing} runId={id} etag={etag} total={money(run.totalAmount)} onClose={() => setClosing(false)}
        onDone={async (status) => { setClosing(false); await refresh(status === 'PartlyFailed' ? 'Run closed · some transfers failed' : 'Run closed · all paid') }} />
    </>
  )
}

function TransferDialog({ line, runId, onClose, onDone }: { line: Line; runId: string; onClose: () => void; onDone: () => Promise<void> }) {
  const [reference, setReference] = useState('')
  const [day, setDay] = useState(today())
  const [key] = useState(newIdempotencyKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  async function save() {
    setBusy(true); setError(null)
    try { await payouts.recordTransfer(runId, line.payoutPublicId!, reference.trim(), day, line.etag ?? null, key); await onDone() } catch (e) { setError(e) } finally { setBusy(false) }
  }
  return (
    <Dialog open title={`Transfer to ${line.provider?.displayName}`} onClose={onClose} busy={busy}
      footer={<><Button variant="secondary" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!reference.trim() || !day || day > today()} onClick={save}>Record transfer</Button></>}>
      <p>{money(line.amount)} to account {line.account?.accountNumberMasked}. If a dispute or payout account review started since approval, the line is held instead; if the amounts changed otherwise, the server refuses.</p>
      <TextField label="Transfer reference" value={reference} maxLength={100} onChange={(e) => setReference(e.target.value)} />
      <TextField label="Transfer date" type="date" value={day} max={today()} onChange={(e) => setDay(e.target.value)} />
      <p className="muted">This action is logged with your name, the time and your IP address.</p>
      {error ? <InlineError error={error} /> : null}
    </Dialog>
  )
}

function CloseDialog({ open, runId, etag, total, onClose, onDone }: { open: boolean; runId: string; etag: string | null; total: string; onClose: () => void; onDone: (status?: string | null) => Promise<void> }) {
  const [key] = useState(newIdempotencyKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  async function close() {
    setBusy(true); setError(null)
    try { const res = await payouts.close(runId, etag, key); await onDone(res.status) } catch (e) { setError(e) } finally { setBusy(false) }
  }
  return (
    <Dialog open={open} title="Close run" onClose={onClose} busy={busy}
      footer={<><Button variant="secondary" onClick={onClose}>Cancel</Button><Button busy={busy} onClick={close}>Close run</Button></>}>
      <p>Finish the run of {total}. It becomes Paid, or Partly failed when a transfer failed.</p>
      {error ? <InlineError error={error} /> : null}
    </Dialog>
  )
}
