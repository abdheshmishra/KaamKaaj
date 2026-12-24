import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError, newIdempotencyKey } from '../api/client'
import { support } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { Dialog } from '../components/Dialog'
import { TextArea } from '../components/Field'
import { dateTime, money, words } from '../components/format'
import { isConflict, loggedNotice } from '../components/dialogRules'
import { Banner, Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, InlineError, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { useReasons } from '../components/useReasons'
import styles from '../components/Screens.module.css'
import { bookingStatusLabels } from '../bookings/labels'
import { CaseActivityFeed } from '../cases/CaseActivity'
import { RequestInfoDialog } from '../cases/CaseDialogs'
import { ChatReader } from '../cases/ChatReader'
import { caseStatusLabels, caseTypeLabels } from '../cases/labels'
import { NoteBox } from '../cases/NoteBox'
import { OutcomeEditor } from '../cases/OutcomeEditor'
import { outcomesOf, type OutcomeState } from '../cases/outcomes'
import { SlaChip } from '../cases/SlaChip'

type Detail = Schemas['SupportCaseDetail']

/** SP-02: an assigned case — a limited booking view, the conversation, notes; ask, recommend or escalate. */
export default function SupportCaseDetailPage() {
  const { id = '' } = useParams()
  const online = useOnline()
  const queryClient = useQueryClient()
  const canChat = useCan('chat.read-for-assigned-case')
  const detail = useQuery({ queryKey: ['my-case', id], queryFn: () => support.detail(id) })
  const [action, setAction] = useState<'info' | 'recommend' | 'escalate' | null>(null)
  const reasons = useReasons('support-escalation', action === 'escalate')

  if (detail.isLoading) return <LoadingState rows={12} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const d: Detail = detail.data
  const allowed = new Set(d.allowedActions ?? [])
  const number = d.caseNumber ?? 'Case'
  const b = d.booking

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ['my-cases'] })
    await detail.refetch()
  }

  return (
    <>
      <p><Link to="/support/cases">← My cases</Link></p>
      <PageHeader title={number} subtitle={
        <span className={styles.headerMeta}>
          <StatusChip status={d.status} label={caseStatusLabels[d.status ?? '']} />
          <Chip tone="neutral">{caseTypeLabels[d.type ?? ''] ?? d.type}</Chip>
          {d.category && <span>{words(d.category)}</span>}
        </span>
      } />
      {d.escalatedAtUtc && <Banner tone="info">You escalated this case {dateTime(d.escalatedAtUtc)}. An admin will decide.</Banner>}

      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title="What happened">
            <p style={{ whiteSpace: 'pre-wrap', marginTop: 0 }}>{d.description ?? <span className="muted">No description.</span>}</p>
          </Card>
          {b && (
            <Card title="Booking">
              <dl className={styles.facts}>
                <dt>Service</dt><dd>{b.service}</dd>
                <dt>Status</dt><dd>{bookingStatusLabels[b.status ?? ''] ?? words(b.status)}</dd>
                <dt>When</dt><dd>{dateTime(b.slotStartUtc)}{b.area ? ` · ${b.area}` : ''}</dd>
                <dt>Customer</dt><dd>{b.customer ?? '—'}</dd>
                <dt>Provider</dt><dd>{b.provider?.displayName ?? '—'}{b.memberFirstName ? ` (${b.memberFirstName})` : ''}</dd>
                {b.payment && <><dt>Payment</dt><dd>{money(b.payment.amount)} · {b.payment.method} · {words(b.payment.status)}</dd></>}
                {b.workSubmittedAtUtc && <><dt>Work submitted</dt><dd>{dateTime(b.workSubmittedAtUtc)}</dd></>}
              </dl>
              {(b.quotes?.length ?? 0) > 0 && (
                <ul className={styles.list} style={{ marginTop: 12 }}>
                  {b.quotes!.map((q) => <li key={q.versionNo}><span>Quote version {q.versionNo} · {dateTime(q.atUtc)}</span><span>{money(q.total)} {q.approved && <Chip tone="success">Approved</Chip>}</span></li>)}
                </ul>
              )}
              <ol className={styles.timeline} style={{ marginTop: 12 }}>
                {(b.timeline ?? []).map((t, i) => <li key={i}>{bookingStatusLabels[t.status ?? ''] ?? words(t.status)}<span>{dateTime(t.atUtc)}{t.actorRole ? ` · ${words(t.actorRole)}` : ''}</span></li>)}
              </ol>
            </Card>
          )}
          <Card title="Conversation">
            <CaseActivityFeed items={d.activity ?? []} />
            {allowed.has('addNote') && <NoteBox onSave={async (body, key) => { await support.note(id, body, key); await detail.refetch() }} />}
          </Card>
          {d.chatAvailable && canChat && (
            <Card title="Booking chat">
              <ChatReader caseId={id} load={(cursor) => support.chat(id, cursor)} />
            </Card>
          )}
        </div>

        <aside className={styles.side}>
          <Card title="Next step">
            <div className={styles.actionsGrid}>
              {allowed.has('requestInfo') && <Button variant="secondary" disabled={!online} onClick={() => setAction('info')}>Ask for information</Button>}
              {allowed.has('recommend') && <Button disabled={!online} onClick={() => setAction('recommend')}>Recommend an outcome</Button>}
              {allowed.has('escalate') && <Button variant="danger" disabled={!online} onClick={() => setAction('escalate')}>Escalate to an admin</Button>}
              {allowed.size === 0 && <p className="muted">Nothing to do on this case now.</p>}
            </div>
          </Card>
          <Card title="Timing">
            <dl className={styles.facts}>
              <dt>First reply</dt><dd>{d.sla?.firstRespondedAtUtc ? dateTime(d.sla.firstRespondedAtUtc) : <>due {dateTime(d.sla?.firstResponseDueAtUtc)}</>}</dd>
              <dt>Resolve by</dt><dd><SlaChip dueUtc={d.sla?.resolutionDueAtUtc} overdue={d.sla?.overdue} status={d.sla?.slaStatus} /></dd>
            </dl>
            {d.paymentsPaused && <p className="muted">Payouts for the booking are paused.</p>}
          </Card>
        </aside>
      </div>

      <RequestInfoDialog open={action === 'info'} caseNumber={number} onClose={() => setAction(null)}
        onSend={async (body, key) => { await support.requestInfo(id, body, key); showToast('Question sent'); await refresh() }} />
      {action === 'recommend' && (
        <RecommendDialog caseNumber={number} onClose={() => setAction(null)}
          onSend={async (body, key) => { await support.recommend(id, body, key); showToast('Recommendation sent to the admins'); await refresh() }} />
      )}
      <SensitiveDialog open={action === 'escalate'} title="Escalate to an admin" reasons={reasons} actionLabel="Escalate" variant="danger"
        consequence={<>An admin takes over the decision on <strong>{number}</strong>. You can still add notes.</>}
        onConfirm={async (reason, key) => { await support.escalate(id, reason, key); showToast('Case escalated'); await refresh() }}
        onClose={() => setAction(null)} onReload={() => detail.refetch()} />
    </>
  )
}

function RecommendDialog({ caseNumber, onClose, onSend }: {
  caseNumber: string; onClose: () => void; onSend: (body: Schemas['CaseRecommendRequest'], key: string) => Promise<unknown>
}) {
  const online = useOnline()
  const [state, setState] = useState<OutcomeState>({})
  const [reasoning, setReasoning] = useState('')
  const [touched, setTouched] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const [key, setKey] = useState(newIdempotencyKey)
  const { outcomes, problem } = outcomesOf(state)
  const reasoningProblem = reasoning.trim().length < 10 ? 'Explain the recommendation in 10 to 1,000 characters.' : null

  async function send() {
    setTouched(true)
    if (problem || reasoningProblem) return
    setBusy(true)
    setError(null)
    try {
      await onSend({ outcomes, reasoning: reasoning.trim() }, key)
      setBusy(false)
      onClose()
    } catch (e) {
      setBusy(false)
      setError(e)
      if (e instanceof ApiError && !e.isNetwork) setKey(newIdempotencyKey())
    }
  }

  return (
    <Dialog open title={`Recommend an outcome — ${caseNumber}`} onClose={onClose} busy={busy} wide
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={busy}>Cancel</Button>
        <Button busy={busy} disabled={!online} onClick={send}>Send recommendation</Button>
      </>}>
      <p className="muted">An admin sees your recommendation and decides. Nothing changes for the customer or provider yet.</p>
      <OutcomeEditor value={state} onChange={setState} />
      {touched && problem && <p className={styles.filterError} role="alert">{problem}</p>}
      <TextArea label="Why" value={reasoning} maxLength={1000} onChange={(e) => setReasoning(e.target.value)} error={touched ? reasoningProblem : null} />
      <p className="muted">{loggedNotice}</p>
      {isConflict(error) ? <p className={styles.filterError} role="alert">This case changed. Close and open it again.</p> : <InlineError error={error} />}
    </Dialog>
  )
}
