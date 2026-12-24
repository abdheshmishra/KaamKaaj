import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { newIdempotencyKey } from '../api/client'
import { cases } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { dateTime, money, words } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { bookingStatusLabels } from '../bookings/labels'
import { DocumentViewer } from '../kyc/DocumentViewer'
import { CaseActivityFeed } from './CaseActivity'
import { AssignDialog, RequestInfoDialog } from './CaseDialogs'
import { ChatReader } from './ChatReader'
import { EvidencePanel } from './EvidencePanel'
import { caseStatusLabels, caseTypeLabels, outcomeLabels, roleLabels } from './labels'
import { NoteBox } from './NoteBox'
import { ResolveDialog } from './ResolveDialog'
import { SlaChip } from './SlaChip'

type Detail = Schemas['AdminCaseDetail']
type Action = 'info' | 'assign' | 'reject' | 'close' | 'resolve' | null
type Tab = 'activity' | 'evidence' | 'chat'

/** AD-10 / AD-11: one case — what happened, the conversation, evidence and chat, and the decision. */
export default function CaseDetailPage() {
  const { id = '' } = useParams()
  const online = useOnline()
  const queryClient = useQueryClient()
  const canBookings = useCan('bookings.view')
  const detail = useQuery({ queryKey: ['case', id], queryFn: () => cases.detail(id) })
  const [action, setAction] = useState<Action>(null)
  const [tab, setTab] = useState<Tab>('activity')
  const [viewing, setViewing] = useState<{ fileId: string; title: string } | null>(null)
  const [startBusy, setStartBusy] = useState(false)
  const [startError, setStartError] = useState<unknown>(null)

  if (detail.isLoading) return <LoadingState rows={12} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const d: Detail = detail.data
  const allowed = new Set(d.allowedActions ?? [])
  const number = d.caseNumber ?? 'Case'

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ['cases'] })
    await detail.refetch()
  }

  async function startReview() {
    setStartBusy(true)
    setStartError(null)
    try {
      await cases.startReview(id, newIdempotencyKey())
      showToast('Review started')
      await refresh()
    } catch (e) {
      setStartError(e)
    } finally {
      setStartBusy(false)
    }
  }

  const sla = d.sla
  const pay = d.payment
  return (
    <>
      <p><Link to="/cases">← Cases</Link></p>
      <PageHeader title={number} subtitle={
        <span className={styles.headerMeta}>
          <StatusChip status={d.status} label={caseStatusLabels[d.status ?? '']} />
          <Chip tone="neutral">{caseTypeLabels[d.type ?? ''] ?? d.type}</Chip>
          {d.category && <span>{words(d.category)}</span>}
          <span>· raised by {d.raisedBy?.name ?? roleLabels[d.raisedBy?.role ?? '']} ({roleLabels[d.raisedBy?.role ?? ''] ?? d.raisedBy?.role}) {dateTime(d.raisedBy?.atUtc)}</span>
        </span>
      } />
      {d.escalatedAtUtc && d.status !== 'Resolved' && d.status !== 'Rejected' && <Banner tone="warning">Escalated by support {dateTime(d.escalatedAtUtc)}.</Banner>}
      {d.paymentsPaused && <Banner tone="info">Payouts for this booking are paused until the case is settled.</Banner>}
      {d.infoRequestDueAtUtc && d.status === 'AwaitingInformation' && <Banner tone="info">Waiting for an answer by {dateTime(d.infoRequestDueAtUtc)}.</Banner>}

      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title="What happened">
            <p style={{ whiteSpace: 'pre-wrap', marginTop: 0 }}>{d.description ?? <span className="muted">No description.</span>}</p>
            {d.bookingNumber && (
              <p className="muted">Booking {canBookings && d.bookingPublicId ? <Link to={`/bookings/${d.bookingPublicId}`}>{d.bookingNumber}</Link> : d.bookingNumber}
                {d.bookingStatus && <> · {bookingStatusLabels[d.bookingStatus] ?? words(d.bookingStatus)}</>}</p>
            )}
            {(d.evidenceFileIds?.length ?? 0) > 0 && (
              <div className={styles.photos}>
                {d.evidenceFileIds!.map((f, i) => <Button key={f} small variant="secondary" onClick={() => setViewing({ fileId: f, title: `Evidence ${i + 1}` })}>Evidence {i + 1}</Button>)}
              </div>
            )}
          </Card>

          {(d.recommendations?.length ?? 0) > 0 && (
            <Card title="Support recommendation">
              {d.recommendations!.map((r, i) => (
                <div key={i} style={{ marginBottom: 12 }}>
                  <p style={{ margin: '0 0 4px' }}><strong>{r.agent}</strong> <span className="muted">· {dateTime(r.atUtc)}</span></p>
                  <p style={{ margin: '0 0 4px' }}>{(r.outcomes ?? []).map((o) => `${outcomeLabels[o.outcome ?? ''] ?? o.outcome}${o.amount ? ` ${money(o.amount)}` : ''}${o.faultParty ? ` (${o.faultParty} at fault)` : ''}`).join(' · ')}</p>
                  {r.note && <blockquote className={styles.quote}>{r.note}</blockquote>}
                </div>
              ))}
            </Card>
          )}

          <Card>
            <div className={styles.tabs} role="tablist" aria-label="Case sections">
              <button role="tab" type="button" aria-selected={tab === 'activity'} className={tab === 'activity' ? styles.tabOn : ''} onClick={() => setTab('activity')}>Conversation</button>
              {d.bookingPublicId && <button role="tab" type="button" aria-selected={tab === 'evidence'} className={tab === 'evidence' ? styles.tabOn : ''} onClick={() => setTab('evidence')}>Booking evidence</button>}
              {allowed.has('readChat') && <button role="tab" type="button" aria-selected={tab === 'chat'} className={tab === 'chat' ? styles.tabOn : ''} onClick={() => setTab('chat')}>Booking chat</button>}
            </div>
            {tab === 'activity' && (
              <>
                <CaseActivityFeed items={d.activity ?? []} onOpenFile={(fileId) => setViewing({ fileId, title: 'Attachment' })} />
                {allowed.has('addNote') && <NoteBox onSave={async (body, key) => { await cases.note(id, body, key); await detail.refetch() }} />}
              </>
            )}
            {tab === 'evidence' && <EvidencePanel caseId={id} load={() => cases.evidence(id)} onOpenFile={(fileId, title) => setViewing({ fileId, title })} />}
            {tab === 'chat' && <ChatReader caseId={id} load={(cursor) => cases.chat(id, cursor)} />}
          </Card>
        </div>

        <aside className={styles.side}>
          <Card title="Decision">
            <div className={styles.actionsGrid}>
              {allowed.has('startReview') && <Button busy={startBusy} disabled={!online} onClick={startReview}>Start review</Button>}
              {allowed.has('resolve') && <Button disabled={!online} onClick={() => setAction('resolve')}>Resolve with outcomes</Button>}
              {allowed.has('close') && <Button disabled={!online} onClick={() => setAction('close')}>Close case</Button>}
              {allowed.has('requestInfo') && <Button variant="secondary" disabled={!online} onClick={() => setAction('info')}>Ask for information</Button>}
              {allowed.has('assign') && <Button variant="secondary" disabled={!online} onClick={() => setAction('assign')}>{d.assignedAgent ? 'Reassign' : 'Assign to an agent'}</Button>}
              {allowed.has('reject') && <Button variant="danger" disabled={!online} onClick={() => setAction('reject')}>Reject case</Button>}
              {!['startReview', 'resolve', 'close', 'requestInfo', 'assign', 'reject'].some((a) => allowed.has(a)) && <p className="muted">This case is settled.</p>}
              <InlineError error={startError} />
            </div>
          </Card>
          <Card title="Timing">
            <dl className={styles.facts}>
              <dt>Agent</dt><dd>{d.assignedAgent?.name ?? <span className="muted">Unassigned</span>}</dd>
              <dt>First reply</dt><dd>{sla?.firstRespondedAtUtc ? dateTime(sla.firstRespondedAtUtc) : <>due {dateTime(sla?.firstResponseDueAtUtc)}</>}</dd>
              <dt>Resolve by</dt><dd>{d.resolvedAtUtc ? <>Settled {dateTime(d.resolvedAtUtc)}</> : <><SlaChip dueUtc={sla?.resolutionDueAtUtc} overdue={sla?.overdue} status={sla?.slaStatus} /> <span className="muted">{dateTime(sla?.resolutionDueAtUtc)}</span></>}</dd>
            </dl>
          </Card>
          {pay && (
            <Card title="Money">
              <dl className={styles.facts}>
                <dt>Method</dt><dd>{pay.method ?? '—'}</dd>
                <dt>{pay.moneyPaid ? 'Paid' : 'Due'}</dt><dd>{money(pay.moneyPaid ? pay.amountPaid : pay.amountDue)}</dd>
                {pay.moneyPaid && <><dt>Can refund</dt><dd>{money(pay.refundable)}</dd></>}
              </dl>
            </Card>
          )}
        </aside>
      </div>

      {action === 'resolve' && (
        <ResolveDialog detail={d} open onClose={() => setAction(null)} onReload={() => detail.refetch()}
          onDone={(r) => { showToast(`${number} resolved${r.followUpBooking ? ` · rework booking ${r.followUpBooking.bookingNumber}` : ''}`); void refresh() }} />
      )}
      <RequestInfoDialog open={action === 'info'} caseNumber={number} onClose={() => setAction(null)}
        onSend={async (body, key) => { await cases.requestInfo(id, body, key); showToast('Question sent'); await refresh() }} />
      <AssignDialog open={action === 'assign'} label={number} current={d.assignedAgent?.userPublicId} onClose={() => setAction(null)}
        onAssign={async (agentId, note, key) => { const r = await cases.assign(id, agentId, note, key); showToast(`Assigned to ${r.assignedAgent?.name}`); await refresh() }} />
      <SensitiveDialog open={action === 'reject'} title="Reject case" actionLabel="Reject case" variant="danger" textLabel="Why it is rejected" textHint="The person who raised it sees this."
        consequence={<>Reject <strong>{number}</strong>? It is closed with no outcome.</>}
        onConfirm={async (reason, key) => { await cases.reject(id, reason, d.etag ?? null, key); showToast(`${number} rejected`); await refresh() }}
        onClose={() => setAction(null)} onReload={() => detail.refetch()} />
      <SensitiveDialog open={action === 'close'} title="Close case" actionLabel="Close case" textLabel="How it ended" textHint="The person who raised it sees this."
        consequence={<>Close <strong>{number}</strong> as handled. No money moves.</>}
        onConfirm={async (reason, key) => { await cases.close(id, reason.text, d.etag ?? null, key); showToast(`${number} closed`); await refresh() }}
        onClose={() => setAction(null)} onReload={() => detail.refetch()} />
      {viewing && <DocumentViewer fileId={viewing.fileId} title={viewing.title} contentType="image/jpeg" onClose={() => setViewing(null)} />}
    </>
  )
}
