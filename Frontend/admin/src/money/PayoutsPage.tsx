import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { newIdempotencyKey } from '../api/client'
import { payouts } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { Dialog } from '../components/Dialog'
import { SelectField, TextField } from '../components/Field'
import { date, dateTime, money, today } from '../components/format'
import { Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { EmptyState, ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'
import { accountStatusLabels, endedPayoutWeeks, isMoney, runStatusLabels, settlementMethodLabels } from './labels'

/** AD-19: weekly payout runs, provider balances, cash commission settlements and payout account review. */
export default function PayoutsPage() {
  const list = useListParams()
  const canManage = useCan('payouts.manage')
  const tab = list.get('tab') ?? 'runs'
  const tabs = [
    { key: 'runs', label: 'Payout runs' },
    { key: 'balances', label: 'Provider balances' },
    { key: 'commission', label: 'Cash commission' },
    ...(canManage ? [{ key: 'accounts', label: 'Payout accounts' }] : []),
  ]
  return (
    <>
      <PageHeader title="Payouts" subtitle="Providers are paid weekly for Friday to Thursday. Transfers are made outside the platform; record each one here." />
      <div className={styles.tabs} role="tablist" aria-label="Payouts view">
        {tabs.map((t) => (
          <button key={t.key} role="tab" type="button" aria-selected={tab === t.key} className={tab === t.key ? styles.tabOn : ''}
            onClick={() => list.update({ tab: t.key === 'runs' ? null : t.key, status: null, payable: null })}>{t.label}</button>
        ))}
      </div>
      {tab === 'runs' && <Runs />}
      {tab === 'balances' && <Balances />}
      {tab === 'commission' && <Commission />}
      {tab === 'accounts' && canManage && <Accounts />}
    </>
  )
}

function Runs() {
  const navigate = useNavigate()
  const list = useListParams()
  const online = useOnline()
  const canManage = useCan('payouts.manage')
  const [preparing, setPreparing] = useState(false)
  const filters = { status: list.get('status'), page: list.page, pageSize: list.pageSize }
  const result = useQuery({ queryKey: ['payout-runs', filters], queryFn: () => payouts.runs(filters), placeholderData: (p) => p })
  const columns: Column<Schemas['PayoutRunListItem']>[] = [
    { key: 'week', header: 'Week', cell: (r) => <div className={styles.stack}><strong>{date(r.periodStart)} – {date(r.periodEnd)}</strong><span className="muted">Pay on {date(r.payoutDate)}</span></div> },
    { key: 'status', header: 'Status', cell: (r) => <StatusChip status={r.status} label={runStatusLabels[r.status ?? '']} /> },
    { key: 'providers', header: 'Providers', align: 'right', cell: (r) => <>{r.providers}{r.heldLines ? <span className="muted"> · {r.heldLines} held</span> : null}</> },
    { key: 'total', header: 'Total', align: 'right', cell: (r) => money(r.totalAmount) },
    { key: 'approved', header: 'Approved', cell: (r) => dateTime(r.approvedAtUtc) },
  ]
  const data = result.data
  const prepareButton = canManage ? <Button disabled={!online} onClick={() => setPreparing(true)}>Prepare a payout</Button> : undefined
  return (
    <>
      <div className={styles.filters}>
        <label className={styles.inline}>Status
          <select className={styles.selectInline} value={filters.status ?? ''} onChange={(e) => list.update({ status: e.target.value })}>
            <option value="">Any</option>
            {Object.entries(runStatusLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
        {prepareButton}
      </div>
      {result.isLoading && <LoadingState rows={5} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && <EmptyState title="No payout runs yet" message="Prepare a run for a week that has ended. Nothing is paid until it is approved and each transfer is recorded." />}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Payout runs" columns={columns} rows={data.items ?? []} rowKey={(r) => r.runPublicId!}
            onRowClick={(r) => navigate(`/money/payouts/runs/${r.runPublicId}`)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
      <PrepareDialog open={preparing} onClose={() => setPreparing(false)} onDone={(id) => navigate(`/money/payouts/runs/${id}`)} />
    </>
  )
}

function PrepareDialog({ open, onClose, onDone }: { open: boolean; onClose: () => void; onDone: (runId: string) => void }) {
  const weeks = endedPayoutWeeks(today())
  const [week, setWeek] = useState(0)
  const [key] = useState(newIdempotencyKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const queryClient = useQueryClient()
  async function prepare() {
    setBusy(true); setError(null)
    try {
      const w = weeks[week]
      const created = await payouts.prepare(w.start, w.end, key)
      showToast(`Draft run: ${created.lines} providers, ${money(created.totalAmount)}`)
      await queryClient.invalidateQueries({ queryKey: ['payout-runs'] })
      onDone(created.runPublicId!)
    } catch (e) { setError(e) } finally { setBusy(false) }
  }
  return (
    <Dialog open={open} title="Prepare a payout" onClose={onClose} busy={busy}
      footer={<><Button variant="secondary" onClick={onClose}>Cancel</Button><Button busy={busy} onClick={prepare}>Prepare draft</Button></>}>
      <p>The server works out what each provider is owed for the week from the ledger. No money moves: you check and approve the draft next.</p>
      <SelectField label="Week" value={String(week)} onChange={(e) => setWeek(Number(e.target.value))}>
        {weeks.map((w, i) => <option key={w.start} value={i}>{date(w.start)} – {date(w.end)}</option>)}
      </SelectField>
      {error ? <InlineError error={error} /> : null}
    </Dialog>
  )
}

function Balances() {
  const navigate = useNavigate()
  const list = useListParams()
  const payable = list.flag('payable')
  const result = useQuery({
    queryKey: ['payout-balances', payable, list.page, list.pageSize],
    queryFn: () => payouts.balances({ payable: payable || undefined, page: list.page, pageSize: list.pageSize }),
    placeholderData: (p) => p,
  })
  const columns: Column<Schemas['ProviderBalance']>[] = [
    { key: 'provider', header: 'Provider', cell: (r) => <strong>{r.displayName}</strong> },
    { key: 'online', header: 'Online, not paid out', align: 'right', cell: (r) => money(r.onlineEarningsUnpaid) },
    { key: 'cash', header: 'Cash commission owed', align: 'right', cell: (r) => money(r.cashCommissionOwed) },
    { key: 'recovery', header: 'Refunds to recover', align: 'right', cell: (r) => money(r.refundRecoveryPending) },
    { key: 'held', header: 'Held', align: 'right', cell: (r) => <div className={styles.stack}>
      <span>{money((r.heldForDispute ?? 0) + (r.heldForAccountReview ?? 0))}</span>
      {r.heldForDispute ? <span className="muted">open dispute</span> : null}{r.heldForAccountReview ? <span className="muted">account review</span> : null}</div> },
    { key: 'net', header: 'Net', align: 'right', cell: (r) => <strong>{money(r.netPosition)}</strong> },
    { key: 'account', header: 'Payout account', cell: (r) => r.payoutAccountStatus && r.payoutAccountStatus !== 'Missing' ? <StatusChip status={r.payoutAccountStatus} label={accountStatusLabels[r.payoutAccountStatus]} /> : <Chip tone="danger">No payout account</Chip> },
    { key: 'last', header: 'Last payout', cell: (r) => dateTime(r.lastPayoutAtUtc) },
  ]
  const data = result.data
  return (
    <>
      <div className={styles.filters}>
        <label className={styles.inline}>
          <input type="checkbox" checked={payable} onChange={(e) => list.update({ payable: e.target.checked ? 'true' : null })} />
          Only providers the next payout would pay
        </label>
      </div>
      {result.isLoading && <LoadingState rows={6} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && <EmptyState message={payable ? 'No provider is due a payout.' : 'No provider balances.'} />}
      {data && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Provider balances" columns={columns} rows={data.items ?? []} rowKey={(r) => r.providerPublicId!}
            onRowClick={(r) => navigate(`/money/payouts/providers/${r.providerPublicId}`)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
    </>
  )
}

function Commission() {
  const online = useOnline()
  const canManage = useCan('payouts.manage')
  const result = useQuery({ queryKey: ['settlements'], queryFn: payouts.settlements })
  const [recording, setRecording] = useState<Schemas['OwedCommission'] | null>(null)
  if (result.isLoading) return <LoadingState rows={5} />
  if (result.error || !result.data) return <ErrorState error={result.error} onRetry={() => result.refetch()} />
  const owed = result.data.owed ?? []
  const settled = result.data.settlements ?? []
  return (
    <div className={styles.grid2}>
      <Card title="Commission owed on cash jobs">
        {owed.length === 0 ? <p className="muted">No provider owes cash commission.</p> : (
          <ul className={styles.list}>
            {owed.map((o) => (
              <li key={o.providerPublicId}>
                <span><Link to={`/money/payouts/providers/${o.providerPublicId}`}>{o.displayName}</Link> · <strong>{money(o.cashCommissionOwed)}</strong></span>
                {canManage && <Button small variant="secondary" disabled={!online} onClick={() => setRecording(o)}>Record payment</Button>}
              </li>
            ))}
          </ul>
        )}
        <p className="muted">What a provider owes is also taken from their next online payout.</p>
      </Card>
      <Card title="Payments received">
        {settled.length === 0 ? <p className="muted">None recorded yet.</p> : (
          <ul className={styles.list}>
            {settled.map((s) => (
              <li key={s.settlementPublicId}>
                <span>{s.provider} · {money(s.amount)} · {settlementMethodLabels[s.method ?? ''] ?? s.method}{s.reference ? ` · ref. ${s.reference}` : ''}</span>
                <span className="muted">{dateTime(s.recordedAtUtc)}</span>
              </li>
            ))}
          </ul>
        )}
      </Card>
      {recording && <SettlementDialog owed={recording} onClose={() => setRecording(null)} onDone={async () => { setRecording(null); await result.refetch() }} />}
    </div>
  )
}

function SettlementDialog({ owed, onClose, onDone }: { owed: Schemas['OwedCommission']; onClose: () => void; onDone: () => Promise<void> }) {
  const [amount, setAmount] = useState(String(owed.cashCommissionOwed ?? ''))
  const [method, setMethod] = useState('BankTransfer')
  const [reference, setReference] = useState('')
  const [receivedOn, setReceivedOn] = useState(today())
  const [key] = useState(newIdempotencyKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const tooMuch = Number(amount) > (owed.cashCommissionOwed ?? 0)
  const ready = isMoney(amount) && !tooMuch && reference.trim().length > 0 && !!receivedOn && receivedOn <= today()
  async function save() {
    setBusy(true); setError(null)
    try {
      const res = await payouts.recordSettlement({ providerId: owed.providerPublicId, amount: Number(amount), method, reference: reference.trim(), receivedOn }, key)
      showToast(`Payment recorded · ${money(res.remainingOwed)} still owed`)
      await onDone()
    } catch (e) { setError(e) } finally { setBusy(false) }
  }
  return (
    <Dialog open title={`Commission paid by ${owed.displayName}`} onClose={onClose} busy={busy}
      footer={<><Button variant="secondary" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!ready} onClick={save}>Record payment</Button></>}>
      <p>{owed.displayName} owes {money(owed.cashCommissionOwed)}. Recording a payment adds a ledger entry and lowers what they owe.</p>
      <TextField label="Amount (Rs.)" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)}
        error={tooMuch ? `At most ${money(owed.cashCommissionOwed)}.` : undefined} />
      <SelectField label="Received by" value={method} onChange={(e) => setMethod(e.target.value)}>
        <option value="BankTransfer">Bank transfer</option><option value="Wallet">Wallet</option><option value="CashAtOffice">Cash at office</option>
      </SelectField>
      <TextField label="Reference" value={reference} maxLength={100} onChange={(e) => setReference(e.target.value)} hint="Bank or wallet reference, or receipt number." />
      <TextField label="Received on" type="date" value={receivedOn} max={today()} onChange={(e) => setReceivedOn(e.target.value)} />
      <p className="muted">This action is logged with your name, the time and your IP address.</p>
      {error ? <InlineError error={error} /> : null}
    </Dialog>
  )
}

function Accounts() {
  const list = useListParams()
  const online = useOnline()
  const status = list.get('status') ?? 'PendingReview'
  const result = useQuery({ queryKey: ['payout-accounts', status, list.page, list.pageSize], queryFn: () => payouts.accounts({ status, page: list.page, pageSize: list.pageSize }), placeholderData: (p) => p })
  const [deciding, setDeciding] = useState<{ item: Schemas['PayoutAccountReviewItem']; accept: boolean } | null>(null)
  const data = result.data
  return (
    <>
      <div className={styles.filters}>
        <label className={styles.inline}>Status
          <select className={styles.selectInline} value={status} onChange={(e) => list.update({ status: e.target.value === 'PendingReview' ? null : e.target.value })}>
            {Object.entries(accountStatusLabels).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
      </div>
      {result.isLoading && <LoadingState rows={4} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && (data.items?.length ?? 0) === 0 && <EmptyState message={status === 'PendingReview' ? 'No payout accounts are waiting for review.' : 'No payout accounts match.'} />}
      {(data?.items ?? []).map((a) => (
        <Card key={a.payoutAccountPublicId} title={a.provider?.displayName ?? 'Provider'}
          actions={<StatusChip status={a.status} label={accountStatusLabels[a.status ?? '']} />}>
          <dl className={styles.facts}>
            <dt>Verified name</dt><dd>{a.verifiedLegalName ?? '—'}</dd>
            <dt>Account holder</dt><dd>{a.accountHolderName}{a.holderNameMismatch && <> <Chip tone="danger">Name differs</Chip></>}</dd>
            <dt>Bank or wallet</dt><dd>{a.bankOrWalletName}{a.branchName ? `, ${a.branchName}` : ''}</dd>
            <dt>Account</dt><dd>{a.accountNumberMasked}</dd>
            <dt>Submitted</dt><dd>{dateTime(a.submittedAtUtc)}</dd>
            {a.heldPayoutAmount ? <><dt>Held until reviewed</dt><dd>{money(a.heldPayoutAmount)}</dd></> : null}
          </dl>
          {a.status === 'PendingReview' && (
            <div className={styles.toolbar}>
              <Button small disabled={!online} onClick={() => setDeciding({ item: a, accept: true })}>Accept</Button>
              <Button small variant="danger" disabled={!online} onClick={() => setDeciding({ item: a, accept: false })}>Reject</Button>
            </div>
          )}
        </Card>
      ))}
      {data && (data.totalCount ?? 0) > list.pageSize && <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
        onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />}
      {deciding && (
        <SensitiveDialog open title={deciding.accept ? 'Accept payout account' : 'Reject payout account'} actionLabel={deciding.accept ? 'Accept' : 'Reject'}
          variant={deciding.accept ? 'primary' : 'danger'}
          consequence={deciding.accept
            ? <>Use account {deciding.item.accountNumberMasked} for {deciding.item.provider?.displayName}'s payouts from now on; any earlier account is replaced. Lines of draft runs held for this review are released to it.</>
            : <>Reject account {deciding.item.accountNumberMasked}. The provider sees your reason. An earlier active account stays in use; without one, payouts stay held until a new account is accepted.</>}
          onClose={() => setDeciding(null)} onReload={() => result.refetch()}
          onConfirm={async (reason, key) => {
            const id = deciding.item.payoutAccountPublicId!
            const res = deciding.accept
              ? await payouts.acceptAccount(id, reason, deciding.item.etag ?? null, key)
              : await payouts.rejectAccount(id, reason, deciding.item.etag ?? null, key)
            showToast(deciding.accept ? `Account accepted${res.releasedHeldLines ? ` · ${res.releasedHeldLines} held payouts released` : ''}` : 'Account rejected')
            setDeciding(null)
            await result.refetch()
          }} />
      )}
    </>
  )
}
