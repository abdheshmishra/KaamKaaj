import { useMutation } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError, newIdempotencyKey } from '../../../../api/client'
import { jobStepsApi, type ProviderJobDetail } from '../../../../api/work'
import { AppText } from '../../../../components/AppText'
import { Banner } from '../../../../components/Banner'
import { Button } from '../../../../components/Button'
import { ConfirmBox } from '../../../../components/ConfirmBox'
import { PhotoPicker } from '../../../../components/PhotoPicker'
import { TextField } from '../../../../components/TextField'
import { photosReady, type PickedPhoto } from '../../../../lib/photos'
import { useOnline } from '../../../../lib/useOnline'
import { JobFrame } from '../../../../work/JobFrame'
import { useBackToJob } from '../../../../work/useBackToJob'
import { jobErrorText } from '../../../../work/jobErrorText'

/**
 * P-15 hand in the work: photos of the finished work (up to 10, camera or gallery) and/or notes. Then the customer
 * checks it and confirms in their app, or reads out their completion code (on the job screen).
 */
export default function SubmitWork() {
  const { t } = useTranslation()
  return <JobFrame title={t('jobs.submit.title')} action="submit-work">{(job) => <SubmitForm job={job} />}</JobFrame>
}

function SubmitForm({ job }: { job: ProviderJobDetail }) {
  const { t } = useTranslation()
  const online = useOnline()
  const backToJob = useBackToJob()
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [notes, setNotes] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const [confirming, setConfirming] = useState(false)
  const key = useRef(newIdempotencyKey())
  const name = job.customer.firstName ?? t('jobs.customer')
  const submit = useMutation({
    meta: { blocking: 'mobile.busy.updatingJob' },
    mutationFn: () => jobStepsApi.submitWork(job.publicId, { photoUploadIds: photos.map((p) => p.uploadId!), notes: notes.trim() || null }, key.current),
    onSuccess: () => backToJob(job.publicId, { note: 'submitted' }),
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = newIdempotencyKey()
      setProblem(jobErrorText(t, error))
    },
  })
  const check = () => {
    const missing = photos.length === 0 && notes.trim().length < 10 ? t('jobs.submit.needEvidence')
      : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) setConfirming(true)
  }
  return (
    <>
      <AppText>{t('jobs.submit.intro', { name })}</AppText>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <PhotoPicker label={t('jobs.submit.photos')} photos={photos} onChange={setPhotos} purpose="WorkEvidence" max={10} />
      <TextField label={t('jobs.submit.notes')} helper={t('jobs.submit.notesHelper')} multiline maxLength={500} value={notes}
        onChangeText={setNotes} testID="notes" />
      <AppText variant="small" tone="muted">{t('jobs.submit.rule')}</AppText>
      {confirming ? (
        <ConfirmBox message={t('jobs.submit.sure', { name })} confirmLabel={t('jobs.submit.send')} busy={submit.isPending}
          onConfirm={() => submit.mutate()} onCancel={() => setConfirming(false)} />
      ) : <Button label={t('jobs.submit.send')} disabled={!online} onPress={check} testID="send-work" />}
    </>
  )
}
