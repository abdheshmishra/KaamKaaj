import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { bookingsApi, type BookingDetail, type BookingStatus } from '../api/bookings'
import { casesApi, type CaseCategory, type RaiseCase } from '../api/cases'
import { Button } from '../components/Button'
import { Banner, SelectField, TextArea } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { PhotoPicker } from '../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../components/photos'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import styles from '../booking/Booking.module.css'
import { categoryLabel } from './categoryLabel'
import caseStyles from './Cases.module.css'

/** Before the provider arrives; and only from 30 minutes after the booked time (FR-CAN-004). */
const noShowStatuses: BookingStatus[] = ['Accepted', 'QuotationApproved', 'WorkerEnRoute']
const noShowGraceMs = 30 * 60 * 1000

function noShowAllowed(booking: BookingDetail): boolean {
  return noShowStatuses.includes(booking.status) && Date.now() >= Date.parse(booking.slotStartUtc) + noShowGraceMs
}

/**
 * C-23 in complaint and support-contact mode. Opened from a booking (`?booking=`) it is about that booking; a booking
 * whose work can still be disputed goes to the problem report instead, which pauses payment. Without a booking the
 * customer picks one or chooses "Something else" (a support contact, open to suspended accounts too).
 */
export function NewCasePage() {
  const { t, i18n } = useTranslation()
  const [params, setParams] = useSearchParams()
  const bookingId = params.get('booking')
  const [about, setAbout] = useState<'booking' | 'other'>(bookingId ? 'booking' : 'other')
  const categories = useQuery({ queryKey: ['case-categories', i18n.language], queryFn: casesApi.categories })
  const booking = useQuery({
    queryKey: ['booking', bookingId, i18n.language], queryFn: () => bookingsApi.get(bookingId!), enabled: !!bookingId,
  })

  if (categories.isPending || (bookingId && booking.isPending)) return <LoadingState />
  if (categories.isError) return <ErrorState error={categories.error} onRetry={() => void categories.refetch()} />
  if (bookingId && booking.isError) return <ErrorState error={booking.error} />
  if (booking.data?.allowedActions.includes('report-problem')) {
    return <Navigate to={`/bookings/${booking.data.publicId}/report`} replace />
  }

  return (
    <>
      <h1>{t(about === 'other' ? 'cases.contactTitle' : 'cases.newTitle')}</h1>
      {!bookingId && (
        <div className={caseStyles.segments} role="group" aria-label={t('cases.aboutLabel')}>
          <Button variant="secondary" aria-pressed={about === 'booking'} onClick={() => setAbout('booking')}>{t('cases.aboutBooking')}</Button>
          <Button variant="secondary" aria-pressed={about === 'other'} onClick={() => setAbout('other')}>{t('cases.aboutOther')}</Button>
        </div>
      )}
      {about === 'booking' && !booking.data && (
        <BookingPicker onPick={(id) => setParams({ booking: id }, { replace: true })} onNone={() => setAbout('other')} />
      )}
      {about === 'booking' && booking.data && (
        <CaseForm key={booking.data.publicId} booking={booking.data}
          categories={categories.data.booking.filter((c) => c.code !== 'no-show' || noShowAllowed(booking.data))} />
      )}
      {about === 'other' && <CaseForm key="other" booking={null} categories={categories.data.contactSupport} />}
    </>
  )
}

/** Recent bookings to choose from; picking one opens the form for that booking. */
function BookingPicker({ onPick, onNone }: { onPick: (bookingId: string) => void; onNone: () => void }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const upcoming = useQuery({ queryKey: ['bookings', 'upcoming', lang, 'picker'], queryFn: () => bookingsApi.list('upcoming') })
  const past = useQuery({ queryKey: ['bookings', 'past', lang, 'picker'], queryFn: () => bookingsApi.list('past') })
  if (upcoming.isPending || past.isPending) return <LoadingState />
  if (upcoming.isError || past.isError) return <ErrorState error={upcoming.error ?? past.error} />
  const all = [...upcoming.data.items, ...past.data.items]
  if (all.length === 0) {
    return (
      <>
        <p>{t('cases.noBookings')}</p>
        <Button variant="secondary" onClick={onNone}>{t('cases.aboutOther')}</Button>
      </>
    )
  }
  return (
    <div className={formStyles.form}>
      <SelectField label={t('cases.whichBooking')} defaultValue="" onChange={(e) => e.target.value && onPick(e.target.value)}>
        <option value="" disabled>{t('cases.chooseBooking')}</option>
        {all.map((b) => (
          <option key={b.publicId} value={b.publicId}>
            {`${b.bookingNumber} · ${b.service.name} · ${formatDayTime(b.slotStartUtc, lang)}`}
          </option>
        ))}
      </SelectField>
    </div>
  )
}

function CaseForm({ booking, categories }: { booking: BookingDetail | null; categories: CaseCategory[] }) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [category, setCategory] = useState('')
  const [description, setDescription] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(crypto.randomUUID())

  const raise = useMutation({
    mutationFn: () => {
      const input: RaiseCase = booking
        ? category === 'no-show'
          ? { type: 'NoShow', bookingId: booking.publicId, description: description.trim(), uploadIds: ids() }
          : { type: 'Complaint', bookingId: booking.publicId, categoryCode: category, description: description.trim(), uploadIds: ids() }
        : { type: 'ContactSupport', categoryCode: category, description: description.trim(), uploadIds: ids() }
      return casesApi.raise(input, idempotencyKey.current)
    },
    onSuccess: (raised) => {
      void queryClient.invalidateQueries({ queryKey: ['cases'] })
      void navigate(`/cases/${raised.publicId}`, { replace: true, state: { raised: raised.caseNumber } })
    },
    onError: (error) => {
      idempotencyKey.current = crypto.randomUUID()
      setProblem(errorText(t, error))
    },
  })

  function ids() {
    return photos.map((p) => p.uploadId!)
  }

  function send() {
    const missing = !category ? t('report.chooseType') : description.trim().length < 10 ? t('report.describe')
      : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) raise.mutate()
  }

  return (
    <>
      {booking && (
        <p className={caseStyles.muted}>
          {t('cases.bookingLine', { number: booking.bookingNumber, service: booking.service.name, provider: booking.provider.displayName })}
          {' · '}{formatDayTime(booking.slotStartUtc, i18n.language)}
        </p>
      )}
      {problem && <Banner tone="danger">{problem}</Banner>}
      <fieldset className={styles.section} style={{ border: 0, padding: 0 }}>
        <legend className={formStyles.label}>{t(booking ? 'cases.whatWentWrong' : 'cases.topicLegend')}</legend>
        <ul className={styles.options}>
          {categories.map((c) => (
            <li key={c.code}>
              <label className={styles.option}>
                <input type="radio" name="category" checked={category === c.code} onChange={() => setCategory(c.code)} />
                <span>{categoryLabel(t, c)}</span>
              </label>
            </li>
          ))}
        </ul>
      </fieldset>
      <div className={formStyles.form}>
        <TextArea label={t('cases.describe')} helper={t('report.minLength')} maxLength={2000} value={description}
          onChange={(e) => setDescription(e.target.value)} />
        <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="CaseEvidence" />
        {booking && <p className={formStyles.helper}>{t('cases.keptRecords')}</p>}
        {category === 'no-show' && <p className={formStyles.helper}>{t('cases.noShowNote')}</p>}
        <p className={formStyles.helper}>{t('cases.replyTarget')}</p>
        <div className={formStyles.actions}>
          <Button onClick={send} disabled={!online || raise.isPending}>{raise.isPending ? t('common.sending') : t('cases.send')}</Button>
          <Link to={booking ? `/bookings/${booking.publicId}` : '/account/cases'}>{t('common.back')}</Link>
        </div>
      </div>
    </>
  )
}
