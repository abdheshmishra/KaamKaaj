import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { people, type Reason } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { Chip, StatusChip } from '../components/Chip'
import { TextField } from '../components/Field'
import { ageSince, date, dateTime, money, words } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { useReasons } from '../components/useReasons'
import styles from '../components/Screens.module.css'
import { AddFlagDialog } from '../trust/AddFlagDialog'
import { blockLabels, roleLabels } from './labels'

type Detail = Schemas['AdminUserDetail']
type Action = 'restrict' | 'suspend' | 'reactivate' | 'reveal' | 'flag' | null

/** End of the chosen Kathmandu day, as UTC. */
function endOfDay(day: string): string {
  return new Date(`${day}T23:59:59+05:45`).toISOString()
}

/** AD-07: one person's account, links, cases and restrictions, and the account actions. */
export default function UserDetailPage() {
  const { id = '' } = useParams()
  const online = useOnline()
  const queryClient = useQueryClient()
  const canSeeCases = useCan('disputes.view')
  const detail = useQuery({ queryKey: ['user', id], queryFn: () => people.user(id) })
  const [action, setAction] = useState<Action>(null)
  const [tellUser, setTellUser] = useState(true)
  const [endsOn, setEndsOn] = useState('')
  const [cancelBookings, setCancelBookings] = useState(false)
  const [phone, setPhone] = useState<string | null>(null)
  const reasons = useReasons('restriction', action === 'restrict' || action === 'suspend')

  if (detail.isLoading) return <LoadingState rows={12} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const d: Detail = detail.data
  const allowed = new Set(d.allowedActions ?? [])
  const name = d.name ?? 'This person'
  const r = d.restriction

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ['users'] })
    await detail.refetch()
  }

  function close() {
    setAction(null)
    setTellUser(true)
    setEndsOn('')
    setCancelBookings(false)
  }

  async function restrict(reason: Reason, key: string) {
    await people.restrict(id, { reason, tellUser, endsAtUtc: endsOn ? endOfDay(endsOn) : null }, d.etag ?? null, key)
    showToast(`${name} is restricted`)
    await refresh()
  }

  async function suspend(reason: Reason, key: string) {
    const result = await people.suspend(id, { reason, tellUser, cancelActiveBookings: cancelBookings }, d.etag ?? null, key)
    const cancelled = result.cancelledBookings?.length ?? 0
    showToast(cancelled > 0 ? `${name} is suspended · ${cancelled} booking${cancelled === 1 ? '' : 's'} cancelled` : `${name} is suspended`)
    await refresh()
  }

  async function reactivate(reason: Reason, key: string) {
    await people.reactivate(id, reason, d.etag ?? null, key)
    showToast(`${name} is active again`)
    await refresh()
  }

  async function reveal(reason: Reason, key: string) {
    const result = await people.revealPhone(id, reason, key)
    setPhone(result.phoneNumber ?? null)
  }

  const active = d.bookingsSummary?.active ?? 0
  return (
    <>
      <p><Link to="/people/users">← Users</Link></p>
      <PageHeader title={name} subtitle={
        <span className={styles.headerMeta}>
          <StatusChip status={d.status} />
          {(d.roles ?? []).map((x) => <Chip key={x} tone="neutral">{roleLabels[x] ?? words(x)}</Chip>)}
          <span>Joined {date(d.joinedAtUtc)}</span>
          {d.lastActiveAtUtc && <span>· Active {ageSince(d.lastActiveAtUtc)} ago</span>}
        </span>
      } />

      {r && (
        <Banner tone={r.level === 'Suspended' ? 'danger' : 'warning'}>
          <strong>{r.level === 'Suspended' ? 'Suspended' : 'Restricted'}</strong> since {dateTime(r.sinceUtc)}{r.by ? ` by ${r.by}` : ''} ·
          reason: {words(r.reasonCode)}{r.endsAtUtc ? ` · ends ${date(r.endsAtUtc)}` : ''}.
          {(r.blocks?.length ?? 0) > 0 && <> Blocks: {r.blocks!.map((b) => blockLabels[b] ?? words(b)).join(', ')}.</>}
        </Banner>
      )}

      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title="Account">
            <dl className={styles.facts}>
              <dt>Phone</dt>
              <dd>{phone ?? d.phoneMasked ?? '—'} {phone && <Chip tone="warning">Shown — logged</Chip>}</dd>
              <dt>Language</dt><dd>{d.preferredLanguage === 'ne' ? 'Nepali' : 'English'}</dd>
              <dt>Bookings as customer</dt><dd>{d.bookingsSummary?.asCustomer ?? 0} ({active} active)</dd>
              {d.payments && <>
                <dt>Unpaid cancellation fees</dt>
                <dd>{d.payments.unpaidCancellationFeeCount ? `${money(d.payments.unpaidCancellationFees)} (${d.payments.unpaidCancellationFeeCount})` : 'None'}</dd>
              </>}
            </dl>
          </Card>

          {(d.provider?.length ?? 0) > 0 && (
            <Card title="Provider">
              <ul className={styles.list}>
                {d.provider!.map((p) => (
                  <li key={p.providerPublicId}>
                    <span><Link to={`/people/providers/${p.providerPublicId}`}>{p.displayName}</Link> <span className="muted">· {words(p.relation)}</span></span>
                    <span><Chip tone="neutral">{p.type === 'Company' ? 'Company' : 'Individual'}</Chip> <StatusChip status={p.status} /></span>
                  </li>
                ))}
              </ul>
            </Card>
          )}

          {d.cases && (
            <Card title="Cases">
              {d.cases.length === 0 ? <p className="muted">No cases.</p> : (
                <ul className={styles.list}>
                  {d.cases.map((c) => (
                    <li key={c.casePublicId}>
                      {canSeeCases ? <Link to={`/cases/${c.casePublicId}`}>{c.caseNumber}</Link> : <span>{c.caseNumber}</span>}
                      <span>{words(c.type)} <StatusChip status={c.status} /></span>
                    </li>
                  ))}
                </ul>
              )}
            </Card>
          )}

          {d.flags && (
            <Card title="Fraud flags">
              {d.flags.length === 0 ? <p className="muted">No flags.</p> : (
                <ul className={styles.list}>
                  {d.flags.map((f) => (
                    <li key={f.flagPublicId}>
                      <span><Link to={`/trust/flags/${f.flagPublicId}`}>{words(f.flagType)}</Link> <span className="muted">· {f.source === 'Rule' ? 'Automatic' : 'By staff'} · {date(f.createdAtUtc)}</span></span>
                      <span><StatusChip status={f.severity} /> <StatusChip status={f.status} /></span>
                    </li>
                  ))}
                </ul>
              )}
            </Card>
          )}

          <Card title="Restriction history">
            {(d.restrictionHistory?.length ?? 0) === 0 ? <p className="muted">Never restricted.</p> : (
              <ol className={styles.timeline}>
                {d.restrictionHistory!.map((h) => (
                  <li key={h.restrictionId}>
                    <strong>{h.level}</strong> · {words(h.reasonCode)}{h.by ? ` · by ${h.by}` : ''}
                    <span>{dateTime(h.sinceUtc)}{h.liftedAtUtc ? ` → lifted ${dateTime(h.liftedAtUtc)}${h.liftedBy ? ` by ${h.liftedBy}` : ''}` : h.endsAtUtc ? ` → ends ${date(h.endsAtUtc)}` : ''}</span>
                    {h.note && <span>“{h.note}”</span>}
                  </li>
                ))}
              </ol>
            )}
          </Card>
        </div>

        <aside className={styles.side}>
          <Card title="Actions">
            <div className={styles.actionsGrid}>
              {allowed.has('revealPhone') && !phone && <Button variant="secondary" disabled={!online} onClick={() => setAction('reveal')}>Show full phone number</Button>}
              {allowed.has('restrict') && <Button variant="secondary" disabled={!online} onClick={() => setAction('restrict')}>Restrict account</Button>}
              {allowed.has('suspend') && <Button variant="danger" disabled={!online} onClick={() => setAction('suspend')}>Suspend account</Button>}
              {allowed.has('reactivate') && <Button disabled={!online} onClick={() => setAction('reactivate')}>Reactivate account</Button>}
              {allowed.has('addFraudFlag') && <Button variant="ghost" disabled={!online} onClick={() => setAction('flag')}>Add fraud flag</Button>}
              {allowed.size === 0 && <p className="muted">No actions for you on this account.</p>}
              {!online && <small className="muted">Needs a connection.</small>}
            </div>
          </Card>
        </aside>
      </div>

      <SensitiveDialog open={action === 'reveal'} title="Show full phone number" actionLabel="Show number"
        consequence={<>The full number of <strong>{name}</strong> will be shown on this screen. Say why you need it.</>}
        onConfirm={reveal} onClose={close} />
      <SensitiveDialog open={action === 'restrict'} title="Restrict account" reasons={reasons} actionLabel="Restrict account"
        variant="danger" textHint={tellUser ? 'The person is told that their account is restricted.' : undefined}
        consequence={<><strong>{name}</strong> can still sign in and finish bookings already going on, but can't book, accept jobs or send quotes until you lift this.</>}
        onConfirm={restrict} onClose={close} onReload={() => detail.refetch()}>
        <div className={styles.fieldGap}>
          <TextField label="Ends on" optional type="date" value={endsOn} onChange={(e) => setEndsOn(e.target.value)} hint="Leave empty to keep it until someone lifts it." />
          <label className={styles.check}><input type="checkbox" checked={tellUser} onChange={(e) => setTellUser(e.target.checked)} />Tell the person</label>
        </div>
      </SensitiveDialog>
      <SensitiveDialog open={action === 'suspend'} title="Suspend account" reasons={reasons} actionLabel="Suspend account" variant="danger"
        consequence={<><strong>{name}</strong> is signed out everywhere and can't use the app.{active > 0 && <> They have <strong>{active}</strong> active booking{active === 1 ? '' : 's'}.</>}</>}
        onConfirm={suspend} onClose={close} onReload={() => detail.refetch()}>
        <div className={styles.fieldGap}>
          <label className={styles.check}><input type="checkbox" checked={cancelBookings} onChange={(e) => setCancelBookings(e.target.checked)} />
            <span>Cancel their active bookings <small className="muted">(needed for a safety concern; the other side is told and is not charged)</small></span></label>
          <label className={styles.check}><input type="checkbox" checked={tellUser} onChange={(e) => setTellUser(e.target.checked)} />Tell the person</label>
        </div>
      </SensitiveDialog>
      <SensitiveDialog open={action === 'reactivate'} title="Reactivate account" actionLabel="Reactivate account"
        consequence={<><strong>{name}</strong> can use the app normally again.</>}
        onConfirm={reactivate} onClose={close} onReload={() => detail.refetch()} />
      <AddFlagDialog open={action === 'flag'} onClose={close} target={{ subjectUserId: id }} label={name} onDone={() => void detail.refetch()} />
    </>
  )
}
