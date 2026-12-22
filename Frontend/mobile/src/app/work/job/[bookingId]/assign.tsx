import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError, newIdempotencyKey } from '../../../../api/client'
import { companyApi } from '../../../../api/company'
import type { ProviderJobDetail } from '../../../../api/work'
import { AppText } from '../../../../components/AppText'
import { Banner } from '../../../../components/Banner'
import { Button } from '../../../../components/Button'
import { ChoiceList } from '../../../../components/Choice'
import { ConfirmBox } from '../../../../components/ConfirmBox'
import { EmptyState, ErrorState, LoadingState } from '../../../../components/States'
import { TextField } from '../../../../components/TextField'
import { formatDayTime } from '../../../../lib/format'
import { useOnline } from '../../../../lib/useOnline'
import { companyErrorText } from '../../../../work/companyErrorText'
import { JobFrame } from '../../../../work/JobFrame'
import { useBackToJob } from '../../../../work/useBackToJob'
import { isConflict } from '../../../../work/jobErrorText'
import { jobKey } from '../../../../work/queryKeys'
import { readiness, teamKey } from '../../../../work/team'

/**
 * CO-06 Choose the team member who does a company job, or change them before travel starts (FR-COM-017). Members
 * who can't take jobs now are shown with the reason and can't be picked; the server checks the rest.
 */
export default function Assign() {
  const { t } = useTranslation()
  return (
    <JobFrame title={t('company.assign.title')} action={(job) => job.allowedActions.includes('assign') || job.allowedActions.includes('reassign')}>
      {(job) => <AssignForm job={job} />}
    </JobFrame>
  )
}

function AssignForm({ job }: { job: ProviderJobDetail }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const queryClient = useQueryClient()
  const backToJob = useBackToJob()
  const team = useQuery({ queryKey: teamKey, queryFn: companyApi.team })
  const [picked, setPicked] = useState('')
  const [note, setNote] = useState('')
  const [confirming, setConfirming] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(newIdempotencyKey())
  const reassigning = job.allowedActions.includes('reassign')
  const save = useMutation({
    meta: { blocking: 'mobile.busy.updatingJob' },
    mutationFn: () => reassigning
      ? companyApi.reassign(job.publicId, picked, note.trim() || null, key.current)
      : companyApi.assign(job.publicId, picked, key.current),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: teamKey })
      return backToJob(job.publicId, { note: reassigning ? 'reassigned' : 'assigned' })
    },
    onError: async (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = newIdempotencyKey()
      setProblem(companyErrorText(t, error))
      if (isConflict(error)) await queryClient.invalidateQueries({ queryKey: jobKey(job.publicId) })
    },
  })
  if (team.isPending) return <LoadingState />
  if (team.isError) return <ErrorState error={team.error} onRetry={() => void team.refetch()} />
  const members = team.data.members.filter((m) => m.status === 'Active' && m.userId !== job.member?.publicId)
  const choice = members.find((m) => m.userId === picked)
  if (members.length === 0) return <EmptyState message={t('company.assign.nobody')} />
  const button = t(reassigning ? 'company.assign.buttonChange' : 'company.assign.button')
  return (
    <>
      {job.assignDueAtUtc && !job.member && (
        <AppText variant="small" tone={job.assignmentOverdue ? 'warning' : 'muted'}>{t('jobs.assignBy', { time: formatDayTime(job.assignDueAtUtc, lang) })}</AppText>
      )}
      {reassigning && job.member && <Banner tone="info">{t('company.assign.changeNote', { name: job.member.firstName })}</Banner>}
      {problem && <Banner tone="danger">{problem}</Banner>}
      <ChoiceList label={t('company.assign.who')} value={picked} testID="member"
        onChange={(userId) => { setPicked(userId); setProblem(null) }}
        options={members.map((m) => {
          const state = readiness(t, m)
          return {
            value: m.userId,
            label: `${m.fullName ?? m.phone}${m.isMe ? ` · ${t('company.team.you')}` : ''}`,
            detail: `${state.text} · ${t(`company.idCheck.${m.kycStatus}`, { defaultValue: m.kycStatus })}`,
            disabled: !state.ready,
          }
        })} />
      {reassigning && <TextField label={t('company.assign.noteLabel')} multiline maxLength={500} value={note} onChangeText={setNote} />}
      <AppText variant="small" tone="muted">{t('company.assign.customerSees')}</AppText>
      {confirming && choice ? (
        <ConfirmBox confirmLabel={button} busy={save.isPending} onConfirm={() => save.mutate()} onCancel={() => setConfirming(false)}
          message={t(reassigning ? 'company.assign.sureChange' : 'company.assign.sure', { name: choice.fullName ?? choice.phone, when: formatDayTime(job.slotStartUtc, lang) })} />
      ) : (
        <Button label={button} disabled={!online} testID="assign-send" onPress={() => {
          if (!choice) { setProblem(t('company.assign.pickFirst')); return }
          setConfirming(true)
        }} />
      )}
    </>
  )
}
