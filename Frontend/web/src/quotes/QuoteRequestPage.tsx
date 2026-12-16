import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { quotesApi, type JobRequestDetail } from '../api/quotes'
import { useNow } from '../account/useNow'
import { BookingPhotos } from '../booking/BookingParts'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner } from '../components/Form'
import { errorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDay, formatDayTime } from '../format/dates'
import { formatMoney, nepalDateOf } from '../format/format'
import { localDigits } from '../i18n'
import { OfferChip, QuoteChip, RequestChip } from './QuoteParts'
import styles from './Quotes.module.css'

const open = (status: JobRequestDetail['status']) => status === 'Open' || status === 'QuotesReceived'

/**
 * C-10 Quote request: status, days left, how many providers were invited, the request itself, quotes and
 * inspection offers as they arrive (refreshes every 30 s while open), then compare and choose.
 */
export function QuoteRequestPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { requestId = '' } = useParams()
  const online = useOnline()
  const location = useLocation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const now = useNow()
  // "Request sent" shows once; a reload should not repeat it.
  const [sent] = useState(() => (location.state as { sent?: number } | null)?.sent)
  useEffect(() => {
    if (location.state) void navigate(location.pathname, { replace: true, state: null })
  }, [location.state, location.pathname, navigate])
  const [cancelling, setCancelling] = useState(false)
  const cancelKey = useRef(crypto.randomUUID())

  const request = useQuery({
    queryKey: ['job-request', requestId, lang], queryFn: () => quotesApi.get(requestId),
    refetchInterval: (q) => (online && q.state.data && open(q.state.data.status) ? 30_000 : false),
  })
  const cancel = useMutation({
    mutationFn: () => quotesApi.cancel(requestId, cancelKey.current),
    onSuccess: async () => {
      setCancelling(false)
      await queryClient.invalidateQueries({ queryKey: ['job-request', requestId] })
      void queryClient.invalidateQueries({ queryKey: ['job-requests'] })
    },
  })

  if (request.isPending) return <LoadingState />
  if (request.isError) return <ErrorState error={request.error} onRetry={() => void request.refetch()} />
  const r = request.data
  const money = (n: number) => formatMoney(n, lang)
  const daysLeft = Math.max(0, Math.ceil((Date.parse(r.expiresAtUtc) - now) / 86_400_000))
  const quotes = r.quotes
  const offers = r.inspectionOffers
  const canChoose = r.allowedActions.includes('select-quote') || r.allowedActions.includes('select-inspection')
  const newRequest = `/services/${r.service.publicId}/quotes/new`

  return (
    <>
      <p><Link to="/quotes">{t('requests.title')}</Link></p>
      <h1>{t('request.title', { service: r.service.name })}</h1>
      <div className={styles.header}>
        <RequestChip status={r.status} />
        {open(r.status) && (
          <span className={styles.muted}>
            {t('request.openUntil', { date: formatDay(nepalDateOf(r.expiresAtUtc), lang), days: localDigits(daysLeft, lang), count: daysLeft })}
          </span>
        )}
      </div>
      {sent !== undefined && <Banner tone="success">{t('request.sent')}</Banner>}
      {cancel.isError && <Banner tone="danger">{errorText(t, cancel.error)}</Banner>}

      <p className={styles.progress}>
        {t('request.progress', {
          invited: localDigits(r.invitedCount, lang), quotes: localDigits(quotes.length, lang),
          offers: localDigits(offers.length, lang),
        })}
      </p>

      {r.status === 'Booked' && r.bookedBookingId && (
        <Banner tone="success">
          {t('request.booked')} <Link to={`/bookings/${r.bookedBookingId}`}>{t('request.openBooking')}</Link>
        </Banner>
      )}
      {r.status === 'Expired' && (
        <Banner tone="warning">
          {t('request.expired', { date: formatDayTime(r.expiresAtUtc, lang) })}{' '}
          <Link to={newRequest}>{t('request.newRequest')}</Link>
        </Banner>
      )}
      {r.status === 'Cancelled' && (
        <Banner tone="info">{t('request.cancelled')} <Link to={newRequest}>{t('request.newRequest')}</Link></Banner>
      )}

      <details className={`${styles.card} ${styles.summary}`}>
        <summary>{t('request.yourRequest')}</summary>
        <dl className={styles.facts}>
          <dt>{t('confirm.problem')}</dt><dd style={{ whiteSpace: 'pre-line' }}>{r.description}</dd>
          <dt>{t('confirm.address')}</dt><dd>{r.address.label ? `${r.address.label} — ` : ''}{r.address.text}</dd>
          {r.preferredFromUtc && r.preferredToUtc && (
            <>
              <dt>{t('quoteForm.when')}</dt>
              <dd>
                {formatDay(nepalDateOf(r.preferredFromUtc), lang)} – {formatDay(nepalDateOf(r.preferredToUtc), lang)}
                {r.preferredTimeOfDay !== 'Any' ? ` · ${t(`timeOfDay.${r.preferredTimeOfDay}`)}` : ''}
              </dd>
            </>
          )}
          {r.budgetMax !== null && <><dt>{t('request.budget')}</dt><dd>{t('request.budgetUpTo', { money: money(r.budgetMax) })}</dd></>}
        </dl>
        {r.photos.length > 0 && <BookingPhotos fileIds={r.photos.map((p) => p.fileId)} label={t('photos.summary')} />}
      </details>

      {quotes.length === 0 && offers.length === 0 && open(r.status) && (
        <p className={styles.card}>{r.invitedCount === 0 ? t('request.noProviders') : t('request.waiting')}</p>
      )}

      {quotes.length > 0 && (
        <section aria-labelledby="quotes-title">
          <h2 id="quotes-title">{t('request.quotes')}</h2>
          <ul className={styles.list}>
            {quotes.map((q) => (
              <li key={q.quoteId} className={styles.row}>
                <span className={styles.rowMain}>
                  <strong>{q.provider.displayName}</strong>
                  <span className={styles.muted}>
                    {t('quote.version', { n: localDigits(q.latestVersionNo, lang) })} ·{' '}
                    {t('request.validUntil', { date: formatDayTime(q.validUntilUtc, lang) })}
                  </span>
                  <span><QuoteChip version={{ status: q.status, isExpired: Date.parse(q.validUntilUtc) < now }} /></span>
                </span>
                <span className={styles.money}>{money(q.total)}</span>
              </li>
            ))}
          </ul>
        </section>
      )}

      {offers.length > 0 && (
        <section aria-labelledby="offers-title">
          <h2 id="offers-title">{t('request.offers')}</h2>
          <ul className={styles.list}>
            {offers.map((o) => (
              <li key={o.offerId} className={styles.row}>
                <span className={styles.rowMain}>
                  <strong>{o.provider.displayName}</strong>
                  <span className={styles.muted}>{o.termsText}</span>
                  <span><OfferChip status={o.status} /></span>
                </span>
                <span className={styles.money}>{t('request.inspectionFee', { money: money(o.fee) })}</span>
              </li>
            ))}
          </ul>
        </section>
      )}

      <div className={styles.actions}>
        {canChoose && (quotes.length > 0 || offers.length > 0) && (
          <Link className={buttonClass()} to={`/quotes/${r.publicId}/compare`}>
            {quotes.length > 0 ? t('request.compare') : t('request.reviewOffers')}
          </Link>
        )}
        {r.allowedActions.includes('cancel-request') && (cancelling ? (
          <ConfirmBox message={t('request.cancelSure')} confirmLabel={t('request.cancel')} danger busy={cancel.isPending}
            onConfirm={() => cancel.mutate()} onCancel={() => setCancelling(false)} />
        ) : (
          <Button variant="secondary" onClick={() => setCancelling(true)} disabled={!online}>{t('request.cancel')}</Button>
        ))}
      </div>
    </>
  )
}
