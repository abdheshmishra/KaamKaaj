import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { bookingsApi } from '../api/bookings'
import { ApiError } from '../api/client'
import { Button } from '../components/Button'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, TextArea } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatTime, formatMoney } from '../format/format'
import styles from './Booking.module.css'

/**
 * C-22 Cancel booking: the server's preview says whether a visit fee applies (D-012) and which reasons to offer.
 * The fee seen here is sent back, so a fee that changed meanwhile is refused and shown again.
 */
export function CancelPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [reason, setReason] = useState('')
  const [note, setNote] = useState('')
  const [confirming, setConfirming] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)
  const idempotencyKey = useRef(crypto.randomUUID())
  const booking = useQuery({ queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId) })
  const preview = useQuery({ queryKey: ['cancel-preview', bookingId, lang], queryFn: () => bookingsApi.cancelPreview(bookingId) })

  const cancel = useMutation({
    mutationFn: () => bookingsApi.cancel(bookingId, { reasonCode: reason, note: note.trim() || undefined, expectedFee: preview.data!.fee },
      idempotencyKey.current),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void navigate(`/bookings/${bookingId}`, { replace: true, state: { cancelled: true } })
    },
    onError: (error) => {
      setConfirming(false)
      idempotencyKey.current = crypto.randomUUID()
      if (error instanceof ApiError && error.status === 409) {
        void preview.refetch()
        void booking.refetch()
        setProblem(t('cancel.changed'))
      } else setProblem(errorText(t, error))
    },
  })

  if (booking.isPending || preview.isPending) return <LoadingState />
  if (booking.isError) return <ErrorState error={booking.error} />
  if (preview.isError) return <ErrorState error={preview.error} onRetry={() => void preview.refetch()} />
  const b = booking.data
  const p = preview.data
  const name = b.provider.displayName
  const chosen = p.reasons.find((r) => r.code === reason)

  if (!p.cancellable) {
    return <EmptyState message={t('cancel.notNow')}
      action={<Link to={`/bookings/${bookingId}`}>{t('cancel.backToBooking')}</Link>} />
  }

  function ask() {
    if (!reason) return setProblem(t('cancel.chooseReason'))
    if (chosen?.requiresText && !note.trim()) return setProblem(t('cancel.explain'))
    setProblem(null)
    setConfirming(true)
  }

  return (
    <>
      <h1>{t('cancel.title')}</h1>
      <p>{b.service.name} · {name}</p>
      {p.feeApplies
        ? <Banner tone="warning">{p.feeReasonText ?? t('cancel.fee', { money: formatMoney(p.fee, lang), name,
            time: p.travelStartedAtUtc ? formatTime(p.travelStartedAtUtc, lang) : '' })}</Banner>
        : <Banner tone="success">{t(p.travelStartedAtUtc ? 'cancel.freeAfterTravel' : 'cancel.free', { name })}</Banner>}
      {problem && <Banner tone="danger">{problem}</Banner>}

      <fieldset className={styles.section} style={{ border: 0, padding: 0, marginTop: 'var(--space-4)' }}>
        <legend className={formStyles.label}>{t('cancel.reason')}</legend>
        <ul className={styles.options}>
          {p.reasons.map((r) => (
            <li key={r.code}>
              <label className={styles.option}>
                <input type="radio" name="reason" checked={reason === r.code} onChange={() => setReason(r.code)} />
                <span>{r.label}</span>
              </label>
            </li>
          ))}
        </ul>
      </fieldset>
      <div className={formStyles.form}>
        <TextArea label={chosen?.requiresText ? t('cancel.noteRequired') : t('cancel.note')} maxLength={500}
          value={note} onChange={(e) => setNote(e.target.value)} />
      </div>

      {confirming ? (
        <ConfirmBox danger message={p.feeApplies ? t('cancel.sureFee', { money: formatMoney(p.fee, lang) }) : t('cancel.sureFree')}
          confirmLabel={t('cancel.confirm')} busy={cancel.isPending} onConfirm={() => cancel.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <div className={formStyles.actions} style={{ marginTop: 'var(--space-4)' }}>
          <Button onClick={ask} disabled={!online}>{t('cancel.confirm')}</Button>
          <Link to={`/bookings/${bookingId}`}>{t('cancel.keep')}</Link>
        </div>
      )}
    </>
  )
}
