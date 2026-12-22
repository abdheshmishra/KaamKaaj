import { useMutation } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError, newIdempotencyKey } from '../../../../api/client'
import { jobStepsApi, type ProviderJobDetail } from '../../../../api/work'
import { AppText } from '../../../../components/AppText'
import { Banner } from '../../../../components/Banner'
import { Button } from '../../../../components/Button'
import { PhotoPicker } from '../../../../components/PhotoPicker'
import { TextField } from '../../../../components/TextField'
import { photosReady, type PickedPhoto } from '../../../../lib/photos'
import { useOnline } from '../../../../lib/useOnline'
import { JobFrame } from '../../../../work/JobFrame'
import { useBackToJob } from '../../../../work/useBackToJob'
import { jobErrorText } from '../../../../work/jobErrorText'

/** P-13 for a company member: tell the company admin that more work is needed, so they can price it (FR-COM-013). */
export default function FlagExtraWork() {
  const { t } = useTranslation()
  return <JobFrame title={t('jobs.flag.title')} action="flag-extra-work">{(job) => <FlagForm job={job} />}</JobFrame>
}

function FlagForm({ job }: { job: ProviderJobDetail }) {
  const { t } = useTranslation()
  const online = useOnline()
  const backToJob = useBackToJob()
  const [note, setNote] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(newIdempotencyKey())
  const flag = useMutation({
    mutationFn: () => jobStepsApi.flagExtraWork(job.publicId, { note: note.trim(), uploadIds: photos.map((p) => p.uploadId!) }, key.current),
    onSuccess: () => backToJob(job.publicId, { note: 'flagged' }),
    onError: (error) => {
      if (error instanceof ApiError && !error.isNetwork) key.current = newIdempotencyKey()
      setProblem(jobErrorText(t, error))
    },
  })
  const send = () => {
    const missing = note.trim().length < 2 ? t('errors.field.REQUIRED') : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) flag.mutate()
  }
  return (
    <>
      <AppText>{t('jobs.flag.intro')}</AppText>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <TextField label={t('jobs.flag.note')} multiline maxLength={1000} value={note} onChangeText={setNote} testID="flag-note" />
      <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="BookingPhoto" />
      <Button label={t('jobs.flag.send')} busy={flag.isPending} disabled={!online} onPress={send} testID="flag-send" />
    </>
  )
}
