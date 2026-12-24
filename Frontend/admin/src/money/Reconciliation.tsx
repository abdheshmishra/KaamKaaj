import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { newIdempotencyKey } from '../api/client'
import { payments, type ReconciliationFilters } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { Dialog } from '../components/Dialog'
import { TextField } from '../components/Field'
import { addDays, age, date, money, today } from '../components/format'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { exceptionTypeLabels, isMoney } from './labels'

type Item = Schemas['ReconciliationItem']

/** AD-17 "Exceptions": daily comparison with the payment company's report, and cash mismatches. */
export function Reconciliation() {
  const list = useListParams()
  const online = useOnline()
  const canReconcile = useCan('payments.reconcile')
  const queryClient = useQueryClient()
  const status = list.get('status') ?? 'Open'
  const filters: ReconciliationFilters = {
    date: list.get('date'), status: status === 'all' ? undefined : status, type: list.get('type'), page: list.page, pageSize: list.pageSize,
  }
  const result = useQuery({ queryKey: ['reconciliation', filters], queryFn: () => payments.reconciliation(filters), placeholderData: (p) => p })
  const [running, setRunning] = useState(false)
  const [resolving, setResolving] = useState<Item | null>(null)

  const columns: Column<Item>[] = [
    { key: 'type', header: 'Difference', cell: (r) => <div className={styles.stack}><strong>{exceptionTypeLabels[r.type ?? ''] ?? r.type}</strong><span className="muted">Report of {date(r.runDate)}</span></div> },
    { key: 'booking', header: 'Booking', cell: (r) => r.paymentPublicId
      ? <Link to={`/money/payments/${r.paymentPublicId}`} onClick={(e) => e.stopPropagation()}>{r.bookingNumber ?? 'Payment'}</Link>
      : <span className="muted">{r.providerTxnRef ? `Ref. ${r.providerTxnRef}` : '—'}</span> },
    { key: 'platform', header: 'Platform', align: 'right', cell: (r) => money(r.platformAmount) },
    { key: 'company', header: 'Payment company', align: 'right', cell: (r) => money(r.providerAmount) },
    { key: 'diff', header: 'Difference', align: 'right', cell: (r) => money(r.difference) },
    { key: 'age', header: 'Age', cell: (r) => age(r.ageMinutes) },
    { key: 'status', header: 'Status', cell: (r) => <div className={styles.stack}><StatusChip status={r.status} />{r.resolutionNote && <span className="muted">{r.resolutionNote}</span>}</div> },
    { key: 'act', header: '', cell: (r) => r.status === 'Open' && canReconcile
      ? <Button small variant="secondary" disabled={!online} onClick={(e) => { e.stopPropagation(); setResolving(r) }}>Resolve</Button> : null },
  ]

  const data = result.data
  const run = data?.run
  return (
    <>
      <div className={styles.filters}>
        <label className={styles.inline}>Status
          <select className={styles.selectInline} value={status} onChange={(e) => list.update({ status: e.target.value === 'Open' ? null : e.target.value })}>
            <option value="Open">Open</option><option value="Resolved">Resolved</option><option value="all">All</option>
          </select>
        </label>
        <label className={styles.inline}>Type
          <select className={styles.selectInline} value={filters.type ?? ''} onChange={(e) => list.update({ type: e.target.value })}>
            <option value="">Any</option>
            {Object.entries(exceptionTypeLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Report date <input type="date" value={filters.date ?? ''} max={today()} onChange={(e) => list.update({ date: e.target.value })} /></label>
        {canReconcile && <Button small variant="secondary" disabled={!online} onClick={() => setRunning(true)}>Compare a day</Button>}
      </div>
      {run && (
        <p className="muted">
          {run.reportReceived
            ? <>Last compared day: {date(run.date)}{run.onlineProvider ? ` · ${run.onlineProvider}` : ''} · {run.matched ?? 0} matched, {run.exceptions} differences.</>
            : <>The payment company's report for {date(run.date)} has not been received yet.</>}
        </p>
      )}
      {result.isLoading && <LoadingState rows={5} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && <EmptyState title={status === 'Open' ? 'Nothing to reconcile' : undefined}
        message={status === 'Open' ? 'No open differences. Cash mismatches and differences with the payment company appear here.' : 'No differences match.'} />}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Reconciliation differences" columns={columns} rows={data.items ?? []} rowKey={(r) => r.exceptionPublicId!} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
      <RunDialog open={running} onClose={() => setRunning(false)}
        onDone={async (day) => { setRunning(false); list.update({ date: day, status: null }); await queryClient.invalidateQueries({ queryKey: ['reconciliation'] }) }} />
      {resolving && <ResolveDialog item={resolving} onClose={() => setResolving(null)}
        onDone={async () => { setResolving(null); await queryClient.invalidateQueries({ queryKey: ['reconciliation'] }) }} />}
    </>
  )
}

function RunDialog({ open, onClose, onDone }: { open: boolean; onClose: () => void; onDone: (day: string) => Promise<void> }) {
  const [day, setDay] = useState(() => addDays(today(), -1))
  const [key] = useState(newIdempotencyKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  async function run() {
    setBusy(true); setError(null)
    try {
      const summary = await payments.runReconciliation(day, key)
      showToast(summary.reportReceived ? `${date(day)} compared: ${summary.exceptions} differences` : `No report from the payment company for ${date(day)} yet`)
      await onDone(day)
    } catch (e) { setError(e) } finally { setBusy(false) }
  }
  return (
    <Dialog open={open} title="Compare a day" onClose={onClose} busy={busy}
      footer={<><Button variant="secondary" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!day} onClick={run}>Compare</Button></>}>
      <p>Compares the platform's online payments for the day with the payment company's report. Running it again for the same day changes nothing already found.</p>
      <TextField label="Day" type="date" value={day} max={addDays(today(), -1)} onChange={(e) => setDay(e.target.value)} />
      {error ? <InlineError error={error} /> : null}
    </Dialog>
  )
}

/** One journal of the payment, as a choice for a correction. */
interface Journal { id: string; description: string; amount: number }

/** The payment's journals that are not reversals; the server refuses one that was already reversed. */
function journalsOf(ledger: Schemas['LedgerLine'][]): Journal[] {
  const byId = new Map<string, Journal>()
  for (const line of ledger) {
    if (line.isReversal || !line.journalId) continue
    const j = byId.get(line.journalId) ?? { id: line.journalId, description: line.description ?? '', amount: 0 }
    j.amount += line.debit ?? 0
    byId.set(line.journalId, j)
  }
  return [...byId.values()]
}

function ResolveDialog({ item, onClose, onDone }: { item: Item; onClose: () => void; onDone: () => Promise<void> }) {
  const cash = item.type === 'CashMismatch'
  const canCorrect = !!item.paymentPublicId && !cash
  const [resolution, setResolution] = useState(cash ? 'AcceptCashAmount' : 'MatchedNoChange')
  const [amount, setAmount] = useState(cash && item.providerAmount != null ? String(item.providerAmount) : '')
  const [journal, setJournal] = useState('')
  const payment = useQuery({
    queryKey: ['payment', item.paymentPublicId], queryFn: () => payments.detail(item.paymentPublicId!),
    enabled: canCorrect && resolution === 'CorrectWithReversal',
  })
  const journals = journalsOf(payment.data?.ledger ?? [])
  const needsAmount = resolution !== 'MatchedNoChange'
  const ready = !needsAmount || (isMoney(amount) && (resolution !== 'CorrectWithReversal' || !!journal))

  return (
    <SensitiveDialog open title="Resolve difference" actionLabel="Resolve" textLabel="What you checked"
      consequence={<>{exceptionTypeLabels[item.type ?? '']} on {item.bookingNumber ?? 'an unknown payment'}: platform {money(item.platformAmount)}, payment company {money(item.providerAmount)}. Corrections add new ledger entries; nothing is edited.</>}
      canConfirm={ready} onClose={onClose}
      onConfirm={async (reason, key) => {
        await payments.resolve(item.exceptionPublicId!, {
          resolution, reason,
          acceptedCashAmount: resolution === 'AcceptCashAmount' ? Number(amount) : null,
          reversal: resolution === 'CorrectWithReversal' ? { journalId: journal, correctAmount: Number(amount) } : undefined,
        }, item.etag ?? null, key)
        showToast('Difference resolved')
        await onDone()
      }}>
      <fieldset className={styles.statusSet} aria-label="Resolution">
        {!cash && <label className={styles.check}><input type="radio" name="resolution" checked={resolution === 'MatchedNoChange'} onChange={() => setResolution('MatchedNoChange')} /> Checked — no change needed</label>}
        {cash && <label className={styles.check}><input type="radio" name="resolution" checked={resolution === 'AcceptCashAmount'} onChange={() => setResolution('AcceptCashAmount')} /> Accept a cash amount</label>}
        {canCorrect && <label className={styles.check}><input type="radio" name="resolution" checked={resolution === 'CorrectWithReversal'} onChange={() => setResolution('CorrectWithReversal')} /> Correct with a reversal entry</label>}
      </fieldset>
      {resolution === 'AcceptCashAmount' && (
        <TextField label="Cash amount accepted (Rs.)" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)}
          hint="What the booking is settled on. The commission and what the provider owes follow this amount." />
      )}
      {resolution === 'CorrectWithReversal' && (
        <>
          {payment.isLoading && <LoadingState rows={2} label="Loading ledger" />}
          {payment.data && (
            <label className={styles.stack}>Entry to correct
              <select className={styles.selectInline} value={journal} onChange={(e) => setJournal(e.target.value)}>
                <option value="">Choose an entry</option>
                {journals.map((j) => <option key={j.id} value={j.id}>{j.description} · {money(j.amount)}</option>)}
              </select>
            </label>
          )}
          <TextField label="Correct amount (Rs.)" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)}
            hint="The entry is reversed and posted again with this amount." />
        </>
      )}
    </SensitiveDialog>
  )
}
