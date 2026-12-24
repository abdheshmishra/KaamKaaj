import { useQuery } from '@tanstack/react-query'
import type { Schemas } from '../api/types'
import { Button } from '../components/Button'
import { StatusChip } from '../components/Chip'
import { dateTime, money, words } from '../components/format'
import { ErrorState, LoadingState } from '../components/States'
import styles from '../components/Screens.module.css'
import { bookingStatusLabels } from '../bookings/labels'

/** AD-10 evidence: the booking's timeline, quotes, payments, refunds, cancellation and photos (each photo view is logged). */
export function EvidencePanel({ load, caseId, onOpenFile }: {
  load: () => Promise<Schemas['CaseEvidence']>; caseId: string; onOpenFile: (fileId: string, title: string) => void
}) {
  const evidence = useQuery({ queryKey: ['case-evidence', caseId], queryFn: load })
  if (evidence.isLoading) return <LoadingState rows={5} label="Loading evidence" />
  if (evidence.error || !evidence.data) return <ErrorState error={evidence.error} onRetry={() => evidence.refetch()} />
  const e = evidence.data
  return (
    <div className={styles.column}>
      {(e.photos?.length ?? 0) > 0 && (
        <section>
          <h3>Photos</h3>
          <div className={styles.photos}>
            {e.photos!.map((p, i) => (
              <Button key={p.fileId} small variant="secondary" onClick={() => onOpenFile(p.fileId!, `${words(p.kind)} ${i + 1}`)}>{words(p.kind)} {i + 1}</Button>
            ))}
          </div>
        </section>
      )}
      <section>
        <h3>Timeline</h3>
        <ol className={styles.timeline}>
          {(e.timeline ?? []).map((t, i) => (
            <li key={i}>{bookingStatusLabels[t.to ?? ''] ?? words(t.action ?? t.to)}{t.actorRole && <span className="muted" style={{ display: 'inline' }}> · {words(t.actorRole)}</span>}
              <span>{dateTime(t.atUtc)}{t.reason ? ` · ${words(t.reason)}` : ''}{t.note ? ` · “${t.note}”` : ''}</span></li>
          ))}
        </ol>
      </section>
      {(e.quotes?.length ?? 0) > 0 && (
        <section>
          <h3>Quotes</h3>
          <ul className={styles.list}>
            {e.quotes!.flatMap((q) => (q.versions ?? []).map((v) => (
              <li key={`${q.quotePublicId}-${v.versionNo}`}><span>{words(q.purpose)} · version {v.versionNo} · {dateTime(v.submittedAtUtc)}</span><span>{money(v.total)} <StatusChip status={v.status} /></span></li>
            )))}
          </ul>
        </section>
      )}
      {((e.payments?.length ?? 0) > 0 || (e.refunds?.length ?? 0) > 0) && (
        <section>
          <h3>Money</h3>
          <ul className={styles.list}>
            {(e.payments ?? []).map((p) => (
              <li key={p.paymentPublicId}>
                <span>{words(p.purpose)} · {p.method}{p.method === 'Cash' && p.cashRecordedAmount != null ? ` · worker recorded ${money(p.cashRecordedAmount)}${p.customerConfirmedAmount != null ? `, customer confirmed ${money(p.customerConfirmedAmount)}` : ''}` : ''}</span>
                <span>{money(p.amount)} <StatusChip status={p.status} /></span>
              </li>
            ))}
            {(e.refunds ?? []).map((r) => (
              <li key={r.refundPublicId}><span>Refund · {r.faultParty} at fault · {r.method} · {dateTime(r.createdAtUtc)}</span><span>{money(r.amount)} <StatusChip status={r.status} /></span></li>
            ))}
          </ul>
        </section>
      )}
      {e.cancellation && (
        <section>
          <h3>Cancellation</h3>
          <p>{dateTime(e.cancellation.cancelledAtUtc)} by {words(e.cancellation.byRole)} · {words(e.cancellation.reasonCode)}{e.cancellation.fee ? ` · fee ${money(e.cancellation.fee)}` : ''}</p>
        </section>
      )}
    </div>
  )
}
