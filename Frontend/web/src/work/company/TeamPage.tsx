import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router'
import { ApiError } from '../../api/client'
import { companyApi, type TeamInvitation, type TeamMember } from '../../api/company'
import chip from '../../booking/StatusChip.module.css'
import { Button } from '../../components/Button'
import { buttonClass } from '../../components/buttonClass'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner, TextArea } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatDayTime, formatMonthYear } from '../../format/dates'
import { localDigits } from '../../i18n'
import tabs from '../../pages/BookingsPage.module.css'
import jobStyles from '../jobs/Jobs.module.css'
import styles from '../Work.module.css'
import { IdCheckChip } from './CompanyParts'
import { companyErrorText } from './companyErrorText'
import { readiness, teamKey } from './team'

type Tab = 'all' | 'active' | 'pending' | 'invited' | 'removed'
const tabList: Tab[] = ['all', 'active', 'pending', 'invited', 'removed']

/**
 * CO-03 Team: members with their ID check, whether they can be given jobs and their job counts; open invitations
 * (cancel or send again); removing a member (reason needed; not while they still hold jobs — FR-COM-017).
 * The company never sees members' ID documents (FR-COM-018).
 */
export function TeamPage() {
  const { t } = useTranslation()
  const [tab, setTab] = useState<Tab>('all')
  const location = useLocation()
  const [invited] = useState(() => (location.state as { invited?: boolean } | null)?.invited === true)
  const team = useQuery({ queryKey: teamKey, queryFn: companyApi.team })

  if (team.isPending) return <LoadingState />
  if (team.isError) return <ErrorState error={team.error} onRetry={() => void team.refetch()} />
  const { members, invitations } = team.data
  const open = invitations.filter((i) => i.status === 'Pending')
  const shownMembers = members.filter((m) => tab === 'all' || (tab === 'active' && m.status === 'Active' && m.canBeAssigned)
    || (tab === 'pending' && m.status === 'Active' && !m.canBeAssigned) || (tab === 'removed' && m.status === 'Deactivated'))
  const shownInvitations = tab === 'all' || tab === 'invited' ? (tab === 'all' ? open : invitations) : []
  const empty = shownMembers.length === 0 && shownInvitations.length === 0

  return (
    <>
      <p className={jobStyles.backLink}><Link to="/work">{t('work.title')}</Link></p>
      <div className={jobStyles.header}>
        <h1 style={{ margin: 0 }}>{t('company.team.title')}</h1>
        <Link className={buttonClass()} to="/work/team/invite">{t('company.team.invite')}</Link>
      </div>
      {invited && <Banner tone="success">{t('company.team.invitedDone')}</Banner>}
      <div role="tablist" aria-label={t('company.team.title')} className={tabs.tabs}>
        {tabList.map((v) => (
          <button key={v} role="tab" type="button" aria-selected={tab === v} className={tabs.tab} onClick={() => setTab(v)}>
            {t(`company.team.tab.${v}`)}
          </button>
        ))}
      </div>
      {members.length <= 1 && invitations.length === 0 ? (
        <EmptyState message={t('company.team.empty')} action={<Link className={buttonClass()} to="/work/team/invite">{t('company.team.invite')}</Link>} />
      ) : empty ? <EmptyState message={t('company.team.emptyTab')} /> : (
        <>
          {shownMembers.length > 0 && (
            <ul className={styles.list} aria-label={t('company.team.members')}>
              {shownMembers.map((m) => <li key={m.memberId}><MemberRow member={m} /></li>)}
            </ul>
          )}
          {shownInvitations.length > 0 && (
            <section aria-labelledby="invited-title">
              <h2 id="invited-title">{t('company.team.invitations')}</h2>
              <ul className={styles.list}>
                {shownInvitations.map((i) => <li key={i.invitationId}><InvitationRow invitation={i} /></li>)}
              </ul>
            </section>
          )}
        </>
      )}
    </>
  )
}

function MemberRow({ member: m }: { member: TeamMember }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const queryClient = useQueryClient()
  const [panel, setPanel] = useState<'reason' | 'confirm' | null>(null)
  const [reason, setReason] = useState('')
  const [reasonError, setReasonError] = useState<string>()
  const key = useRef(crypto.randomUUID())
  const remove = useMutation({
    mutationFn: () => companyApi.deactivate(m.memberId, reason.trim(), key.current),
    onSuccess: async () => { setPanel(null); await queryClient.invalidateQueries({ queryKey: teamKey }) },
    onError: (error) => {
      setPanel(null)
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
    },
  })
  const state = readiness(t, m)
  const name = m.fullName ?? m.phone
  const heldJobs = remove.error instanceof ApiError && remove.error.code === 'MEMBER_HAS_JOBS'
    ? (remove.error.details.jobs as { publicId: string; bookingNumber: string }[] | undefined) ?? [] : []
  const canRemove = m.status === 'Active' && !m.isMe && !m.isOwner

  return (
    <div className={styles.job} style={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1fr)' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', gap: 'var(--space-3)', flexWrap: 'wrap' }}>
        <div className={styles.jobMain}>
          <p className={styles.jobTitle}>
            {name}{m.isMe && <> · {t('company.team.you')}</>}
          </p>
          <p className={styles.muted}>
            {m.phone} · {t(m.isOwner ? 'company.team.owner' : m.memberRole === 'CompanyAdmin' ? 'company.team.admin' : 'company.team.member')}
          </p>
          <p className={state.ready ? styles.muted : styles.due}>{state.text}</p>
          <p className={styles.muted}>
            {t('company.team.counts', { upcoming: localDigits(m.upcomingJobCount, lang), done: localDigits(m.completedJobCount, lang) })}
            {' · '}{m.status === 'Deactivated' && m.deactivatedAtUtc
              ? t('company.team.removedOn', { date: formatDayTime(m.deactivatedAtUtc, lang) })
              : t('company.team.joined', { date: formatMonthYear(m.joinedAtUtc.slice(0, 10), lang) })}
          </p>
        </div>
        <div className={styles.rowSide}>
          <IdCheckChip status={m.kycStatus} />
          {canRemove && panel === null && (
            <Button variant="secondary" disabled={!online} onClick={() => { setReason(''); setReasonError(undefined); remove.reset(); setPanel('reason') }}>
              {t('company.team.remove')}
            </Button>
          )}
        </div>
      </div>
      {remove.isError && (
        <Banner tone="danger">
          {companyErrorText(t, remove.error)}
          {heldJobs.length > 0 && (
            <ul>{heldJobs.map((j) => <li key={j.publicId}><Link to={`/work/jobs/${j.publicId}`}>{j.bookingNumber}</Link></li>)}</ul>
          )}
        </Banner>
      )}
      {panel === 'reason' && (
        <div className={formStyles.form} style={{ maxWidth: 'none', marginTop: 'var(--space-3)' }}>
          <TextArea label={t('company.team.removeReason')} maxLength={500} rows={2} value={reason} error={reasonError}
            onChange={(e) => setReason(e.target.value)} />
          <div className={formStyles.actions}>
            <Button onClick={() => {
              if (!reason.trim()) { setReasonError(t('errors.field.REQUIRED')); return }
              setPanel('confirm')
            }}>{t('company.team.remove')}</Button>
            <Button variant="secondary" onClick={() => setPanel(null)}>{t('common.back')}</Button>
          </div>
        </div>
      )}
      {panel === 'confirm' && (
        <ConfirmBox danger message={t('company.team.removeSure', { name })} confirmLabel={t('company.team.remove')}
          busy={remove.isPending} onConfirm={() => remove.mutate()} onCancel={() => setPanel(null)} />
      )}
    </div>
  )
}

function InvitationRow({ invitation: i }: { invitation: TeamInvitation }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)
  const revoke = useMutation({
    mutationFn: () => companyApi.revokeInvitation(i.invitationId),
    onSuccess: async () => { setConfirming(false); await queryClient.invalidateQueries({ queryKey: teamKey }) },
    onError: () => setConfirming(false),
  })
  const tone = i.status === 'Pending' ? 'warning' : i.status === 'Accepted' ? 'success' : 'neutral'
  return (
    <div className={styles.job} style={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1fr)' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', gap: 'var(--space-3)', flexWrap: 'wrap' }}>
        <div className={styles.jobMain}>
          <p className={styles.jobTitle}>{i.displayName ?? i.maskedPhone}</p>
          <p className={styles.muted}>{i.displayName && <>{i.maskedPhone} · </>}{t('company.team.invitedOn', { date: formatDayTime(i.invitedAtUtc, i18n.language) })}</p>
          {i.status === 'Pending' && <p className={styles.due}>{t('company.team.expires', { time: formatDayTime(i.expiresAtUtc, i18n.language) })}</p>}
        </div>
        <div className={styles.rowSide}>
          <span className={`${chip.chip} ${chip[tone]}`}>{t(`company.invitationStatus.${i.status}`)}</span>
          {i.status === 'Pending' && !confirming && (
            <Button variant="secondary" disabled={!online} onClick={() => setConfirming(true)}>{t('company.team.cancelInvite')}</Button>
          )}
          {i.status !== 'Accepted' && (
            <Link to={`/work/team/invite?resend=1${i.displayName ? `&name=${encodeURIComponent(i.displayName)}` : ''}`}>{t('company.team.sendAgain')}</Link>
          )}
        </div>
      </div>
      {revoke.isError && <Banner tone="danger">{companyErrorText(t, revoke.error)}</Banner>}
      {confirming && (
        <ConfirmBox message={t('company.team.cancelInviteSure', { name: i.displayName ?? i.maskedPhone })} confirmLabel={t('company.team.cancelInvite')}
          busy={revoke.isPending} onConfirm={() => revoke.mutate()} onCancel={() => setConfirming(false)} />
      )}
    </div>
  )
}
