import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { bookingsApi, problemCategories } from '../api/bookings'
import { Button } from '../components/Button'
import { Banner, TextArea } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { PhotoPicker } from '../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../components/photos'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import styles from './Booking.module.css'

/**
 * Report a problem on a booking (dispute mode of C-23): after the work is submitted, or up to 7 days after
 * completion. It opens a case for support and stops the booking from completing (FR-DSP-002). The full
 * complaints area (my cases, messages) is step 5.7.
 */
export function ReportProblemPage() {
  const { t, i18n } = useTranslation()
  const { bookingId = '' } = useParams()
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [category, setCategory] = useState('')
  const [description, setDescription] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(crypto.randomUUID())
  const booking = useQuery({ queryKey: ['booking', bookingId, i18n.language], queryFn: () => bookingsApi.get(bookingId) })

  const report = useMutation({
    mutationFn: () => bookingsApi.reportProblem(bookingId, {
      categoryCode: category, description: description.trim(), uploadIds: photos.map((p) => p.uploadId!),
    }, idempotencyKey.current),
    onSuccess: async (result) => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void navigate(`/bookings/${bookingId}`, { replace: true, state: { reported: result.case.caseNumber } })
    },
    onError: (error) => {
      idempotencyKey.current = crypto.randomUUID()
      setProblem(errorText(t, error))
    },
  })

  if (booking.isPending) return <LoadingState />
  if (booking.isError) return <ErrorState error={booking.error} />
  if (!booking.data.allowedActions.includes('report-problem')) {
    return (
      <>
        <h1>{t('report.title')}</h1>
        <Banner tone="info">{t('report.notNow')}</Banner>
        <Link to={`/bookings/${bookingId}`}>{t('cancel.backToBooking')}</Link>
      </>
    )
  }

  function send() {
    const missing = !category ? t('report.chooseType') : description.trim().length < 10 ? t('report.describe')
      : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) report.mutate()
  }

  return (
    <>
      <h1>{t('report.title')}</h1>
      <p>{t('report.intro', { name: booking.data.provider.displayName })}</p>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <fieldset className={styles.section} style={{ border: 0, padding: 0 }}>
        <legend className={formStyles.label}>{t('report.type')}</legend>
        <ul className={styles.options}>
          {problemCategories.map((code) => (
            <li key={code}>
              <label className={styles.option}>
                <input type="radio" name="category" checked={category === code} onChange={() => setCategory(code)} />
                <span>{t(`report.category.${code}`)}</span>
              </label>
            </li>
          ))}
        </ul>
      </fieldset>
      <div className={formStyles.form}>
        <TextArea label={t('report.whatHappened')} helper={t('report.minLength')} maxLength={2000} value={description}
          onChange={(e) => setDescription(e.target.value)} />
        <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="CaseEvidence" />
        <div className={formStyles.actions}>
          <Button onClick={send} disabled={!online || report.isPending}>{report.isPending ? t('common.sending') : t('report.send')}</Button>
          <Link to={`/bookings/${bookingId}`}>{t('common.back')}</Link>
        </div>
      </div>
    </>
  )
}
