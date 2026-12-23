import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { bookingsApi, type PaymentMethod } from '../api/bookings'
import { ApiError, newIdempotencyKey } from '../api/client'
import { paymentsApi, type PaymentItem, type PaymentVerification } from '../api/payments'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, ChoiceGroup, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import { formatMoney } from '../format/format'
import card from '../booking/BookingDetail.module.css'
import { parseAmount } from './amount'
import { openCheckout } from './checkout'
import { PaymentChip } from './PaymentParts'
import styles from './Payments.module.css'

const settled = ['Paid', 'Refunded', 'PartiallyRefunded']

/**
 * C-19 Payment: what is owed on the booking (the final amount, or a visit fee), paid online or in cash. Online: the
 * payment company's page, then back here, where only the server's check with the company counts (FR-PAY-003) —
 * "still checking", "try again" and "pay in cash instead" when it isn't confirmed. Cash: wait for the provider to
 * record it, then confirm the amount (a different amount goes to review, nobody is penalised).
 */
export function PaymentPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const [search, setSearch] = useSearchParams()
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const payment = useQuery({ queryKey: ['payment', bookingId, lang], queryFn: () => paymentsApi.get(bookingId) })
  const booking = useQuery({ queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId) })

  // Back from the payment company: check with the server once, then tidy the address.
  const returned = useRef<{ paymentId: string; attemptId: string; providerReturn: Record<string, string> } | null>(null)
  const [check, setCheck] = useState<'checking' | PaymentVerification | ApiError | null>(null)
  const verify = async () => {
    if (!returned.current) return
    setCheck('checking')
    try {
      const { paymentId, attemptId, providerReturn } = returned.current
      const result = await paymentsApi.verify(paymentId, attemptId, providerReturn, newIdempotencyKey())
      void queryClient.invalidateQueries({ queryKey: ['payment', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      if (result.verification === 'Verified') {
        void navigate(`/bookings/${bookingId}/receipt`, { replace: true, state: { paid: true } })
        return
      }
      setCheck(result)
    } catch (error) {
      setCheck(error instanceof ApiError ? error : new ApiError(0, 'NETWORK_ERROR', '', null))
    }
  }
  useEffect(() => {
    const attemptId = search.get('attemptId')
    const paymentId = search.get('paymentId')
    if (!attemptId || !paymentId || returned.current) return
    const providerReturn: Record<string, string> = {}
    search.forEach((value, key) => { if (key !== 'paymentId' && key !== 'attemptId') providerReturn[key] = value })
    returned.current = { paymentId, attemptId, providerReturn }
    setSearch({}, { replace: true })
    void verify()
    // Runs once for the return address; verify reads the ref.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [search])

  if (payment.isPending) return <LoadingState />
  if (payment.isError) return <ErrorState error={payment.error} onRetry={() => void payment.refetch()} />
  const p = payment.data
  const name = booking.data?.provider.displayName ?? ''
  const item = p.items.find((i) => !settled.includes(i.status)) ?? p.items[0]
  const title = item?.purpose === 'CancellationFee' ? t('pay.titleFee') : t('pay.title')

  return (
    <>
      <Link className={formStyles.helper} to={`/bookings/${bookingId}`}>{t('cancel.backToBooking')}</Link>
      <h1>{title}</h1>
      {p.paymentActionsPaused && <Banner tone="warning">{t('pay.paused')}</Banner>}
      {check === 'checking' && (
        <div className={styles.checking} role="status"><span className={styles.spinner} aria-hidden="true" />{t('pay.checking')}</div>
      )}
      {check instanceof ApiError && (
        <Banner tone="danger">{errorText(t, check)} <Button variant="secondary" onClick={() => void verify()}>{t('pay.checkAgain')}</Button></Banner>
      )}
      {!item ? (
        <EmptyState message={t(p.bookingStatus === 'WorkSubmitted' || !['Completed', 'Cancelled', 'Refunded', 'Disputed'].includes(p.bookingStatus)
          ? 'pay.notYet' : 'pay.nothing')} action={<Link to={`/bookings/${bookingId}`}>{t('cancel.backToBooking')}</Link>} />
      ) : (
        <ItemCard key={item.paymentPublicId} bookingId={bookingId} item={item} name={name} paused={p.paymentActionsPaused}
          online={online} check={check !== 'checking' && !(check instanceof ApiError) ? check : null}
          onCheckAgain={() => void verify()} />
      )}
      {p.items.filter((i) => i !== item && i.receiptAvailable).map((i) => (
        <p key={i.paymentPublicId}><Link to={`/bookings/${bookingId}/receipt?paymentId=${i.paymentPublicId}`}>
          {t('pay.otherReceipt', { money: formatMoney(i.amountDue, lang) })}</Link></p>
      ))}
    </>
  )
}

function ItemCard({ bookingId, item, name, paused, online, check, onCheckAgain }: {
  bookingId: string
  item: PaymentItem
  name: string
  paused: boolean
  online: boolean
  check: PaymentVerification | null
  onCheckAgain: () => void
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const money = formatMoney(item.amountDue, lang)
  const can = (action: PaymentItem['allowedActions'][number]) => !paused && item.allowedActions.includes(action)
  const refresh = () => Promise.all([
    queryClient.invalidateQueries({ queryKey: ['payment', bookingId] }),
    queryClient.invalidateQueries({ queryKey: ['booking', bookingId] }),
  ])

  const initiateKey = useRef(newIdempotencyKey())
  const start = useMutation({
    mutationFn: () => paymentsApi.initiate(bookingId, item.purpose,
      `${window.location.origin}/bookings/${bookingId}/pay?paymentId=${item.paymentPublicId}`, initiateKey.current),
    onSuccess: (checkout) => {
      initiateKey.current = newIdempotencyKey() // a later "try again" is a new try
      openCheckout(checkout.launch)
    },
  })
  const method = useMutation({
    mutationFn: (to: PaymentMethod) => paymentsApi.changeMethod(bookingId, to),
    onSuccess: () => refresh(),
  })

  const failed = item.status === 'Failed' || check?.verification === 'Failed'
    || (check === null && item.lastAttempt !== null && ['Failed', 'Abandoned'].includes(item.lastAttempt.status) && item.status === 'Pending')
  const stillPending = check?.verification === 'StillPending'

  return (
    <section className={card.card} aria-labelledby="due-title">
      <div className={card.header}>
        <PaymentChip status={item.status} />
        <span className={formStyles.helper}>{t(`payPurpose.${item.purpose}`)}</span>
      </div>
      <h2 id="due-title" className={formStyles.label}>{settled.includes(item.status) ? t('pay.amountPaid') : t('pay.amountDue')}</h2>
      <p className={styles.amount}>{money}</p>
      <ul className={styles.lines}>
        {item.lines.map((line) => <li key={line.label}><span>{line.label}</span><span>{formatMoney(line.amount, lang)}</span></li>)}
        <li className={styles.total}><span>{t('pay.total')}</span><span>{money}</span></li>
      </ul>

      {settled.includes(item.status) && (
        <>
          {item.paidAtUtc && <p>{t('pay.paidAt', { time: formatDayTime(item.paidAtUtc, lang) })}</p>}
          {item.receiptAvailable && (
            <Link className={buttonClass()} to={`/bookings/${bookingId}/receipt?paymentId=${item.paymentPublicId}`}>{t('pay.viewReceipt')}</Link>
          )}
        </>
      )}

      {item.status === 'CashMismatch' && <Banner tone="info">{t('pay.mismatch')}</Banner>}

      {!settled.includes(item.status) && item.status !== 'CashMismatch' && (
        <>
          {(can('switchToCash') || can('switchToOnline')) && (
            <ChoiceGroup legend={t('pay.howToPay')} name="method" value={item.method}
              options={[{ value: 'Online', label: t('pay.online') }, { value: 'Cash', label: t('pay.cashTo', { name }) }]}
              onChange={(value) => { if (online && value !== item.method) method.mutate(value as PaymentMethod) }} />
          )}
          {method.isError && <Banner tone="danger">{errorText(t, method.error)}</Banner>}

          {item.method === 'Online' ? (
            <>
              {stillPending && (
                <Banner tone="info">{t('pay.stillChecking')}{' '}
                  <Button variant="secondary" onClick={onCheckAgain} disabled={!online}>{t('pay.checkAgain')}</Button></Banner>
              )}
              {failed && !stillPending && (
                <Banner tone="warning">
                  {t('pay.notConfirmed')}
                  {item.lastAttempt?.reference && <> {t('pay.contactSupport', { ref: item.lastAttempt.reference })}</>}
                </Banner>
              )}
              {start.isError && <Banner tone="danger">{errorText(t, start.error)}</Banner>}
              <div className={styles.actions}>
                {can('payOnline') && (
                  <Button onClick={() => start.mutate()} disabled={!online || start.isPending}>
                    {failed ? t('pay.tryAgain') : t('pay.payOnline', { money })}
                  </Button>
                )}
                {failed && can('switchToCash') && (
                  <Button variant="secondary" onClick={() => method.mutate('Cash')} disabled={!online || method.isPending}>{t('pay.cashInstead')}</Button>
                )}
              </div>
              <p className={formStyles.helper}>{t('pay.onlineNote')}</p>
            </>
          ) : (
            <CashPart bookingId={bookingId} item={item} name={name} online={online} canConfirm={can('confirmCash')}
              onDone={async (status) => {
                await refresh()
                if (status === 'Paid') void navigate(`/bookings/${bookingId}/receipt?paymentId=${item.paymentPublicId}`, { state: { paid: true } })
              }} />
          )}
          {!online && <p className={formStyles.helper}>{t('pay.offline')}</p>}
        </>
      )}
    </section>
  )
}

/** Cash: wait for the provider's record, then "Yes, I paid Rs. x" or the amount the customer really paid. */
function CashPart({ bookingId, item, name, online, canConfirm, onDone }: {
  bookingId: string
  item: PaymentItem
  name: string
  online: boolean
  canConfirm: boolean
  onDone: (status: string) => Promise<void>
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [different, setDifferent] = useState(false)
  const [typed, setTyped] = useState('')
  const [asking, setAsking] = useState<number | null>(null)
  const [touched, setTouched] = useState(false)
  const key = useRef(newIdempotencyKey())
  const confirm = useMutation({
    mutationFn: (amount: number) => paymentsApi.confirmCash(bookingId, item.purpose, amount, key.current),
    onSuccess: (result) => onDone(result.status),
    onSettled: () => setAsking(null),
  })

  if (item.cashRecordedAmount === null) {
    return (
      <div className={styles.cashCard}>
        <p style={{ margin: 0 }}><strong>{t('pay.payCash', { money: formatMoney(item.amountDue, lang), name })}</strong></p>
        <p style={{ margin: 0 }}>{t('pay.waitingRecord', { name })}</p>
      </div>
    )
  }

  const recorded = item.cashRecordedAmount
  const amount = parseAmount(typed)
  return (
    <div className={styles.cashCard}>
      <p style={{ margin: 0 }}><strong>{t('pay.recorded', { name, money: formatMoney(recorded, lang) })}</strong></p>
      {confirm.isError && <Banner tone="danger">{errorText(t, confirm.error)}</Banner>}
      {asking !== null ? (
        <ConfirmBox message={t('pay.sureCash', { money: formatMoney(asking, lang) })} confirmLabel={t('pay.confirmAmount')}
          busy={confirm.isPending} onConfirm={() => confirm.mutate(asking)} onCancel={() => setAsking(null)} />
      ) : canConfirm && (
        different ? (
          <form className={formStyles.form} noValidate onSubmit={(e) => {
            e.preventDefault()
            setTouched(true)
            if (amount !== null) setAsking(amount)
          }}>
            <TextField label={t('pay.youPaid')} inputMode="decimal" prefix={t('pay.rs')} value={typed}
              onChange={(e) => setTyped(e.target.value)} error={touched && amount === null ? t('pay.amountInvalid') : undefined} />
            <div className={styles.actions}>
              <Button type="submit" disabled={!online}>{t('pay.confirmAmount')}</Button>
              <Button variant="secondary" onClick={() => setDifferent(false)}>{t('common.back')}</Button>
            </div>
          </form>
        ) : (
          <div className={styles.actions}>
            <Button onClick={() => setAsking(recorded)} disabled={!online}>{t('pay.yesPaid', { money: formatMoney(recorded, lang) })}</Button>
            <Button variant="secondary" onClick={() => setDifferent(true)} disabled={!online}>{t('pay.paidDifferent')}</Button>
          </div>
        )
      )}
    </div>
  )
}
