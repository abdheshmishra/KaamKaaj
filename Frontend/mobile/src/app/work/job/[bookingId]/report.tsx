import { useMutation } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi } from '../../../../api/bookings'
import { ApiError, newIdempotencyKey } from '../../../../api/client'
import { providerProblemCategories, type ProviderJobDetail } from '../../../../api/work'
import { AppText } from '../../../../components/AppText'
import { Banner } from '../../../../components/Banner'
import { Button } from '../../../../components/Button'
import { ChoiceList } from '../../../../components/Choice'
import { PhotoPicker } from '../../../../components/PhotoPicker'
import { TextField } from '../../../../components/TextField'
import { photosReady, type PickedPhoto } from '../../../../lib/photos'
import { useOnline } from '../../../../lib/useOnline'
import { JobFrame } from '../../../../work/JobFrame'
import { useBackToJob } from '../../../../work/useBackToJob'
import { jobErrorText } from '../../../../work/jobErrorText'

/** P-20 report a problem after a job (up to 7 days after completion). It opens a support case. */
export default function ReportJobProblem() {
  const { t } = useTranslation()
  return <JobFrame title={t('jobs.report.title')} action="report-problem">{(job) => <ReportForm job={job} />}</JobFrame>
}

function ReportForm({ job }: { job: ProviderJobDetail }) {
  const { t } = useTranslation()
  const online = useOnline()
  const backToJob = useBackToJob()
  const [category, setCategory] = useState('')
  const [description, setDescription] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(newIdempotencyKey())
  const report = useMutation({
    mutationFn: () => bookingsApi.reportProblem(job.publicId, {
      categoryCode: category, description: description.trim(), uploadIds: photos.map((p) => p.uploadId!),
    }, key.current),
    onSuccess: (result) => backToJob(job.publicId, { note: 'reported', caseNumber: result.case.caseNumber }),
    onError: (error) => {
      if (error instanceof ApiError && !error.isNetwork) key.current = newIdempotencyKey()
      setProblem(jobErrorText(t, error))
    },
  })
  const send = () => {
    const missing = !category ? t('report.chooseType') : description.trim().length < 10 ? t('report.describe')
      : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) report.mutate()
  }
  return (
    <>
      <AppText>{t('jobs.report.intro')}</AppText>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <ChoiceList label={t('report.type')} value={category} onChange={setCategory} testID="category"
        options={providerProblemCategories.map((c) => ({ value: c, label: t(`jobs.problem.${c}`) }))} />
      <TextField label={t('report.whatHappened')} helper={t('report.minLength')} multiline maxLength={1000} value={description}
        onChangeText={setDescription} testID="description" />
      <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="CaseEvidence" />
      <AppText variant="small" tone="muted">{t('jobs.report.replyTime')}</AppText>
      <Button label={t('report.send')} busy={report.isPending} disabled={!online} onPress={send} testID="report-send" />
    </>
  )
}
