import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { fraud } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { StatusChip } from '../components/Chip'
import { SelectField } from '../components/Field'
import { dateTime, words } from '../components/format'
import { Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import styles from '../components/Screens.module.css'
import { NoteBox } from '../cases/NoteBox'
import { flagTypeLabels, targetLabels, targetPaths } from './labels'

type Detail = Schemas['AdminFlagDetail']

/** AD-12: one flag — what it is about, the evidence, notes and history; close it as actioned or dismissed. */
export default function FraudFlagDetailPage() {
  const { id = '' } = useParams()
  const online = useOnline()
  const queryClient = useQueryClient()
  const detail = useQuery({ queryKey: ['flag', id], queryFn: () => fraud.detail(id) })
  const [closing, setClosing] = useState(false)
  const [outcome, setOutcome] = useState('Actioned')

  if (detail.isLoading) return <LoadingState rows={10} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const d: Detail = detail.data
  const title = flagTypeLabels[d.flagType ?? ''] ?? words(d.flagType)
  const open = d.status === 'Open'

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ['flags'] })
    await detail.refetch()
  }

  return (
    <>
      <p><Link to="/trust/flags">← Fraud flags</Link></p>
      <PageHeader title={title} subtitle={
        <span className={styles.headerMeta}>
          <StatusChip status={d.status} />
          <StatusChip status={d.severity} label={`${d.severity} severity`} />
          <span>{d.source === 'Rule' ? 'Automatic rule' : 'Added by staff'} · {dateTime(d.createdAtUtc)}</span>
          {d.resolvedAtUtc && <span>· closed {dateTime(d.resolvedAtUtc)}{d.resolvedBy ? ` by ${d.resolvedBy}` : ''}</span>}
        </span>
      } />

      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title="About">
            <ul className={styles.list}>
              {(d.targets ?? []).map((t) => (
                <li key={`${t.type}-${t.id}`}>
                  <span><span className="muted">{targetLabels[t.type ?? ''] ?? t.type}: </span>
                    {targetPaths[t.type ?? ''] ? <Link to={`${targetPaths[t.type!]}${t.id}`}>{t.label}</Link> : t.label}</span>
                  {t.type === 'User' && d.targetAccountStatus && <StatusChip status={d.targetAccountStatus} />}
                </li>
              ))}
            </ul>
            {d.note && <blockquote className={styles.quote} style={{ marginTop: 12 }}>{d.note}</blockquote>}
            <p className="muted">To restrict or suspend, open the person or provider above.</p>
          </Card>

          <Card title="Evidence">
            {(d.evidence?.length ?? 0) === 0 ? <p className="muted">No linked records.</p> : (
              <ul className={styles.list}>
                {d.evidence!.map((e, i) => (
                  <li key={i}>
                    <span>{e.label}{e.bookingNumber && <> · {e.bookingPublicId ? <Link to={`/bookings/${e.bookingPublicId}`}>{e.bookingNumber}</Link> : e.bookingNumber}</>}</span>
                    <span className="muted">{dateTime(e.atUtc)}</span>
                  </li>
                ))}
              </ul>
            )}
          </Card>

          <Card title="Notes">
            {(d.notes?.length ?? 0) === 0 ? <p className="muted">No notes yet.</p> : (
              <ol className={styles.feed}>
                {d.notes!.map((n, i) => (
                  <li key={i} className={styles.internal}><header><strong>{n.author}</strong><span>{dateTime(n.createdAtUtc)}</span></header><p>{n.body}</p></li>
                ))}
              </ol>
            )}
            <NoteBox onSave={async (body, key) => { await fraud.note(id, body, key); await detail.refetch() }} />
          </Card>
        </div>

        <aside className={styles.side}>
          <Card title="Decision">
            <div className={styles.actionsGrid}>
              {open ? <Button disabled={!online} onClick={() => setClosing(true)}>Close flag</Button> : <p className="muted">This flag is closed.</p>}
            </div>
          </Card>
          <Card title="History">
            <ol className={styles.timeline}>
              {(d.history ?? []).map((h, i) => (
                <li key={i}>{words(h.action)}{h.actor ? ` · ${h.actor}` : ''}<span>{dateTime(h.atUtc)}{h.note ? ` · “${h.note}”` : ''}</span></li>
              ))}
            </ol>
          </Card>
        </aside>
      </div>

      <SensitiveDialog open={closing} title="Close flag" actionLabel="Close flag" textLabel="What you found"
        consequence={<>Close the flag <strong>{title}</strong>. Closing it changes no account by itself.</>}
        onClose={() => { setClosing(false); setOutcome('Actioned') }} onReload={() => detail.refetch()}
        onConfirm={async (reason, key) => { await fraud.close(id, outcome, reason, d.etag ?? null, key); showToast('Flag closed'); await refresh() }}>
        <SelectField label="Outcome" value={outcome} onChange={(e) => setOutcome(e.target.value)}>
          <option value="Actioned">Actioned — something was done about it</option>
          <option value="Dismissed">Dismissed — nothing wrong found</option>
        </SelectField>
      </SensitiveDialog>
    </>
  )
}
