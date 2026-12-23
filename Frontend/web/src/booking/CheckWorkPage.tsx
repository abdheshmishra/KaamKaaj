import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { bookingsApi } from '../api/bookings'
import { paymentsApi } from '../api/payments'
import { parseAmount } from '../payments/amount'
import { ApiError } from '../api/client'
import { Button } from '../components/Button'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, ChoiceGroup, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import { formatMoney } from '../format/format'
import { BookingCodeCard, BookingPhotos } from './BookingParts'
import styles from './BookingDetail.module.css'

/**
 * C-18 Check the work: the provider's photos, the total and two ways to confirm — in the app, or by reading the
 * completion code to the provider. Or report a problem instead (completion is never forced, FR-DSP-002).
 * Cash jobs: once the provider recorded the cash, the customer confirms that amount (or the amount they really paid)
 * together with the job (step 9.8). Online jobs go on to payment.
 */
export function CheckWorkPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)
  const [cashChoice, setCashChoice] = useState<'same' | 'different'>('same')
  const [cashTyped, setCashTyped] = useState('')
  const [cashTouched, setCashTouched] = useState(false)
  const idempotencyKey = useRef(crypto.randomUUID())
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
    mutationFn: () => bookingsApi.confirmCompletion(bookingId, idempotencyKey.current, cashAmount),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void queryClient.invalidateQueries({ queryKey: ['payment', bookingId] })
      void navigate(isCash ? `/bookings/${bookingId}` : `/bookings/${bookingId}/pay`,
        { replace: true, state: { confirmed: true } })
    },
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && error.status === 409) void booking.refetch()
    },
  })

  if (booking.isPending) return <LoadingState />
  if (booking.isError) return <ErrorState error={booking.error} onRetry={() => void booking.refetch()} />
  const b = booking.data
  const name = b.provider.displayName
  if (b.status !== 'WorkSubmitted') {
    return (
      <>
        <h1>{t('check.title')}</h1>
        <Banner tone="info">{t('check.changed')}</Banner>
        <Link to={`/bookings/${bookingId}`}>{t('cancel.backToBooking')}</Link>
      </>
    )
  }
  const evidence = b.photos.filter((p) => p.kind === 'WorkEvidence').map((p) => p.fileId)
  const total = b.priceSummary.currentTotal

  return (
    <>
      <h1>{t('check.title')}</h1>
      <section className={styles.card} aria-labelledby="evidence-title">
        <h2 id="evidence-title">{t('check.evidence')}</h2>
        {evidence.length === 0 ? <p>{t('check.noEvidence', { name })}</p> : <BookingPhotos fileIds={evidence} label={t('check.evidence')} />}
        {b.workNotes && (
          <>
            <h3>{t('check.notes', { name })}</h3>
            <p className={styles.notes}>{b.workNotes}</p>
          </>
        )}
        {b.workSubmittedAtUtc && <p className={formStyles.helper}>{t('check.handedIn', { time: formatDayTime(b.workSubmittedAtUtc, lang) })}</p>}
      </section>
      <section className={styles.card}>
        {total !== null && <p><strong>{t('check.total', { money: formatMoney(total, lang) })}</strong></p>}
        <p>{t('detail.paymentMethod')}: {t(b.paymentMethod === 'Cash' ? 'confirm.cash' : 'confirm.online')}</p>
        {!isCash && <p className={formStyles.helper}>{t('check.payOnlineNext')}</p>}
        {isCash && recorded === null && <p className={formStyles.helper}>{t('check.cashNotRecorded', { name })}</p>}
        {isCash && recorded !== null && (
          <>
            <ChoiceGroup legend={t('pay.recorded', { name, money: formatMoney(recorded, lang) })} name="cash" value={cashChoice}
              options={[{ value: 'same', label: t('pay.yesPaid', { money: formatMoney(recorded, lang) }) },
                { value: 'different', label: t('pay.paidDifferent') }]}
              onChange={(value) => setCashChoice(value as 'same' | 'different')} />
            {cashChoice === 'different' && (
              <TextField label={t('pay.youPaid')} inputMode="decimal" prefix={t('pay.rs')} value={cashTyped}
                onChange={(e) => setCashTyped(e.target.value)}
                error={cashTouched && cashAmount === undefined ? t('pay.amountInvalid') : undefined} />
            )}
          </>
        )}
      </section>
      <p>{t('check.intro')}</p>
      {confirm.isError && <Banner tone="danger">{errorText(t, confirm.error)}</Banner>}

      {confirming ? (
        <ConfirmBox message={cashAmount !== undefined
          ? t('check.sureWithCash', { money: formatMoney(cashAmount, lang) })
          : t('check.sure', { money: total !== null ? formatMoney(total, lang) : '' })}
          confirmLabel={t('check.confirm')} busy={confirm.isPending} onConfirm={() => confirm.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <Button onClick={() => {
          setCashTouched(true)
          if (recorded === null || cashAmount !== undefined) setConfirming(true)
        }} disabled={!online}>{t('check.confirm')}</Button>
      )}

      <section className={styles.card} style={{ marginTop: 'var(--space-6)' }} aria-labelledby="code-title">
        <h2 id="code-title">{t('check.orCode', { name })}</h2>
        <BookingCodeCard bookingId={bookingId} purpose="completion" />
      </section>

      <Link className={formStyles.error} to={`/bookings/${bookingId}/report`}>{t('detail.reportProblem')}</Link>
    </>
  )
}
