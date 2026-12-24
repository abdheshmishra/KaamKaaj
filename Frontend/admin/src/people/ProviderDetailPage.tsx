import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { people, type Reason } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { useCan } from '../auth/useMe'
import { Button } from '../components/Button'
import { ActiveChip, Chip, KycStatusChip, StatusChip } from '../components/Chip'
import { count, date, money, words } from '../components/format'
import { Banner, Card, PageHeader } from '../components/Page'
import { SensitiveDialog } from '../components/SensitiveDialog'
import { ErrorState, LoadingState } from '../components/States'
import { showToast } from '../components/toast'
import { useOnline } from '../components/useOnline'
import { useReasons } from '../components/useReasons'
import styles from '../components/Screens.module.css'
import { AddFlagDialog } from '../trust/AddFlagDialog'

type Detail = Schemas['AdminProviderDetail']

/** AD-07: one provider (worker or company): owner, members, services, money held, and suspend / reactivate. */
export default function ProviderDetailPage() {
  const { id = '' } = useParams()
  const online = useOnline()
  const queryClient = useQueryClient()
  const canFlag = useCan('fraud.manage')
  const detail = useQuery({ queryKey: ['provider', id], queryFn: () => people.provider(id) })
  const [action, setAction] = useState<'suspend' | 'reactivate' | 'flag' | null>(null)
  const [cancelBookings, setCancelBookings] = useState(false)
  const reasons = useReasons('restriction', action === 'suspend')

  if (detail.isLoading) return <LoadingState rows={12} />
  if (detail.error || !detail.data) return <ErrorState error={detail.error} onRetry={() => detail.refetch()} />
  const d: Detail = detail.data
  const allowed = new Set(d.allowedActions ?? [])
  const name = d.displayName ?? 'This provider'
  const company = d.company
  const active = d.activeBookings ?? 0

  async function refresh() {
    await queryClient.invalidateQueries({ queryKey: ['providers'] })
    await detail.refetch()
  }

  async function suspend(reason: Reason, key: string) {
    const result = await people.suspendProvider(id, { reason, cancelActiveBookings: cancelBookings }, d.etag ?? null, key)
    const cancelled = result.cancelledBookings?.length ?? 0
    showToast(cancelled ? `${name} is suspended · ${cancelled} booking${cancelled === 1 ? '' : 's'} cancelled` : `${name} is suspended`)
    setCancelBookings(false)
    await refresh()
  }

  async function reactivate(reason: Reason, key: string) {
    await people.reactivateProvider(id, reason, d.etag ?? null, key)
    showToast(`${name} can take jobs again`)
    await refresh()
  }

  const e = d.earnings
  return (
    <>
      <p><Link to="/people/providers">← Providers & companies</Link></p>
      <PageHeader title={name} subtitle={
        <span className={styles.headerMeta}>
          <Chip tone="neutral">{d.type === 'Company' ? 'Company' : 'Individual worker'}</Chip>
          <StatusChip status={d.status} />
          {d.approvedAtUtc && <span>Approved {date(d.approvedAtUtc)}</span>}
          <span>· {d.ratingCount ? `★ ${d.ratingAverage?.toFixed(1)} from ${count(d.ratingCount)}` : 'No ratings yet'} · {count(d.completedJobCount)} jobs done</span>
        </span>
      } />
      {d.status === 'Suspended' && <Banner tone="danger">This provider is suspended: hidden from search and can't take jobs.</Banner>}

      <div className={styles.detail}>
        <div className={styles.column}>
          <Card title={company ? 'Company' : 'Owner'}>
            <dl className={styles.facts}>
              <dt>{company ? 'Company admin' : 'Worker'}</dt>
              <dd>{d.owner ? <Link to={`/people/users/${d.owner.userPublicId}`}>{d.owner.name ?? 'Account'}</Link> : '—'} {d.owner && <StatusChip status={d.owner.status} />}</dd>
              {company && <>
                <dt>Legal name</dt><dd>{company.legalName ?? '—'}</dd>
                <dt>Trade name</dt><dd>{company.tradeName ?? '—'}</dd>
                <dt>Registration no.</dt><dd>{company.registrationNo ?? '—'}</dd>
                <dt>PAN/VAT no.</dt><dd>{company.panVatNo ?? '—'}</dd>
                <dt>Contact</dt><dd>{company.contactPhoneMasked ?? '—'}</dd>
              </>}
              <dt>Active bookings</dt><dd>{active}</dd>
            </dl>
          </Card>

          {company && (
            <Card title={`Team (${company.members?.length ?? 0})`}>
              {(company.members?.length ?? 0) === 0 ? <p className="muted">No members yet.</p> : (
                <ul className={styles.list}>
                  {company.members!.map((m) => (
                    <li key={m.userPublicId}>
                      <span><Link to={`/people/users/${m.userPublicId}`}>{m.name ?? 'Member'}</Link> <span className="muted">· {words(m.memberRole)}{m.isOnDuty ? ' · on duty' : ''}</span></span>
                      <span>{m.kycStatus && <KycStatusChip status={m.kycStatus} />} <StatusChip status={m.status} /></span>
                    </li>
                  ))}
                </ul>
              )}
            </Card>
          )}

          <Card title="Services">
            {(d.services?.length ?? 0) === 0 ? <p className="muted">No services.</p> : (
              <ul className={styles.list}>
                {d.services!.map((s) => (
                  <li key={s.serviceId}>
                    <span>{s.service}</span>
                    <span>{s.rate == null ? <span className="muted">By quotation</span> : money(s.rate)}
                      {s.rateStatus && s.rateStatus === 'OutOfRange' && <> <Chip tone="warning">{words(s.rateStatus)}</Chip></>} <ActiveChip active={s.isActive} /></span>
                  </li>
                ))}
              </ul>
            )}
            {(d.badges?.length ?? 0) > 0 && <p style={{ marginTop: 12 }}>Badges: {d.badges!.map((b) => <Chip key={b.badgePublicId} tone="success">{words(b.badge)}</Chip>)}</p>}
          </Card>
        </div>

        <aside className={styles.side}>
          <Card title="Actions">
            <div className={styles.actionsGrid}>
              {allowed.has('suspendProvider') && <Button variant="danger" disabled={!online} onClick={() => setAction('suspend')}>Suspend provider</Button>}
              {allowed.has('reactivateProvider') && <Button disabled={!online} onClick={() => setAction('reactivate')}>Reactivate provider</Button>}
              {canFlag && <Button variant="ghost" disabled={!online} onClick={() => setAction('flag')}>Add fraud flag</Button>}
              {allowed.size === 0 && !canFlag && <p className="muted">No actions for you on this provider.</p>}
            </div>
          </Card>
          {e && (
            <Card title="Money">
              <div className={styles.grid2}>
                <div className={styles.stat}><span>Online, not paid out</span><strong>{money(e.onlineUnpaid)}</strong></div>
                <div className={styles.stat}><span>Held for disputes</span><strong>{money(e.heldForDispute)}</strong></div>
                <div className={styles.stat}><span>Cash commission owed</span><strong>{money(e.cashCommissionOwed)}</strong></div>
                <div className={styles.stat}><span>Refunds to recover</span><strong>{money(e.refundRecoveryPending)}</strong></div>
              </div>
              {d.payoutAccount && (
                <p className="muted" style={{ marginTop: 12 }}>Payout account {d.payoutAccount.accountNumberMasked} · {words(d.payoutAccount.status)}
                  {d.payoutAccount.holderNameMismatch && <> <Chip tone="warning">Name mismatch</Chip></>}</p>
              )}
            </Card>
          )}
        </aside>
      </div>

      <SensitiveDialog open={action === 'suspend'} title="Suspend provider" reasons={reasons} actionLabel="Suspend provider" variant="danger"
        consequence={<><strong>{name}</strong> is hidden from search and can't take new jobs.{active > 0 && <> They have <strong>{active}</strong> active booking{active === 1 ? '' : 's'}.</>}</>}
        onConfirm={suspend} onClose={() => { setAction(null); setCancelBookings(false) }} onReload={() => detail.refetch()}>
        <label className={styles.check} style={{ marginBottom: 12 }}>
          <input type="checkbox" checked={cancelBookings} onChange={(ev) => setCancelBookings(ev.target.checked)} />
          <span>Cancel their active bookings <small className="muted">(needed for a safety concern; customers are told and not charged)</small></span>
        </label>
      </SensitiveDialog>
      <SensitiveDialog open={action === 'reactivate'} title="Reactivate provider" actionLabel="Reactivate provider"
        consequence={<><strong>{name}</strong> shows in search again and can take jobs.</>}
        onConfirm={reactivate} onClose={() => setAction(null)} onReload={() => detail.refetch()} />
      <AddFlagDialog open={action === 'flag'} onClose={() => setAction(null)} target={{ providerId: id }} label={name} />
    </>
  )
}
