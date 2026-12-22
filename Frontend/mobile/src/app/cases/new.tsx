import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Redirect, router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi, type BookingDetail, type BookingStatus } from '../../api/bookings'
import { casesApi, type CaseCategory, type RaiseCase } from '../../api/cases'
import { newIdempotencyKey } from '../../api/client'
import { AppText } from '../../components/AppText'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { ChoiceList } from '../../components/Choice'
import { PhotoPicker } from '../../components/PhotoPicker'
import { Screen } from '../../components/Screen'
import { Segments } from '../../components/Segments'
import { SelectField } from '../../components/SelectField'
import { SignedInOnly } from '../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../components/States'
import { TextField } from '../../components/TextField'
import { categoryLabel } from '../../cases/categoryLabel'
import { errorText } from '../../lib/errorText'
import { caseFlashKey, flash } from '../../lib/flash'
import { formatDayTime } from '../../lib/format'
import { photosReady, type PickedPhoto } from '../../lib/photos'
import { useOnline } from '../../lib/useOnline'

/** Before the provider arrives; and only from 30 minutes after the booked time (FR-CAN-004). */
const noShowStatuses: BookingStatus[] = ['Accepted', 'QuotationApproved', 'WorkerEnRoute']
const noShowGraceMs = 30 * 60 * 1000
const noShowAllowed = (b: BookingDetail) => noShowStatuses.includes(b.status) && Date.now() >= Date.parse(b.slotStartUtc) + noShowGraceMs

export default function NewCaseScreen() {
  return <SignedInOnly><NewCase /></SignedInOnly>
}

/**
 * C-23 in complaint and support-contact mode. Opened from a booking (`?booking=`) it is about that booking; a booking
 * whose work can still be disputed goes to the problem report instead. Without a booking the customer picks one or
 * chooses "Something else" (a support contact, open to suspended accounts too).
 */
function NewCase() {
  const { t, i18n } = useTranslation()
  const params = useLocalSearchParams<{ booking?: string }>()
  const [bookingId, setBookingId] = useState(params.booking)
  const [about, setAbout] = useState<'booking' | 'other'>(params.booking ? 'booking' : 'other')
  const categories = useQuery({ queryKey: ['case-categories', i18n.language], queryFn: casesApi.categories })
  const booking = useQuery({
    queryKey: ['booking', bookingId, i18n.language], queryFn: () => bookingsApi.get(bookingId!), enabled: !!bookingId,
  })
  const title = t(about === 'other' ? 'cases.contactTitle' : 'cases.newTitle')

  if (categories.isPending || (bookingId && booking.isPending)) return <Screen back><LoadingState /></Screen>
  if (categories.isError) return <Screen back><ErrorState error={categories.error} onRetry={() => void categories.refetch()} /></Screen>
  if (bookingId && booking.isError) return <Screen back><ErrorState error={booking.error} onRetry={() => void booking.refetch()} /></Screen>
  if (booking.data?.allowedActions.includes('report-problem')) return <Redirect href={`/booking/${booking.data.publicId}/report`} />

  const form = about === 'booking'
    ? booking.data
      ? <CaseForm key={booking.data.publicId} booking={booking.data}
          categories={categories.data.booking.filter((c) => c.code !== 'no-show' || noShowAllowed(booking.data!))} />
      : null
    : <CaseForm key="other" booking={null} categories={categories.data.contactSupport} />

  return (
    <Screen back title={title}>
      {!params.booking && (
        <Segments label={t('cases.aboutLabel')} value={about} onChange={(v) => { setAbout(v); if (v === 'other') setBookingId(undefined) }}
          options={[{ value: 'booking', label: t('cases.aboutBooking') }, { value: 'other', label: t('cases.aboutOther') }]} testID="about" />
      )}
      {about === 'booking' && !booking.data && <BookingPicker onPick={setBookingId} onNone={() => setAbout('other')} />}
      {form}
    </Screen>
  )
}

/** Recent bookings to choose from; picking one opens the form for that booking. */
function BookingPicker({ onPick, onNone }: { onPick: (bookingId: string) => void; onNone: () => void }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const upcoming = useQuery({ queryKey: ['bookings', 'upcoming', lang, 'picker'], queryFn: () => bookingsApi.list('upcoming') })
  const past = useQuery({ queryKey: ['bookings', 'past', lang, 'picker'], queryFn: () => bookingsApi.list('past') })
  if (upcoming.isPending || past.isPending) return <LoadingState />
  if (upcoming.isError || past.isError) {
    return <ErrorState error={upcoming.error ?? past.error} onRetry={() => { void upcoming.refetch(); void past.refetch() }} />
  }
  const all = [...upcoming.data.items, ...past.data.items]
  if (all.length === 0) {
    return (
      <>
        <AppText>{t('cases.noBookings')}</AppText>
        <Button variant="secondary" label={t('cases.aboutOther')} onPress={onNone} />
      </>
    )
  }
  return (
    <SelectField label={t('cases.whichBooking')} placeholder={t('cases.chooseBooking')} value={undefined} onChange={onPick} testID="which-booking"
      options={all.map((b) => ({ value: b.publicId, label: `${b.bookingNumber} · ${b.service.name} · ${formatDayTime(b.slotStartUtc, lang)}` }))} />
  )
}

function CaseForm({ booking, categories }: { booking: BookingDetail | null; categories: CaseCategory[] }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [category, setCategory] = useState('')
  const [description, setDescription] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(newIdempotencyKey())
  const ids = () => photos.map((p) => p.uploadId!)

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
      flash.set(caseFlashKey(raised.publicId), raised.caseNumber)
      router.replace(`/cases/${raised.publicId}`)
    },
    onError: (error) => {
      idempotencyKey.current = newIdempotencyKey()
      setProblem(errorText(t, error))
    },
  })

  function send() {
    const missing = !category ? t('report.chooseType') : description.trim().length < 10 ? t('report.describe')
      : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) raise.mutate()
  }

  return (
    <>
      {booking && (
        <AppText tone="muted">
          {t('cases.bookingLine', { number: booking.bookingNumber, service: booking.service.name, provider: booking.provider.displayName })}
          {' · '}{formatDayTime(booking.slotStartUtc, i18n.language)}
        </AppText>
      )}
      {problem && <Banner tone="danger">{problem}</Banner>}
      <ChoiceList label={t(booking ? 'cases.whatWentWrong' : 'cases.topicLegend')} value={category} onChange={setCategory} testID="category"
        options={categories.map((c) => ({ value: c.code, label: categoryLabel(t, c) }))} />
      <TextField label={t('cases.describe')} helper={t('report.minLength')} maxLength={2000} multiline
        value={description} onChangeText={setDescription} testID="description" />
      <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="CaseEvidence" />
      {booking && <AppText variant="small" tone="muted">{t('cases.keptRecords')}</AppText>}
      {category === 'no-show' && <AppText variant="small" tone="muted">{t('cases.noShowNote')}</AppText>}
      <AppText variant="small" tone="muted">{t('cases.replyTarget')}</AppText>
      <Button label={raise.isPending ? t('common.sending') : t('cases.send')} onPress={send} disabled={!online}
        busy={raise.isPending} testID="send-case" />
    </>
  )
}
