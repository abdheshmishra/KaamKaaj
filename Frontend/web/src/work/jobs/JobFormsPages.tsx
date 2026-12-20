import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { bookingsApi } from '../../api/bookings'
import { jobStepsApi, providerProblemCategories, workApi, type ProviderJobDetail } from '../../api/work'
import bookingStyles from '../../booking/Booking.module.css'
import { Button } from '../../components/Button'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner, TextArea } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { PhotoPicker } from '../../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../../components/photos'
import { ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatDayTime } from '../../format/dates'
import { jobKey } from '../queryKeys'
import { isConflict, jobErrorText } from './jobErrorText'
import styles from './Jobs.module.css'

/** Loads the job and frames a step page with a back link; shows "not now" when the job has moved on. */
function JobFrame({ title, action, children }: {
  title: string
  /** The allowedActions entry this page needs. */
  action: string
  children: (job: ProviderJobDetail, back: string) => ReactNode
}) {
  const { t, i18n } = useTranslation()
  const { bookingId = '' } = useParams()
  const job = useQuery({ queryKey: [...jobKey(bookingId), i18n.language], queryFn: () => workApi.job(bookingId) })
  const back = `/work/jobs/${bookingId}`
  if (job.isPending) return <LoadingState />
  if (job.isError) return <ErrorState error={job.error} onRetry={() => void job.refetch()} />
  return (
    <>
      <p className={styles.backLink}><Link to={back}>{t('jobs.back')}</Link></p>
      <h1>{title}</h1>
      <p className={styles.muted}>{job.data.service.name} · {job.data.bookingNumber} · {formatDayTime(job.data.slotStartUtc, i18n.language)}</p>
      {job.data.allowedActions.includes(action) ? children(job.data, back) : <Banner tone="info">{t('jobs.notNow')}</Banner>}
    </>
  )
}

/** After a step: refresh the job and the lists, then go back to the job with a message. */
function useBackToJob() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  return async (bookingId: string, note: string, caseNumber?: string) => {
    await queryClient.invalidateQueries({ queryKey: jobKey(bookingId) })
    void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
    void navigate(`/work/jobs/${bookingId}`, { replace: true, state: { note, caseNumber } })
  }
}

/**
 * P-15 hand in the work: photos of the finished work (up to 10) and/or notes. Then the customer checks it and
 * confirms in their app or reads out their completion code (on the job page).
 */
export function SubmitWorkPage() {
  const { t } = useTranslation()
  return (
    <JobFrame title={t('jobs.submit.title')} action="submit-work">
      {(job, back) => <SubmitWorkForm job={job} back={back} />}
    </JobFrame>
  )
}

function SubmitWorkForm({ job, back }: { job: ProviderJobDetail; back: string }) {
  const { t } = useTranslation()
  const online = useOnline()
  const backToJob = useBackToJob()
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [notes, setNotes] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const [confirming, setConfirming] = useState(false)
  const key = useRef(crypto.randomUUID())
  const submit = useMutation({
    mutationFn: () => jobStepsApi.submitWork(job.publicId, { photoUploadIds: photos.map((p) => p.uploadId!), notes: notes.trim() || null }, key.current),
    onSuccess: () => backToJob(job.publicId, 'submitted'),
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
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
    <div className={formStyles.form}>
      <p>{t('jobs.submit.intro', { name: job.customer.firstName ?? t('jobs.customer') })}</p>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <PhotoPicker label={t('jobs.submit.photos')} photos={photos} onChange={setPhotos} purpose="WorkEvidence" max={10} />
      <TextArea label={t('jobs.submit.notes')} helper={t('jobs.submit.notesHelper')} maxLength={500} rows={4} value={notes}
        onChange={(e) => setNotes(e.target.value)} />
      <p className={styles.muted}>{t('jobs.submit.rule')}</p>
      {confirming ? (
        <ConfirmBox message={t('jobs.submit.sure', { name: job.customer.firstName ?? t('jobs.customer') })} confirmLabel={t('jobs.submit.send')}
          busy={submit.isPending} onConfirm={() => submit.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <div className={formStyles.actions}>
          <Button onClick={check} disabled={!online}>{t('jobs.submit.send')}</Button>
          <Link to={back}>{t('common.back')}</Link>
        </div>
      )}
    </div>
  )
}

/**
 * P-20 cancel a job (individual worker or company admin, before work starts). Reasons come from the server's
 * provider list; a cancellation is recorded and reviewed (D-012).
 */
export function CancelJobPage() {
  const { t } = useTranslation()
  return (
    <JobFrame title={t('jobs.cancel.title')} action="cancel">
      {(job, back) => <CancelJobForm job={job} back={back} />}
    </JobFrame>
  )
}

function CancelJobForm({ job, back }: { job: ProviderJobDetail; back: string }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const backToJob = useBackToJob()
  const [code, setCode] = useState('')
  const [note, setNote] = useState('')
  const [problems, setProblems] = useState<{ code?: string; note?: string }>({})
  const [confirming, setConfirming] = useState(false)
  const key = useRef(crypto.randomUUID())
  const preview = useQuery({ queryKey: [...jobKey(job.publicId), 'cancel-preview', i18n.language], queryFn: () => bookingsApi.cancelPreview(job.publicId) })
  const cancel = useMutation({
    mutationFn: () => jobStepsApi.cancel(job.publicId, { reasonCode: code, note: note.trim() || null }, key.current),
    onSuccess: () => backToJob(job.publicId, 'cancelled'),
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
      if (isConflict(error)) void backToJob(job.publicId, 'changed')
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
    <div className={formStyles.form}>
      <Banner tone="warning">{t('jobs.cancel.consequence')}</Banner>
      {cancel.isError && <Banner tone="danger">{jobErrorText(t, cancel.error)}</Banner>}
      <fieldset className={bookingStyles.section} style={{ border: 0, padding: 0 }}>
        <legend className={formStyles.label}>{t('jobs.reasonLabel')}</legend>
        <ul className={bookingStyles.options}>
          {preview.data.reasons.map((r) => (
            <li key={r.code}>
              <label className={bookingStyles.option}>
                <input type="radio" name="reason" checked={code === r.code} onChange={() => setCode(r.code)} />
                <span>{r.label}</span>
              </label>
            </li>
          ))}
        </ul>
        {problems.code && <p role="alert" className={formStyles.error}>{problems.code}</p>}
      </fieldset>
      <TextArea label={reason?.requiresText ? t('jobs.noteRequired') : t('jobs.noteOptional')} maxLength={500} rows={3} value={note}
        error={problems.note} onChange={(e) => setNote(e.target.value)} />
      {confirming ? (
        <ConfirmBox danger message={t('jobs.cancel.sure', { name: job.customer.firstName ?? t('jobs.customer') })} confirmLabel={t('jobs.cancel.button')}
          busy={cancel.isPending} onConfirm={() => cancel.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <div className={formStyles.actions}>
          <Button onClick={check} disabled={!online}>{t('jobs.cancel.button')}</Button>
          <Link to={back}>{t('jobs.cancel.keep')}</Link>
        </div>
      )}
    </div>
  )
}

/** P-20 report a problem after a job (up to 7 days after completion). It opens a support case. */
export function ReportJobProblemPage() {
  const { t } = useTranslation()
  return (
    <JobFrame title={t('jobs.report.title')} action="report-problem">
      {(job, back) => <ReportForm job={job} back={back} />}
    </JobFrame>
  )
}

function ReportForm({ job, back }: { job: ProviderJobDetail; back: string }) {
  const { t } = useTranslation()
  const online = useOnline()
  const backToJob = useBackToJob()
  const [category, setCategory] = useState('')
  const [description, setDescription] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(crypto.randomUUID())
  const report = useMutation({
    mutationFn: () => bookingsApi.reportProblem(job.publicId, {
      categoryCode: category, description: description.trim(), uploadIds: photos.map((p) => p.uploadId!),
    }, key.current),
    onSuccess: (result) => backToJob(job.publicId, 'reported', result.case.caseNumber),
    onError: (error) => {
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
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
    <div className={formStyles.form}>
      <p>{t('jobs.report.intro')}</p>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <fieldset className={bookingStyles.section} style={{ border: 0, padding: 0 }}>
        <legend className={formStyles.label}>{t('report.type')}</legend>
        <ul className={bookingStyles.options}>
          {providerProblemCategories.map((c) => (
            <li key={c}>
              <label className={bookingStyles.option}>
                <input type="radio" name="category" checked={category === c} onChange={() => setCategory(c)} />
                <span>{t(`jobs.problem.${c}`)}</span>
              </label>
            </li>
          ))}
        </ul>
      </fieldset>
      <TextArea label={t('report.whatHappened')} helper={t('report.minLength')} maxLength={1000} rows={4} value={description}
        onChange={(e) => setDescription(e.target.value)} />
      <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="CaseEvidence" />
      <p className={styles.muted}>{t('jobs.report.replyTime')}</p>
      <div className={formStyles.actions}>
        <Button onClick={send} disabled={!online || report.isPending}>{report.isPending ? t('common.sending') : t('report.send')}</Button>
        <Link to={back}>{t('common.back')}</Link>
      </div>
    </div>
  )
}

/** P-13 for a company member: tell the company admin that more work is needed, so they can price it (FR-COM-013). */
export function FlagExtraWorkPage() {
  const { t } = useTranslation()
  return (
    <JobFrame title={t('jobs.flag.title')} action="flag-extra-work">
      {(job, back) => <FlagForm job={job} back={back} />}
    </JobFrame>
  )
}

function FlagForm({ job, back }: { job: ProviderJobDetail; back: string }) {
  const { t } = useTranslation()
  const online = useOnline()
  const backToJob = useBackToJob()
  const [note, setNote] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(crypto.randomUUID())
  const flag = useMutation({
    mutationFn: () => jobStepsApi.flagExtraWork(job.publicId, { note: note.trim(), uploadIds: photos.map((p) => p.uploadId!) }, key.current),
    onSuccess: () => backToJob(job.publicId, 'flagged'),
    onError: (error) => {
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
      setProblem(jobErrorText(t, error))
    },
  })
  const send = () => {
    const missing = note.trim().length < 2 ? t('errors.field.REQUIRED') : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) flag.mutate()
  }
  return (
    <div className={formStyles.form}>
      <p>{t('jobs.flag.intro')}</p>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <TextArea label={t('jobs.flag.note')} maxLength={1000} rows={4} value={note} onChange={(e) => setNote(e.target.value)} />
      <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="BookingPhoto" />
      <div className={formStyles.actions}>
        <Button onClick={send} disabled={!online || flag.isPending}>{flag.isPending ? t('common.sending') : t('jobs.flag.send')}</Button>
        <Link to={back}>{t('common.back')}</Link>
      </div>
    </div>
  )
}
