import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { bookings, type Reason } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { SelectField } from '../components/Field'
import { date, dateTime, money, words } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { useReasons } from '../components/useReasons'
import styles from '../components/Screens.module.css'
import { AddFlagDialog } from '../trust/AddFlagDialog'
import { bookingStatusLabels, bookingTypeLabels, travelledStatuses } from './labels'

type Detail = Schemas['AdminBookingDetail']

/** AD-08: one booking — parties, timeline, price and quotes, payments, cancellation, related records; cancel or complete. */
export default function BookingDetailPage() {
  const { id = '' } = useParams()
  const online = useOnline()
  const queryClient = useQueryClient()
  const canCases = useCan('disputes.view')
  const canFlag = useCan('fraud.manage')
  const canReviews = useCan('reviews.moderate')
  const detail = useQuery({ queryKey: ['booking', id], queryFn: () => bookings.detail(id) })
  const [action, setAction] = useState<'cancel' | 'complete' | 'flag' | null>(null)
  const [customerCaused, setCustomerCaused] = useState<'' | 'yes' | 'no'>('')
  const [followUp, setFollowUp] = useState('')
  const reasons = useReasons('admin-cancel', action === 'cancel')

  if (detail.isLoading) return <LoadingState rows={12} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const d: Detail = detail.data
  const allowed = new Set(d.allowedActions ?? [])
  const number = d.bookingNumber ?? 'Booking'
  const travelled = travelledStatuses.has(d.status ?? '') || (d.timeline ?? []).some((t) => t.to === 'WorkerEnRoute')
  const followUps = (d.related?.cases ?? []).filter((c) => c.type === 'CompletionFollowUp' && !['Resolved', 'Rejected'].includes(c.status ?? ''))
  const customer = d.parties?.customer
  const provider = d.parties?.provider

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ['bookings'] })
    await detail.refetch()
  }

  async function cancel(reason: Reason, key: string) {
    const result = await bookings.cancel(id, { reason, customerCaused: travelled ? customerCaused === 'yes' : null }, key)
    showToast(result.feePayable ? `${number} cancelled · cancellation fee ${money(result.cancellationFee)}` : `${number} cancelled`)
    await refresh()
  }

  async function complete(reason: Reason, key: string) {
    const result = await bookings.completeManual(id, { followUpCaseId: followUp || followUps[0]?.casePublicId, reason }, key)
    showToast(`${number} completed${result.amountDue ? ` · ${money(result.amountDue)} due` : ''}`)
    await refresh()
  }

  const price = d.price
  const c = d.cancellation
  return (
    <>
      <p><Link to="/bookings">← Bookings</Link></p>
      <PageHeader title={number} subtitle={
        <span className={styles.headerMeta}>
          <StatusChip status={d.status} label={bookingStatusLabels[d.status ?? '']} />
          <Chip tone="neutral">{bookingTypeLabels[d.bookingType ?? ''] ?? d.bookingType}</Chip>
          <span>{d.service}</span>
          <span>· {dateTime(d.slotStartUtc)}</span>
        </span>
      } />
      {d.status === 'Disputed' && <Banner tone="danger">A problem was reported. Payouts for this booking are paused until the case is settled.</Banner>}
      {d.disputeWindowEndsUtc && d.status === 'Completed' && <Banner tone="info">The customer can report a problem until {dateTime(d.disputeWindowEndsUtc)}.</Banner>}

      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title="People">
            <dl className={styles.facts}>
              <dt>Customer</dt>
              <dd>{customer ? <Link to={`/people/users/${customer.userPublicId}`}>{customer.name ?? 'Customer'}</Link> : '—'} <span className="muted">{customer?.phoneMasked}</span></dd>
              <dt>Address</dt><dd>{[customer?.addressText, customer?.area].filter(Boolean).join(' · ') || '—'}</dd>
              <dt>Provider</dt>
              <dd>{provider ? <Link to={`/people/providers/${provider.providerPublicId}`}>{provider.displayName}</Link> : <span className="muted">Not assigned</span>}
                {provider && <> <Chip tone="neutral">{provider.type === 'Company' ? 'Company' : 'Individual'}</Chip> <StatusChip status={provider.status} /></>}</dd>
              {provider?.type === 'Company' && (d.parties?.assignments?.length ?? 0) > 0 && <>
                <dt>Team member</dt>
                <dd>{d.parties!.assignments!.map((a, i) => (
                  <div key={i}>{a.memberName ?? '—'} <span className="muted">· {a.isActive ? `since ${dateTime(a.assignedAtUtc)}` : `${dateTime(a.assignedAtUtc)} → ${dateTime(a.endedAtUtc)}${a.endReason ? ` (${words(a.endReason)})` : ''}`}</span></div>
                ))}</dd>
              </>}
              {d.description && <><dt>Customer's note</dt><dd>{d.description}</dd></>}
            </dl>
          </Card>

          <Card title="Price & payment">
            {price && (
              <dl className={styles.facts}>
                {price.unitPrice != null && <><dt>Rate</dt><dd>{money(price.unitPrice)}{price.quantity && price.quantity !== 1 ? ` × ${price.quantity}` : ''}</dd></>}
                {!!price.visitFee && <><dt>Visit fee</dt><dd>{money(price.visitFee)}</dd></>}
                {!!price.inspectionFee && <><dt>Inspection fee</dt><dd>{money(price.inspectionFee)}</dd></>}
                <dt>Estimated total</dt><dd>{money(price.estimatedTotal)}</dd>
                <dt>Final amount</dt><dd>{price.finalAmount == null ? <span className="muted">Not final yet</span> : money(price.finalAmount)}</dd>
                <dt>Commission</dt><dd>{price.commissionPercent != null ? `${price.commissionPercent}%` : '—'}</dd>
                {d.completionMethod && <><dt>Completed by</dt><dd>{words(d.completionMethod)}</dd></>}
              </dl>
            )}
            {(d.quotes?.length ?? 0) > 0 && (
              <>
                <h3 style={{ marginTop: 16 }}>Quotes</h3>
                <ul className={styles.list}>
                  {d.quotes!.flatMap((q) => (q.versions ?? []).map((v) => (
                    <li key={`${q.quotePublicId}-${v.versionNo}`}>
                      <span>{words(q.purpose)} · version {v.versionNo} <span className="muted">· sent {dateTime(v.submittedAtUtc)}</span></span>
                      <span className="num">{money(v.total)} <StatusChip status={v.status} /></span>
                    </li>
                  )))}
                </ul>
              </>
            )}
            {(d.payments?.length ?? 0) > 0 && (
              <>
                <h3 style={{ marginTop: 16 }}>Payments</h3>
                <ul className={styles.list}>
                  {d.payments!.map((p) => (
                    <li key={p.paymentPublicId}>
                      <span>{words(p.purpose)} · {p.method}{p.receiptNumber ? ` · receipt ${p.receiptNumber}` : ''}
                        {p.method === 'Cash' && p.cashRecordedAmount != null && <span className="muted"> · worker recorded {money(p.cashRecordedAmount)}{p.customerConfirmedAmount != null ? `, customer confirmed ${money(p.customerConfirmedAmount)}` : ''}</span>}</span>
                      <span className="num">{money(p.amount)} <StatusChip status={p.status} /></span>
                    </li>
                  ))}
                </ul>
              </>
            )}
          </Card>

          {c && (
            <Card title="Cancellation">
              <dl className={styles.facts}>
                <dt>When</dt><dd>{dateTime(c.cancelledAtUtc)} by {words(c.byRole)}</dd>
                <dt>Reason</dt><dd>{words(c.reasonCode)}{c.note ? ` — “${c.note}”` : ''}</dd>
                <dt>Customer caused</dt><dd>{c.customerCaused ? 'Yes' : 'No'}</dd>
                <dt>Fee</dt><dd>{c.fee ? `${money(c.fee)}${c.policyCode ? ` (${words(c.policyCode)})` : ''}` : 'None'}</dd>
              </dl>
            </Card>
          )}

          <Card title="Timeline">
            <ol className={styles.timeline}>
              {(d.timeline ?? []).map((t, i) => (
                <li key={i}>
                  {bookingStatusLabels[t.to ?? ''] ?? words(t.action ?? t.to)}{t.actorRole ? <span className="muted" style={{ display: 'inline' }}> · {words(t.actorRole)}</span> : null}
                  <span>{dateTime(t.atUtc)}{t.reason ? ` · ${words(t.reason)}` : ''}{t.note ? ` · “${t.note}”` : ''}</span>
                </li>
              ))}
            </ol>
            {(d.photos?.length ?? 0) > 0 && <p className="muted" style={{ marginTop: 12 }}>Photos: {d.photos!.map((p) => words(p.kind)).join(', ')} (open them from the case evidence).</p>}
            {d.chatNote && <p className="muted">{d.chatNote}</p>}
          </Card>
        </div>

        <aside className={styles.side}>
          <Card title="Actions">
            <div className={styles.actionsGrid}>
              {allowed.has('completeManual') && <Button disabled={!online || followUps.length === 0} onClick={() => setAction('complete')}>Complete booking</Button>}
              {allowed.has('completeManual') && followUps.length === 0 && <small className="muted">Needs an open completion follow-up case.</small>}
              {allowed.has('cancel') && <Button variant="danger" disabled={!online} onClick={() => setAction('cancel')}>Cancel booking</Button>}
              {canFlag && <Button variant="ghost" disabled={!online} onClick={() => setAction('flag')}>Add fraud flag</Button>}
              {allowed.size === 0 && !canFlag && <p className="muted">No actions for you on this booking.</p>}
            </div>
          </Card>
          <Card title="Related">
            <ul className={styles.list}>
              {(d.related?.cases ?? []).map((rc) => (
                <li key={rc.casePublicId}>
                  {canCases ? <Link to={`/cases/${rc.casePublicId}`}>{rc.caseNumber}</Link> : <span>{rc.caseNumber}</span>}
                  <span>{words(rc.type)} <StatusChip status={rc.status} /></span>
                </li>
              ))}
              {d.related?.parentBooking && (
                <li><span>Follow-up of <Link to={`/bookings/${d.related.parentBooking.bookingPublicId}`}>{d.related.parentBooking.bookingNumber}</Link></span></li>
              )}
              {(d.related?.followUpBookings ?? []).map((b) => (
                <li key={b.bookingPublicId}><span>Rework <Link to={`/bookings/${b.bookingPublicId}`}>{b.bookingNumber}</Link></span><StatusChip status={b.status} /></li>
              ))}
              {(d.related?.reviews ?? []).map((r) => (
                <li key={r.reviewPublicId}>
                  <span>{canReviews ? <Link to={`/trust/reviews?open=${r.reviewPublicId}`}>Review</Link> : 'Review'} <span className={styles.stars}>{'★'.repeat(r.rating ?? 0)}</span></span>
                  {r.hidden && <Chip tone="warning">Hidden</Chip>}
                </li>
              ))}
              {(d.related?.fraudFlags ?? []).map((f) => (
                <li key={f.flagPublicId}><span><Link to={`/trust/flags/${f.flagPublicId}`}>{words(f.flagType)}</Link> <span className="muted">· {date(f.createdAtUtc)}</span></span><StatusChip status={f.status} /></li>
              ))}
            </ul>
            {!d.related?.cases?.length && !d.related?.parentBooking && !d.related?.followUpBookings?.length && !d.related?.reviews?.length && !d.related?.fraudFlags?.length && <p className="muted">Nothing linked.</p>}
          </Card>
        </aside>
      </div>

      <SensitiveDialog open={action === 'cancel'} title="Cancel booking" reasons={reasons} actionLabel="Cancel booking" variant="danger"
        consequence={<>Cancel <strong>{number}</strong>? The customer and the provider are told. {travelled ? 'The worker has already set off.' : 'No one is charged.'}</>}
        canConfirm={!travelled || customerCaused !== ''}
        onConfirm={cancel} onClose={() => { setAction(null); setCustomerCaused('') }} onReload={() => detail.refetch()}>
        {travelled && (
          <fieldset className={styles.fieldGap} style={{ border: 'none', padding: 0 }}>
            <legend>Did the customer cause the cancellation?</legend>
            <label className={styles.check}><input type="radio" name="caused" checked={customerCaused === 'yes'} onChange={() => setCustomerCaused('yes')} />Yes — the cancellation fee applies</label>
            <label className={styles.check}><input type="radio" name="caused" checked={customerCaused === 'no'} onChange={() => setCustomerCaused('no')} />No — no fee</label>
          </fieldset>
        )}
      </SensitiveDialog>
      <SensitiveDialog open={action === 'complete'} title="Complete booking" actionLabel="Complete booking"
        consequence={<>Mark <strong>{number}</strong> as completed for the customer who hasn't confirmed. Payment then follows the normal rules.</>}
        onConfirm={complete} onClose={() => { setAction(null); setFollowUp('') }} onReload={() => detail.refetch()}>
        {followUps.length > 1 && (
          <SelectField label="Follow-up case" value={followUp} onChange={(e) => setFollowUp(e.target.value)}>
            {followUps.map((f) => <option key={f.casePublicId} value={f.casePublicId}>{f.caseNumber}</option>)}
          </SelectField>
        )}
        {followUps.length === 1 && <p className="muted">Recorded against follow-up case {followUps[0].caseNumber}; close that case afterwards.</p>}
      </SensitiveDialog>
      <AddFlagDialog open={action === 'flag'} onClose={() => setAction(null)} target={{ bookingId: id }} label={number} onDone={() => void detail.refetch()} />
    </>
  )
}
