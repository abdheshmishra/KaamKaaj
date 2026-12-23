import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi } from '../../../api/bookings'
import { ApiError, newIdempotencyKey } from '../../../api/client'
import { paymentsApi } from '../../../api/payments'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { BookingCodeCard, BookingPhotos } from '../../../components/BookingParts'
import { Button } from '../../../components/Button'
import { ChoiceList } from '../../../components/Choice'
import { TextField } from '../../../components/TextField'
import { parseAmount } from '../../../payments/amount'
import { ConfirmBox } from '../../../components/ConfirmBox'
import { Screen } from '../../../components/Screen'
import { Section } from '../../../components/Section'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../components/States'
import { errorText } from '../../../lib/errorText'
import { bookingFlashKey, flash } from '../../../lib/flash'
import { formatDayTime, formatMoney } from '../../../lib/format'
import { useOnline } from '../../../lib/useOnline'

export default function CheckWorkScreen() {
  return <SignedInOnly><CheckWork /></SignedInOnly>
}

/**
 * C-18 Check the work: the provider's photos and notes, the total and two ways to confirm — in the app, or by
 * reading the completion code to the provider. Or report a problem instead (completion is never forced, FR-DSP-002).
 * Cash jobs: once the provider recorded the cash, the customer confirms that amount (or what they really paid) with
 * the job (step 9.8). Online jobs go on to payment.
 */
function CheckWork() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)
  const [cashChoice, setCashChoice] = useState<'same' | 'different'>('same')
  const [cashTyped, setCashTyped] = useState('')
  const [cashTouched, setCashTouched] = useState(false)
  const idempotencyKey = useRef(newIdempotencyKey())
  const booking = useQuery({
    queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId),
    refetchInterval: 15_000, // The provider may enter the completion code meanwhile.
  })
  const isCash = booking.data?.paymentMethod === 'Cash'
  const payment = useQuery({
    queryKey: ['payment', bookingId, lang], queryFn: () => paymentsApi.get(bookingId),
    enabled: isCash, refetchInterval: 15_000, // the provider may record the cash meanwhile
  })
  const recorded = payment.data?.items.find((i) => i.purpose === 'BookingPayment' && i.method === 'Cash')?.cashRecordedAmount ?? null
  const cashAmount = recorded === null ? undefined : cashChoice === 'same' ? recorded : parseAmount(cashTyped) ?? undefined
  const confirm = useMutation({
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: () => bookingsApi.confirmCompletion(bookingId, idempotencyKey.current, cashAmount),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['booking-timeline', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void queryClient.invalidateQueries({ queryKey: ['payment', bookingId] })
      flash.set(bookingFlashKey(bookingId), { confirmed: true })
      // To this booking's screen: back to it when it is underneath, else in place of this one (opened from a link or
      // a notification, "back" would land on whatever screen was open before).
      if (isCash) router.dismissTo({ pathname: '/booking/[bookingId]', params: { bookingId } })
      else router.replace({ pathname: '/booking/[bookingId]/pay', params: { bookingId } })
    },
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && error.status === 409) void booking.refetch()
    },
  })

  if (booking.isPending) return <Screen back><LoadingState /></Screen>
  if (booking.isError) return <Screen back><ErrorState error={booking.error} onRetry={() => void booking.refetch()} /></Screen>
  const b = booking.data
  const name = b.provider.displayName
  if (b.status !== 'WorkSubmitted') {
    return (
      <Screen back title={t('check.title')}>
        <Banner tone="info">{t('check.changed')}</Banner>
        <Button variant="link" label={t('cancel.backToBooking')} onPress={() => router.back()} />
      </Screen>
    )
  }
  const evidence = b.photos.filter((p) => p.kind === 'WorkEvidence').map((p) => p.fileId)
  const total = b.priceSummary.currentTotal

  return (
    <Screen back title={t('check.title')}>
      <Section title={t('check.evidence')}>
        {evidence.length === 0 ? <AppText>{t('check.noEvidence', { name })}</AppText> : <BookingPhotos fileIds={evidence} label={t('check.evidence')} />}
        {b.workNotes && (
          <>
            <AppText variant="bodyStrong">{t('check.notes', { name })}</AppText>
            <AppText testID="work-notes">{b.workNotes}</AppText>
          </>
        )}
        {b.workSubmittedAtUtc && <AppText variant="small" tone="muted">{t('check.handedIn', { time: formatDayTime(b.workSubmittedAtUtc, lang) })}</AppText>}
      </Section>
      <Section>
        {total !== null && <AppText variant="bodyStrong">{t('check.total', { money: formatMoney(total, lang) })}</AppText>}
        <AppText>{t('detail.paymentMethod')}: {t(b.paymentMethod === 'Cash' ? 'confirm.cash' : 'confirm.online')}</AppText>
        {!isCash && <AppText variant="small" tone="muted">{t('check.payOnlineNext')}</AppText>}
        {isCash && recorded === null && <AppText variant="small" tone="muted">{t('check.cashNotRecorded', { name })}</AppText>}
        {isCash && recorded !== null && (
          <>
            <ChoiceList label={t('pay.recorded', { name, money: formatMoney(recorded, lang) })} value={cashChoice} testID="cash-choice"
              options={[{ value: 'same', label: t('pay.yesPaid', { money: formatMoney(recorded, lang) }) },
                { value: 'different', label: t('pay.paidDifferent') }]}
              onChange={(value) => setCashChoice(value as 'same' | 'different')} />
            {cashChoice === 'different' && (
              <TextField label={t('pay.youPaid')} keyboardType="decimal-pad" prefix={t('pay.rs')} value={cashTyped} onChangeText={setCashTyped}
                error={cashTouched && cashAmount === undefined ? t('pay.amountInvalid') : undefined} testID="cash-amount" />
            )}
          </>
        )}
      </Section>
      <AppText>{t('check.intro')}</AppText>
      {confirm.isError && <Banner tone="danger">{errorText(t, confirm.error)}</Banner>}
      {confirming
        ? <ConfirmBox message={cashAmount !== undefined
            ? t('check.sureWithCash', { money: formatMoney(cashAmount, lang) })
            : t('check.sure', { money: total !== null ? formatMoney(total, lang) : '' })}
            confirmLabel={t('check.confirm')} busy={confirm.isPending} onConfirm={() => confirm.mutate()} onCancel={() => setConfirming(false)} />
        : <Button label={t('check.confirm')} disabled={!online} testID="confirm-work" onPress={() => {
            setCashTouched(true)
            if (recorded === null || cashAmount !== undefined) setConfirming(true)
          }} />}
      <Section title={t('check.orCode', { name })}>
        <BookingCodeCard bookingId={bookingId} purpose="completion" />
      </Section>
      <Button variant="link" label={t('detail.reportProblem')} testID="report-problem"
        onPress={() => router.replace(`/booking/${bookingId}/report`)} />
    </Screen>
  )
}
