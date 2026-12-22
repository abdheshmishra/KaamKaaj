import { useMutation, useQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi } from '../../../../api/bookings'
import { ApiError, newIdempotencyKey } from '../../../../api/client'
import { jobStepsApi, type ProviderJobDetail } from '../../../../api/work'
import { AppText } from '../../../../components/AppText'
import { Banner } from '../../../../components/Banner'
import { Button } from '../../../../components/Button'
import { ChoiceList } from '../../../../components/Choice'
import { ConfirmBox } from '../../../../components/ConfirmBox'
import { ErrorState, LoadingState } from '../../../../components/States'
import { TextField } from '../../../../components/TextField'
import { useOnline } from '../../../../lib/useOnline'
import { JobFrame } from '../../../../work/JobFrame'
import { useBackToJob } from '../../../../work/useBackToJob'
import { isConflict, jobErrorText } from '../../../../work/jobErrorText'
import { jobKey } from '../../../../work/queryKeys'

/** P-21 the provider cancels an accepted job: a reason from the server's list; it counts against them (FR-BKS-009). */
export default function CancelJob() {
  const { t } = useTranslation()
  return <JobFrame title={t('jobs.cancel.title')} action="cancel">{(job) => <CancelForm job={job} />}</JobFrame>
}

function CancelForm({ job }: { job: ProviderJobDetail }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const backToJob = useBackToJob()
  const [code, setCode] = useState('')
  const [note, setNote] = useState('')
  const [problems, setProblems] = useState<{ code?: string; note?: string }>({})
  const [confirming, setConfirming] = useState(false)
  const key = useRef(newIdempotencyKey())
  const preview = useQuery({ queryKey: [...jobKey(job.publicId), 'cancel-preview', i18n.language], queryFn: () => bookingsApi.cancelPreview(job.publicId) })
  const cancel = useMutation({
    meta: { blocking: 'mobile.busy.cancelling' },
    mutationFn: () => jobStepsApi.cancel(job.publicId, { reasonCode: code, note: note.trim() || null }, key.current),
    onSuccess: () => backToJob(job.publicId, { note: 'cancelled' }),
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = newIdempotencyKey()
      if (isConflict(error)) void backToJob(job.publicId, { note: 'changed' })
    },
  })
  if (preview.isPending) return <LoadingState />
  if (preview.isError) return <ErrorState error={preview.error} onRetry={() => void preview.refetch()} />
  const reason = preview.data.reasons.find((r) => r.code === code)
  const check = () => {
    const required = t('errors.field.REQUIRED')
    const found = { ...(code ? {} : { code: required }), ...(reason?.requiresText && !note.trim() ? { note: required } : {}) }
    setProblems(found)
    if (!found.code && !found.note) setConfirming(true)
  }
  return (
    <>
      <Banner tone="warning">{t('jobs.cancel.consequence')}</Banner>
      {cancel.isError && <Banner tone="danger">{jobErrorText(t, cancel.error)}</Banner>}
      <ChoiceList label={t('jobs.reasonLabel')} value={code} onChange={setCode} testID="reason"
        options={preview.data.reasons.map((r) => ({ value: r.code, label: r.label }))} />
      {problems.code && <AppText variant="small" tone="danger" accessibilityRole="alert">{problems.code}</AppText>}
      <TextField label={reason?.requiresText ? t('jobs.noteRequired') : t('jobs.noteOptional')} multiline maxLength={500} value={note}
        error={problems.note} onChangeText={setNote} testID="note" />
      {confirming ? (
        <ConfirmBox danger message={t('jobs.cancel.sure', { name: job.customer.firstName ?? t('jobs.customer') })} confirmLabel={t('jobs.cancel.button')}
          busy={cancel.isPending} onConfirm={() => cancel.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <>
          <Button variant="danger" label={t('jobs.cancel.button')} disabled={!online} onPress={check} testID="cancel-send" />
          <Button variant="secondary" label={t('jobs.cancel.keep')} onPress={() => router.back()} />
        </>
      )}
    </>
  )
}
