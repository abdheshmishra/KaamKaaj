import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bookingsApi } from '../../../api/bookings'
import { ApiError, newIdempotencyKey } from '../../../api/client'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { ChoiceList } from '../../../components/Choice'
import { ConfirmBox } from '../../../components/ConfirmBox'
import { Screen } from '../../../components/Screen'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../../components/States'
import { TextField } from '../../../components/TextField'
import { errorText } from '../../../lib/errorText'
import { bookingFlashKey, flash } from '../../../lib/flash'
import { formatMoney, formatTime } from '../../../lib/format'
import { useOnline } from '../../../lib/useOnline'

export default function CancelScreen() {
  return <SignedInOnly><Cancel /></SignedInOnly>
}

/**
 * C-22 Cancel booking: the server's preview says whether a visit fee applies (D-012) and which reasons to offer.
 * The fee seen here is sent back, so a fee that changed meanwhile is refused and shown again.
 */
function Cancel() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [reason, setReason] = useState('')
  const [note, setNote] = useState('')
  const [confirming, setConfirming] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(newIdempotencyKey())
  const booking = useQuery({ queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId) })
  const preview = useQuery({ queryKey: ['cancel-preview', bookingId, lang], queryFn: () => bookingsApi.cancelPreview(bookingId) })

  const cancel = useMutation({
    meta: { blocking: 'mobile.busy.cancelling' },
    mutationFn: () => bookingsApi.cancel(bookingId, { reasonCode: reason, note: note.trim() || undefined, expectedFee: preview.data!.fee },
      idempotencyKey.current),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['booking-timeline', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      flash.set(bookingFlashKey(bookingId), { cancelled: true })
      router.back()
    },
    onError: (error) => {
      setConfirming(false)
      idempotencyKey.current = newIdempotencyKey()
      if (error instanceof ApiError && error.status === 409) {
        void preview.refetch()
        void booking.refetch()
        setProblem(t('cancel.changed'))
      } else setProblem(errorText(t, error))
    },
  })

  if (booking.isPending || preview.isPending) return <Screen back><LoadingState /></Screen>
  if (booking.isError) return <Screen back><ErrorState error={booking.error} onRetry={() => void booking.refetch()} /></Screen>
  if (preview.isError) return <Screen back><ErrorState error={preview.error} onRetry={() => void preview.refetch()} /></Screen>
  const b = booking.data
  const p = preview.data
  const name = b.provider.displayName
  const chosen = p.reasons.find((r) => r.code === reason)

  if (!p.cancellable) {
    return (
      <Screen back title={t('cancel.title')}>
        <EmptyState message={t('cancel.notNow')} action={{ label: t('cancel.backToBooking'), onPress: () => router.back() }} />
      </Screen>
    )
  }

  function ask() {
    if (!reason) return setProblem(t('cancel.chooseReason'))
    if (chosen?.requiresText && !note.trim()) return setProblem(t('cancel.explain'))
    setProblem(null)
    setConfirming(true)
  }

  return (
    <Screen back title={t('cancel.title')}
      footer={confirming
        ? <ConfirmBox danger message={p.feeApplies ? t('cancel.sureFee', { money: formatMoney(p.fee, lang) }) : t('cancel.sureFree')}
            confirmLabel={t('cancel.confirm')} busy={cancel.isPending} onConfirm={() => cancel.mutate()} onCancel={() => setConfirming(false)} />
        : <>
            <Button variant="danger" label={t('cancel.confirm')} onPress={ask} disabled={!online} testID="cancel-confirm" />
            <Button variant="link" label={t('cancel.keep')} onPress={() => router.back()} />
          </>}>
      <AppText>{b.service.name} · {name}</AppText>
      {p.feeApplies
        ? <Banner tone="warning">{p.feeReasonText ?? t('cancel.fee', { money: formatMoney(p.fee, lang), name,
            time: p.travelStartedAtUtc ? formatTime(p.travelStartedAtUtc, lang) : '' })}</Banner>
        : <Banner tone="success">{t(p.travelStartedAtUtc ? 'cancel.freeAfterTravel' : 'cancel.free', { name })}</Banner>}
      {problem && <Banner tone="danger">{problem}</Banner>}
      <ChoiceList label={t('cancel.reason')} value={reason} onChange={setReason} testID="reason"
        options={p.reasons.map((r) => ({ value: r.code, label: r.label }))} />
      <TextField label={chosen?.requiresText ? t('cancel.noteRequired') : t('cancel.note')} maxLength={500} multiline
        value={note} onChangeText={setNote} testID="note" />
    </Screen>
  )
}
