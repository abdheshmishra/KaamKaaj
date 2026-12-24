import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { audit } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { DataTable, Pager, type Column } from '../components/DataTable'
import { Dialog } from '../components/Dialog'
import { addDays, dateTime, today, words } from '../components/format'
import { Banner, PageHeader } from '../components/Page'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { useListParams } from '../components/useListParams'

type Row = Schemas['AuditLogItem']

/** Action codes the server writes to the audit log (read from the code), offered as suggestions: the filter is an exact match. */
const knownActions = [
  'area.disable', 'area.enable', 'audit.view', 'auth.staff-login', 'auth.staff-password-check', 'badge.revoke', 'booking.cancel',
  'booking.complete-manual', 'booking.view', 'case.assign', 'case.close', 'case.escalate', 'case.evidence.view', 'case.note',
  'case.recommend', 'case.reject', 'case.request-info', 'case.resolve', 'case.start-review', 'case.view',
  'catalog.category.create', 'catalog.category.reorder', 'catalog.category.update', 'catalog.service.create',
  'catalog.service.reorder', 'catalog.service.update', 'chat.access', 'commission.change', 'company.cross-company-denied',
  'company.invite', 'company.invite-revoke', 'company.member-deactivate', 'company.member-joined', 'company.profile-update',
  'file.view-link', 'fraud-flag.close', 'fraud-flag.create', 'fraud-flag.note', 'kyc.approve', 'kyc.check',
  'kyc.company-details', 'kyc.company-documents', 'kyc.documents', 'kyc.personal-change', 'kyc.reject', 'kyc.request-changes',
  'kyc.start-review', 'kyc.submit', 'kyc.view', 'payout-account.accept', 'payout-account.change', 'payout-account.reject', 'payout-run.approve', 'payout-run.cancel', 'payout-run.create',
  'payout-run.mark-paid', 'payout.mark-failed', 'payout.record-transfer', 'pricing.update', 'provider.reactivate',
  'provider.suspend', 'provider.view', 'reason-code.create', 'reason-code.update', 'reconciliation.resolve',
  'reconciliation.run', 'refund.approve', 'refund.decline', 'refund.record-manual', 'report.export', 'review-reply.hide',
  'review-reply.unhide', 'review.hide', 'review.unhide', 'settings.change', 'settlement.record', 'staff.bootstrap',
  'staff.create', 'staff.deactivate', 'staff.password-set', 'staff.reactivate', 'staff.reset-password', 'staff.update',
  'user.reactivate', 'user.restrict', 'user.reveal-phone', 'user.suspend', 'user.view',
]

/** Target types the server records (read from the code). */
const targetTypes = [
  'Booking', 'CashCommissionSettlement', 'CompanyInvitation', 'CompanyMember', 'File', 'FraudFlag', 'Payout', 'PayoutAccount',
  'PayoutRun', 'Provider', 'ProviderApplication', 'ReasonCode', 'ReconciliationException', 'ReconciliationRun', 'Refund',
  'Report', 'Review', 'Service', 'ServiceCategory', 'SupportCase', 'SystemSetting', 'User', 'Ward',
]

/** AD-14: who did what, when, from where and why. Read only: entries are never changed or deleted. */
export default function AuditPage() {
  const list = useListParams()
  const from = list.get('from') ?? addDays(today(), -6)
  const to = list.get('to') ?? today()
  const text = list.get('q')
  const ip = list.get('ip')
  const filters = { from, to, action: list.get('action'), targetType: list.get('targetType'), targetId: list.get('targetId'), actorId: list.get('actorId') }
  const days = (new Date(to).getTime() - new Date(from).getTime()) / 86_400_000 + 1
  const rangeError = from > to ? 'The start must be on or before the end.' : days > 92 ? 'Choose at most 92 days.' : null
  const searching = !!text || !!ip
  const result = useQuery({
    queryKey: ['audit', filters, text, ip, list.page, list.pageSize],
    queryFn: () => searching
      ? audit.search({ q: text, ipAddress: ip, filters, page: list.page, pageSize: list.pageSize })
      : audit.list({ ...filters, page: list.page, pageSize: list.pageSize }),
    enabled: !rangeError,
    placeholderData: (p) => p,
  })
  const [openId, setOpenId] = useState<string | null>(null)
  const [draft, setDraft] = useState({ q: text ?? '', ip: ip ?? '', action: filters.action ?? '', targetId: filters.targetId ?? '' })

  const columns: Column<Row>[] = [
    { key: 'at', header: 'When', cell: (r) => dateTime(r.occurredAtUtc) },
    { key: 'who', header: 'Who', cell: (r) => <div className={styles.stack}><strong>{r.actor?.name ?? 'System'}</strong><span className="muted">{r.actor?.role}</span></div> },
    { key: 'action', header: 'Action', cell: (r) => <code>{r.action}</code> },
    { key: 'target', header: 'Target', cell: (r) => <span>{words(r.target?.type ?? '')}{r.target?.id ? <span className="muted"> · {r.target.id}</span> : null}</span> },
    { key: 'why', header: 'Reason', cell: (r) => r.reasonPreview ?? '' },
    { key: 'ip', header: 'IP address', cell: (r) => r.ipAddress ?? '' },
  ]
  const data = result.data
  return (
    <>
      <PageHeader title="Audit log" subtitle="Every admin and system action. Entries can't be changed or deleted." />
      <form className={styles.filters} onSubmit={(e) => {
        e.preventDefault()
        list.update({ q: draft.q.trim(), ip: draft.ip.trim(), action: draft.action.trim(), targetId: draft.targetId.trim() })
      }}>
        <label className={styles.inline}>From <input type="date" value={from} max={today()} onChange={(e) => list.update({ from: e.target.value })} /></label>
        <label className={styles.inline}>to <input type="date" value={to} max={today()} onChange={(e) => list.update({ to: e.target.value })} /></label>
        <label className={styles.inline}>Action
          <input list="audit-actions" value={draft.action} placeholder="e.g. refund.approve" onChange={(e) => setDraft({ ...draft, action: e.target.value })} />
        </label>
        <datalist id="audit-actions">{knownActions.map((a) => <option key={a} value={a} />)}</datalist>
        <label className={styles.inline}>Target type
          <select className={styles.selectInline} value={filters.targetType ?? ''} onChange={(e) => list.update({ targetType: e.target.value })}>
            <option value="">Any</option>
            {targetTypes.map((t) => <option key={t} value={t}>{words(t)}</option>)}
          </select>
        </label>
        <label className={styles.inline}>Target id <input value={draft.targetId} onChange={(e) => setDraft({ ...draft, targetId: e.target.value })} /></label>
        <label className={styles.inline}>Text <input value={draft.q} maxLength={100} placeholder="In reasons" onChange={(e) => setDraft({ ...draft, q: e.target.value })} /></label>
        <label className={styles.inline}>IP <input value={draft.ip} maxLength={45} onChange={(e) => setDraft({ ...draft, ip: e.target.value })} /></label>
        <Button type="submit" variant="secondary">Apply</Button>
        {list.filtered && <Button type="button" variant="secondary" onClick={() => { setDraft({ q: '', ip: '', action: '', targetId: '' }); list.clear() }}>Clear</Button>}
      </form>
      {filters.actorId && <Banner>Showing one person's actions. <button type="button" className="link-button" onClick={() => list.update({ actorId: null })}>Show everyone</button></Banner>}
      {rangeError && <Banner tone="warning">{rangeError}</Banner>}
      {result.isLoading && <LoadingState rows={8} />}
      {result.error && !data && <ErrorState error={result.error} onRetry={() => result.refetch()} />}
      {data && !rangeError && (data.items?.length ?? 0) === 0 && <EmptyState message="No entries match these filters." />}
      {data && !rangeError && (data.items?.length ?? 0) > 0 && (
        <>
          <DataTable caption="Audit entries" columns={columns} rows={data.items ?? []} rowKey={(r) => r.auditId!} onRowClick={(r) => setOpenId(r.auditId!)} />
          <Pager page={list.page} pageSize={list.pageSize} total={data.totalCount ?? 0}
            onPage={(page) => list.update({ page: String(page) }, false)} onPageSize={(size) => list.update({ pageSize: String(size) })} />
        </>
      )}
      {openId && <AuditDetail id={openId} onClose={() => setOpenId(null)} onActor={(actorId) => { setOpenId(null); list.update({ actorId }) }} />}
    </>
  )
}

function pretty(json?: string | null): string {
  if (!json) return '—'
  try { return JSON.stringify(JSON.parse(json), null, 2) } catch { return json }
}

function AuditDetail({ id, onClose, onActor }: { id: string; onClose: () => void; onActor: (actorId: string) => void }) {
  const detail = useQuery({ queryKey: ['audit-entry', id], queryFn: () => audit.detail(id) })
  const d = detail.data
  return (
    <Dialog open wide title="Audit entry" onClose={onClose} footer={<Button variant="secondary" onClick={onClose}>Close</Button>}>
      {detail.isLoading && <LoadingState rows={4} />}
      {detail.error && <ErrorState error={detail.error} onRetry={() => detail.refetch()} />}
      {d && (
        <>
          <dl className={styles.facts}>
            <dt>When</dt><dd>{dateTime(d.occurredAtUtc)}</dd>
            <dt>Who</dt><dd>{d.actor?.name ?? 'System'} {d.actor?.role ? `(${d.actor.role})` : ''}
              {d.actor?.userPublicId && <> · <button type="button" className="link-button" onClick={() => onActor(d.actor!.userPublicId!)}>their other actions</button></>}</dd>
            <dt>Action</dt><dd><code>{d.action}</code></dd>
            <dt>Target</dt><dd>{words(d.target?.type ?? '')}{d.target?.id ? ` · ${d.target.id}` : ''}</dd>
            <dt>Reason</dt><dd>{d.reasonText ?? '—'}</dd>
            <dt>IP address</dt><dd>{d.ipAddress ?? '—'}</dd>
            <dt>Request id</dt><dd><code>{d.correlationId ?? '—'}</code></dd>
          </dl>
          <div className={styles.grid2}>
            <div><h3>Before</h3><pre className={styles.code}>{pretty(d.before)}</pre></div>
            <div><h3>After</h3><pre className={styles.code}>{pretty(d.after)}</pre></div>
          </div>
          <p className="muted">Phone numbers are masked in stored values.</p>
        </>
      )}
    </Dialog>
  )
}
