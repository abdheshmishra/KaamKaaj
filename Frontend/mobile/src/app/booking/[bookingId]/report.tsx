import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi, problemCategories } from '../../../api/bookings'
import { newIdempotencyKey } from '../../../api/client'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { ChoiceList } from '../../../components/Choice'
import { PhotoPicker } from '../../../components/PhotoPicker'
import { Screen } from '../../../components/Screen'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../components/States'
import { TextField } from '../../../components/TextField'
import { errorText } from '../../../lib/errorText'
import { bookingFlashKey, flash } from '../../../lib/flash'
import { photosReady, type PickedPhoto } from '../../../lib/photos'
import { useOnline } from '../../../lib/useOnline'

export default function ReportScreen() {
  return <SignedInOnly><Report /></SignedInOnly>
}

/**
 * Report a problem on a booking (dispute mode of C-23): after the work is handed in, or up to 7 days after
 * completion. It opens a case for support and stops the booking from completing (FR-DSP-002).
 */
function Report() {
  const { t, i18n } = useTranslation()
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [category, setCategory] = useState('')
  const [description, setDescription] = useState('')
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(newIdempotencyKey())
  const booking = useQuery({ queryKey: ['booking', bookingId, i18n.language], queryFn: () => bookingsApi.get(bookingId) })

  const report = useMutation({
    mutationFn: () => bookingsApi.reportProblem(bookingId, {
      categoryCode: category, description: description.trim(), uploadIds: photos.map((p) => p.uploadId!),
    }, idempotencyKey.current),
    onSuccess: async (result) => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['booking-timeline', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      flash.set(bookingFlashKey(bookingId), { reported: result.case.caseNumber })
      router.back()
    },
    onError: (error) => {
      idempotencyKey.current = newIdempotencyKey()
      setProblem(errorText(t, error))
    },
  })

  if (booking.isPending) return <Screen back><LoadingState /></Screen>
  if (booking.isError) return <Screen back><ErrorState error={booking.error} onRetry={() => void booking.refetch()} /></Screen>
  if (!booking.data.allowedActions.includes('report-problem')) {
    return (
      <Screen back title={t('report.title')}>
        <Banner tone="info">{t('report.notNow')}</Banner>
        <Button variant="link" label={t('cancel.backToBooking')} onPress={() => router.back()} />
      </Screen>
    )
  }

  function send() {
    const missing = !category ? t('report.chooseType') : description.trim().length < 10 ? t('report.describe')
      : !photosReady(photos) ? t('photos.waitForUploads') : null
    setProblem(missing)
    if (!missing) report.mutate()
  }

  return (
    <Screen back title={t('report.title')}
      footer={<Button label={report.isPending ? t('common.sending') : t('report.send')} onPress={send}
        disabled={!online} busy={report.isPending} testID="send-report" />}>
      <AppText>{t('report.intro', { name: booking.data.provider.displayName })}</AppText>
      {problem && <Banner tone="danger">{problem}</Banner>}
      <ChoiceList label={t('report.type')} value={category} onChange={setCategory} testID="category"
        options={problemCategories.map((code) => ({ value: code, label: t(`report.category.${code}`) }))} />
      <TextField label={t('report.whatHappened')} helper={t('report.minLength')} maxLength={2000} multiline
        value={description} onChangeText={setDescription} testID="description" />
      <PhotoPicker label={t('photos.label')} photos={photos} onChange={setPhotos} purpose="CaseEvidence" />
    </Screen>
  )
}
