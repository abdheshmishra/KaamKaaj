import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { companyApi } from '../../api/company'
import bookingStyles from '../../booking/Booking.module.css'
import { Button } from '../../components/Button'
import { buttonClass } from '../../components/buttonClass'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner, TextArea } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatDayTime } from '../../format/dates'
import { formatTime } from '../../format/format'
import jobStyles from '../jobs/Jobs.module.css'
import { isConflict } from '../jobs/jobErrorText'
import { jobKey } from '../queryKeys'
import { IdCheckChip } from './CompanyParts'
import { companyErrorText } from './companyErrorText'
import { readiness, teamKey } from './team'
import { useWorkJob } from '../jobs/useWorkJob'

/**
 * CO-06 Choose the team member who does a company job, or change them before travel starts (FR-COM-017). Members
 * who can't take jobs now are shown with the reason and can't be picked; the server checks the rest (working hours,
 * another job at that time) and says why if it refuses.
 */
export function AssignPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const online = useOnline()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const job = useWorkJob(bookingId, lang)
  const team = useQuery({ queryKey: teamKey, queryFn: companyApi.team })
  const [picked, setPicked] = useState('')
  const [note, setNote] = useState('')
  const [confirming, setConfirming] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(crypto.randomUUID())
  const back = `/work/jobs/${bookingId}`
  const reassigning = job.data?.allowedActions.includes('reassign') ?? false
  const save = useMutation({
    mutationFn: () => reassigning
      ? companyApi.reassign(bookingId, picked, note.trim() || null, key.current)
      : companyApi.assign(bookingId, picked, key.current),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: jobKey(bookingId) })
      void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
      void queryClient.invalidateQueries({ queryKey: teamKey })
      void navigate(back, { replace: true, state: { note: reassigning ? 'reassigned' : 'assigned' } })
    },
    onError: async (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
      setProblem(companyErrorText(t, error))
      if (isConflict(error)) await queryClient.invalidateQueries({ queryKey: jobKey(bookingId) })
    },
  })

  if (job.isPending || team.isPending) return <LoadingState />
  if (job.isError) return <ErrorState error={job.error} onRetry={() => void job.refetch()} />
  if (team.isError) return <ErrorState error={team.error} onRetry={() => void team.refetch()} />
  const b = job.data
  const current = b.member?.publicId
  const title = t(reassigning ? 'company.assign.titleChange' : 'company.assign.title')
  const header = (
    <>
      <p className={jobStyles.backLink}><Link to={back}>{t('jobs.back')}</Link></p>
      <h1>{title}</h1>
      <p className={jobStyles.muted}>
        {b.service.name} · {b.bookingNumber} · {formatDayTime(b.slotStartUtc, lang)} – {formatTime(b.slotEndUtc, lang)}
        {' · '}{t('work.area', { municipality: b.address.municipality, ward: b.address.wardNo })}
      </p>
    </>
  )
  if (!b.allowedActions.includes('assign') && !reassigning) {
    return <>{header}<Banner tone="info">{t('company.assign.notNow')}</Banner></>
  }
  const members = team.data.members.filter((m) => m.status === 'Active' && m.userId !== current)
  const choice = members.find((m) => m.userId === picked)
  if (members.length === 0) {
    return (
      <>
        {header}
        <EmptyState message={t('company.assign.nobody')}
          action={<Link className={buttonClass()} to="/work/team/invite">{t('company.team.invite')}</Link>} />
      </>
    )
  }

  return (
    <>
      {header}
      {b.assignDueAtUtc && !b.member && (
        <p className={b.assignmentOverdue ? jobStyles.due : jobStyles.muted}>{t('jobs.assignBy', { time: formatDayTime(b.assignDueAtUtc, lang) })}</p>
      )}
      {reassigning && b.member && <Banner tone="info">{t('company.assign.changeNote', { name: b.member.firstName })}</Banner>}
      {problem && <Banner tone="danger">{problem}</Banner>}
      <fieldset className={bookingStyles.section} style={{ border: 0, padding: 0, marginTop: 'var(--space-4)' }}>
        <legend className={formStyles.label}>{t('company.assign.who')}</legend>
        <ul className={bookingStyles.options}>
          {members.map((m) => {
            const state = readiness(t, m)
            return (
              <li key={m.memberId}>
                <label className={bookingStyles.option}>
                  <input type="radio" name="member" disabled={!state.ready} checked={picked === m.userId}
                    onChange={() => { setPicked(m.userId); setProblem(null) }} />
                  <span style={{ display: 'grid', gap: 'var(--space-1)', flex: 1 }}>
                    <span>{m.fullName ?? m.phone}{m.isMe && <> · {t('company.team.you')}</>}</span>
                    <span className={jobStyles.muted}>{state.text}</span>
                  </span>
                  <IdCheckChip status={m.kycStatus} />
                </label>
              </li>
            )
          })}
        </ul>
      </fieldset>
      {reassigning && (
        <TextArea label={t('company.assign.noteLabel')} maxLength={500} rows={2} value={note} onChange={(e) => setNote(e.target.value)} />
      )}
      <p className={jobStyles.muted}>{t('company.assign.customerSees')}</p>
      {confirming && choice ? (
        <ConfirmBox message={t(reassigning ? 'company.assign.sureChange' : 'company.assign.sure', { name: choice.fullName ?? choice.phone, when: formatDayTime(b.slotStartUtc, lang) })}
          confirmLabel={t(reassigning ? 'company.assign.buttonChange' : 'company.assign.button')}
          busy={save.isPending} onConfirm={() => save.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <div className={formStyles.actions}>
          <Button disabled={!online} onClick={() => {
            if (!choice) { setProblem(t('company.assign.pickFirst')); return }
            setConfirming(true)
          }}>{t(reassigning ? 'company.assign.buttonChange' : 'company.assign.button')}</Button>
          <Link to={back}>{t('common.back')}</Link>
        </div>
      )}
    </>
  )
}
