import { useQuery } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { bookingsApi, type BookingStatus } from '../api/bookings'
import { quotesApi } from '../api/quotes'
import { paymentsApi } from '../api/payments'
import { PaymentChip } from '../payments/PaymentParts'
import { buttonClass } from '../components/buttonClass'
import { Banner } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDay, formatDayTime } from '../format/dates'
import { formatMoney, formatNumber, nepalDateOf } from '../format/format'
import { BookingPhotos, NextStep, Timeline } from './BookingParts'
import styles from './BookingDetail.module.css'
import { StatusChip } from './StatusChip'
import { useWatchBooking } from '../realtime/useLive'

const finished: BookingStatus[] = ['Completed', 'Cancelled', 'Refunded']
const working: BookingStatus[] = ['InProgress', 'WorkSubmitted']
/** Statuses where something can be owed or paid (the job, or a cancellation fee). */
const withMoney: BookingStatus[] = ['Completed', 'Cancelled', 'Refunded', 'Disputed']

/**
 * C-15 Booking detail: status and the one next step, contact (only while the job is under way, D-017), provider,
 * job, price, payment method and the timeline. Refreshes itself every 20 seconds while the booking is still going.
 */
type Flash = { sentTo?: string; cancelled?: boolean; confirmed?: boolean; reported?: string; priceApproved?: string; priceRejected?: string; reviewed?: boolean }

export function BookingDetailPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const location = useLocation()
  const { bookingId = '' } = useParams()
  useWatchBooking(bookingId) // live changes (step 8.3)
  const navigate = useNavigate()
  // A message from the step before (sent, cancelled, …) shows once: a reload or a later visit should not repeat it.
  const [state] = useState(() => location.state as Flash | null)
  useEffect(() => {
    if (location.state) void navigate(location.pathname, { replace: true, state: null })
  }, [location.state, location.pathname, navigate])
  const live = (status?: BookingStatus) => (online && status && !finished.includes(status) ? 20_000 : false)
  const booking = useQuery({
    queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId),
    refetchInterval: (q) => live(q.state.data?.status),
  })
  const timeline = useQuery({
    queryKey: ['booking-timeline', bookingId, lang, booking.data?.status], queryFn: () => bookingsApi.timeline(bookingId),
    enabled: booking.isSuccess,
  })

  // Prices on the booking (after inspection, on-site, extra work): fetched with the booking, refreshed with it.
  const quotes = useQuery({
    queryKey: ['booking-quotes', bookingId, lang, booking.data?.status], queryFn: () => quotesApi.bookingQuotes(bookingId),
    enabled: booking.isSuccess, refetchInterval: (q) => live(booking.data?.status) && q.state.data !== undefined ? 20_000 : false,
  })

  // What is owed or paid (step 9.8).
  const payment = useQuery({
    queryKey: ['payment', bookingId, lang], queryFn: () => paymentsApi.get(bookingId),
    enabled: booking.isSuccess && withMoney.includes(booking.data.status),
  })

  if (booking.isPending) return <LoadingState />
  if (booking.isError) return <ErrorState error={booking.error} onRetry={() => void booking.refetch()} />
  const b = booking.data
  const items = timeline.data?.items ?? []
  const canCancel = b.allowedActions.includes('cancel')
  const contact = b.contact
  const issuePhotos = b.photos.filter((p) => p.kind === 'CustomerIssuePhoto').map((p) => p.fileId)
  const workPhotos = b.photos.filter((p) => p.kind === 'WorkEvidence').map((p) => p.fileId)
  const money = payment.data?.items ?? []
  const owed = money.find((i) => i.status === 'Pending' || i.status === 'Failed')

  return (
    <>
      <Link className={formStyles.helper} to="/bookings">{t('bookings.title')}</Link>
      <h1>{t('detail.title', { number: b.bookingNumber })}</h1>
      <div className={styles.header}>
        <StatusChip status={b.status} />
        <span className={formStyles.helper}>{t(`bookingType.${b.bookingType}`)}</span>
      </div>
      <div aria-live="polite">
        {state?.sentTo && <Banner tone="success">{t('detail.sent', { name: state.sentTo })}</Banner>}
        {state?.cancelled && <Banner tone="success">{t('detail.cancelled')}</Banner>}
        {state?.confirmed && <Banner tone="success">{t('detail.confirmed')}</Banner>}
        {state?.reported && <Banner tone="info">{t('detail.reported', { number: state.reported })}</Banner>}
        {state?.priceApproved && <Banner tone="success">{t('detail.priceApproved', { money: state.priceApproved })}</Banner>}
        {state?.priceRejected && <Banner tone="info">{t('detail.priceRejected', { outcome: state.priceRejected })}</Banner>}
        {state?.reviewed && <Banner tone="success">{t('detail.reviewed')}</Banner>}
      </div>

      <section className={`${styles.card} ${styles.next}`} aria-label={t('detail.nextStep')}>
        <NextStep booking={b} timeline={items} />
        {b.status === 'WorkSubmitted' && b.allowedActions.includes('confirm-completion') && (
          <Link className={buttonClass()} to={`/bookings/${b.publicId}/check`}>{t('detail.checkAndConfirm')}</Link>
        )}
        {owed && (
          <Link className={buttonClass()} to={`/bookings/${b.publicId}/pay`}>
            {owed.method === 'Cash' && owed.cashRecordedAmount === null
              ? t('pay.seeCash') : t(owed.purpose === 'CancellationFee' ? 'pay.payFee' : 'pay.payNow', { money: formatMoney(owed.amountDue, lang) })}
          </Link>
        )}
        {(quotes.data?.pendingCount ?? 0) > 0 && (
          <Link className={buttonClass()} to={`/bookings/${b.publicId}/quotes`}>{t('detail.reviewPrice')}</Link>
        )}
        {(quotes.data?.items.length ?? 0) > 0 && (quotes.data?.pendingCount ?? 0) === 0 && (
          <Link to={`/bookings/${b.publicId}/quotes`}>{t('detail.pricesLink')}</Link>
        )}
        {b.allowedActions.includes('review') && (
          <>
            <Link className={buttonClass()} to={`/bookings/${b.publicId}/review`}>{t('reviews.write')}</Link>
            {b.reviewDueAtUtc && <p className={formStyles.helper}>{t('reviews.until', { date: formatDay(nepalDateOf(b.reviewDueAtUtc), lang) })}</p>}
          </>
        )}
        {b.reviewed && <Link to={`/bookings/${b.publicId}/review`}>{t('detail.yourReview')}</Link>}
        {b.status === 'Cancelled' && b.bookingType === 'FixedPrice' && (
          <Link className={buttonClass('secondary')} to={`/services/${b.service.publicId}/book`}>{t('detail.bookAgain')}</Link>
        )}
      </section>

      {(contact.providerPhone || contact.memberPhone || contact.companyPhone) && (
        <section className={styles.card} aria-labelledby="contact-title">
          <h2 id="contact-title">{t('detail.contact')}</h2>
          <div className={styles.contact}>
            {contact.providerPhone && <a href={`tel:${contact.providerPhone}`}>{t('detail.call', { name: b.provider.displayName })} · {contact.providerPhone}</a>}
            {b.provider.type === 'Company' && (
              <span>{t('detail.member')}: {b.member?.firstName ?? t('detail.notAssigned')}
                {contact.memberPhone && <> · <a href={`tel:${contact.memberPhone}`}>{contact.memberPhone}</a></>}</span>
            )}
            {contact.companyPhone && <a href={`tel:${contact.companyPhone}`}>{t('detail.callCompany')} · {contact.companyPhone}</a>}
          </div>
        </section>
      )}

      <section className={styles.card} aria-labelledby="provider-title">
        <h2 id="provider-title">{t('detail.provider')}</h2>
        <Link to={`/providers/${b.provider.publicId}`}>{b.provider.displayName}</Link>
      </section>

      <section className={styles.card} aria-labelledby="job-title">
        <h2 id="job-title">{t('confirm.job')}</h2>
        <dl className={formStyles.form} style={{ gap: 'var(--space-2)' }}>
          <div><dt className={formStyles.label}>{t('confirm.service')}</dt>
            <dd style={{ margin: 0 }}>{b.service.name}</dd></div>
          {b.quantity !== null && <div><dt className={formStyles.label}>{t('detail.quantity')}</dt>
            <dd style={{ margin: 0 }}>{formatNumber(b.quantity, lang)}</dd></div>}
          <div><dt className={formStyles.label}>{t('confirm.when')}</dt><dd style={{ margin: 0 }}>{formatDayTime(b.slotStartUtc, lang)}</dd></div>
          <div><dt className={formStyles.label}>{t('confirm.address')}</dt>
            <dd style={{ margin: 0 }}>{b.address.label ? `${b.address.label} — ` : ''}{b.address.text}</dd></div>
          {b.description && <div><dt className={formStyles.label}>{t('confirm.problem')}</dt>
            <dd style={{ margin: 0, whiteSpace: 'pre-line' }}>{b.description}</dd></div>}
        </dl>
        <BookingPhotos fileIds={issuePhotos} label={t('photos.label')} />
      </section>

      {workPhotos.length > 0 && (
        <section className={styles.card} aria-labelledby="evidence-title">
          <h2 id="evidence-title">{t('check.evidence')}</h2>
          <BookingPhotos fileIds={workPhotos} label={t('check.evidence')} />
        </section>
      )}

      <section className={styles.card} aria-labelledby="price-title">
        <h2 id="price-title">{t('confirm.price')}</h2>
        {b.priceSummary.currentTotal !== null && (
          <p><strong>{t(b.status === 'Completed' ? 'detail.total' : 'confirm.estimatedTotal')}: {formatMoney(b.priceSummary.currentTotal, lang)}</strong></p>
        )}
        {b.priceSummary.visitFee !== null && <p>{t('confirm.visitFee', { money: formatMoney(b.priceSummary.visitFee, lang) })}</p>}
        <p>{t('detail.paymentMethod')}: {t(b.paymentMethod === 'Cash' ? 'confirm.cash' : 'confirm.online')}</p>
        <p className={formStyles.helper}>{t('service.payAfter')}</p>
      </section>

      {money.length > 0 && (
        <section className={styles.card} aria-labelledby="payment-title">
          <h2 id="payment-title">{t('pay.cardTitle')}</h2>
          <ul className={formStyles.form} style={{ listStyle: 'none', padding: 0, margin: 0, gap: 'var(--space-2)' }}>
            {money.map((i) => (
              <li key={i.paymentPublicId} style={{ display: 'flex', flexWrap: 'wrap', gap: 'var(--space-2)', alignItems: 'center' }}>
                <PaymentChip status={i.status} />
                <span>{t(`payPurpose.${i.purpose}`)}: <strong>{formatMoney(i.amountDue, lang)}</strong></span>
                {i.receiptAvailable && <Link to={`/bookings/${b.publicId}/receipt?paymentId=${i.paymentPublicId}`}>{t('pay.viewReceipt')}</Link>}
              </li>
            ))}
          </ul>
          <Link to={`/bookings/${b.publicId}/pay`}>{t('pay.details')}</Link>
        </section>
      )}

      <section className={styles.card} aria-labelledby="timeline-title">
        <h2 id="timeline-title">{t('detail.timeline')}</h2>
        {timeline.isPending ? <LoadingState /> : <Timeline items={items} />}
      </section>

      <div className={styles.footer}>
        {b.status !== 'Requested' && (
          <Link className={buttonClass('secondary')} to={`/bookings/${b.publicId}/chat`}>{t('chat.open')}</Link>
        )}
        {canCancel && (online
          ? <Link className={buttonClass('secondary')} to={`/bookings/${b.publicId}/cancel`}>{t('detail.cancel')}</Link>
          : <p className={formStyles.helper}>{t('service.offline')}</p>)}
        {working.includes(b.status) && <p className={formStyles.helper}>{t('detail.cantCancelWorking')}</p>}
        {b.allowedActions.includes('report-problem') && b.status !== 'WorkSubmitted' && (
          <Link to={`/bookings/${b.publicId}/report`}>{t('detail.reportProblem')}</Link>
        )}
        {!b.allowedActions.includes('report-problem') && (
          <Link to={`/cases/new?booking=${b.publicId}`}>{t('detail.complain')}</Link>
        )}
      </div>
    </>
  )
}
