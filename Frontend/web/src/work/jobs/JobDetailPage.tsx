import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { isMainPrice, isPending, quotesApi, type BookingQuoteThread } from '../../api/quotes'
import { cancelReasons, rejectReasons, workApi, type ProviderJobDetail } from '../../api/work'
import { useNow } from '../../account/useNow'
import { catalogApi } from '../../api/catalog'
import { useMe } from '../../auth/useMe'
import { bookingsApi } from '../../api/bookings'
import { BookingPhotos, Timeline } from '../../booking/BookingParts'
import { Button } from '../../components/Button'
import { buttonClass } from '../../components/buttonClass'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner } from '../../components/Form'
import { ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatDayTime } from '../../format/dates'
import { formatMoney, formatNumber, formatTime } from '../../format/format'
import { localDigits } from '../../i18n'
import { QuoteChip, QuoteView, VersionHistory } from '../../quotes/QuoteParts'
import { JobStatusChip } from '../JobParts'
import { PaymentChip } from '../../payments/PaymentParts'
import { jobKey, jobQuotesKey } from '../queryKeys'
import { isConflict, jobErrorText } from './jobErrorText'
import { NextJobStep } from './JobSteps'
import { ReasonPicker } from './ReasonPicker'
import { noReason, reasonProblems, type ReasonValue } from './reasons'
import styles from './Jobs.module.css'
import { useWorkJob } from './useWorkJob'
import { useWatchBooking } from '../../realtime/useLive'
import { JobPin } from '../../maps/JobPin'

/** Which price the next "Send a price" makes, by the booking's step. */
const priceLabel: Partial<Record<string, string>> = { Inspection: 'AfterInspection', Arrived: 'Initial', InProgress: 'ExtraWork' }

/**
 * P-11 for a booking: when and where (street and phone only once accepted — D-026, D-017), the customer's words and
 * photos, money (fee and what the provider keeps), and the answer: accept or turn down. Prices on the booking are
 * listed with their versions; the provider sends, changes or takes back a price here (P-12). Then P-13: the next
 * step (travel, arrival code, start, hand in, completion code — step 6.5), history, and cancel / report / support.
 */
export function JobDetailPage() {
  // Messages and open panels belong to one job: start fresh when another job opens in the same page.
  const { bookingId = '' } = useParams()
  useWatchBooking(bookingId) // live changes (step 8.3)
  return <JobDetail key={bookingId} bookingId={bookingId} />
}

function JobDetail({ bookingId }: { bookingId: string }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const me = useMe()
  const online = useOnline()
  const now = useNow()
  const location = useLocation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [arrived] = useState(() => location.state as { sent?: number; note?: string; caseNumber?: string } | null)
  const sent = arrived?.sent
  useEffect(() => {
    if (location.state) void navigate(location.pathname, { replace: true, state: null })
  }, [location.state, location.pathname, navigate])
  const [panel, setPanel] = useState<'accept' | 'reject' | null>(null)
  const [done, setDone] = useState<string | null>(arrived?.note ?? null)
  const [reason, setReason] = useState<ReasonValue>(noReason)
  const [reasonErrors, setReasonErrors] = useState<{ code?: string; note?: string }>({})
  const acceptKey = useRef(crypto.randomUUID())
  const rejectKey = useRef(crypto.randomUUID())

  const job = useWorkJob(bookingId, lang)
  const prices = useQuery({ queryKey: jobQuotesKey(bookingId), queryFn: () => quotesApi.bookingQuotes(bookingId), enabled: job.isSuccess })
  const history = useQuery({ queryKey: [...jobKey(bookingId), 'timeline', lang], queryFn: () => bookingsApi.timeline(bookingId), enabled: job.isSuccess })
  // A "starting from" job needs its on-site price approved before work starts; the job doesn't say its price basis.
  const onSite = job.data?.status === 'Arrived' && job.data.bookingType === 'FixedPrice'
  const service = useQuery({ queryKey: ['service', job.data?.service.publicId, lang], queryFn: () => catalogApi.service(job.data!.service.publicId), enabled: onSite })
  const refresh = async () => {
    await queryClient.invalidateQueries({ queryKey: jobKey(bookingId) })
    void queryClient.invalidateQueries({ queryKey: jobQuotesKey(bookingId) })
    void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
  }
  const onError = (error: unknown) => {
    setPanel(null)
    if (isConflict(error)) void refresh()
  }
  const accept = useMutation({
    mutationFn: () => workApi.accept(bookingId, acceptKey.current),
    onSuccess: async () => { setPanel(null); setDone('accepted'); await refresh() },
    onError,
  })
  const reject = useMutation({
    mutationFn: () => workApi.reject(bookingId, { reasonCode: reason.code, note: reason.note.trim() || null }, rejectKey.current),
    onSuccess: async () => { setPanel(null); setDone('rejected'); await refresh() },
    onError: (error) => {
      if (error instanceof ApiError && error.fieldErrors.note) setReasonErrors({ note: t('errors.field.REQUIRED') })
      else onError(error)
    },
  })

  if (job.isPending) return <LoadingState />
  if (job.isError) return <ErrorState error={job.error} onRetry={() => void job.refetch()} />
  const b = job.data
  const can = (action: string) => b.allowedActions.includes(action)
  const answering = me.data?.activeRole === 'IndividualWorker' || me.data?.activeRole === 'CompanyAdmin'
  const money = (n: number) => formatMoney(n, lang)
  const when = `${formatDayTime(b.slotStartUtc, lang)} – ${formatTime(b.slotEndUtc, lang)}`
  const total = b.priceSummary.currentTotal ?? b.priceSummary.baseAmount
  const dueOver = b.status === 'Requested' && b.responseDueAtUtc !== null && Date.parse(b.responseDueAtUtc) < now
  const startingFrom = onSite && service.data?.priceBasis === 'StartingFrom'
  const onSiteThread = prices.data?.items.find((q) => q.purpose === 'OnSite')
  const extraWorkPending = prices.data?.items.some((q) => q.purpose === 'ExtraWork' && isPending(q.latest)) ?? false
  const canPrice = answering && !extraWorkPending && ((can('submit-quote') && priceLabel[b.status] !== undefined) || (startingFrom && !onSiteThread))
  const afterStep = async (what: string) => {
    if (what !== 'refresh') setDone(what)
    await refresh()
  }
  const sendRejected = () => {
    const found = reasonProblems(reason, false, t('errors.field.REQUIRED'))
    setReasonErrors(found)
    if (!found.code && !found.note) reject.mutate()
  }

  return (
    <>
      <p className={styles.backLink}><Link to="/work/jobs">{t('jobs.backToJobs')}</Link></p>
      <h1>{b.service.name}</h1>
      <div className={styles.header}>
        <JobStatusChip status={b.status} />
        <span className={styles.muted}>{b.bookingNumber} · {t(`bookingType.${b.bookingType}`)}</span>
        {b.status === 'Requested' && b.responseDueAtUtc && !dueOver && (
          <span className={styles.due}>{t('work.answerBy', { time: formatDayTime(b.responseDueAtUtc, lang) })}</span>
        )}
      </div>

      {sent !== undefined && <Banner tone="success">{t('jobs.priceSent', { n: localDigits(sent, lang) })}</Banner>}
      {done === 'accepted' && <Banner tone="success">{t(me.data?.activeRole === 'CompanyAdmin' ? 'jobs.accepted.company' : 'jobs.accepted.self')}</Banner>}
      {done === 'rejected' && <Banner tone="info">{t('jobs.rejected')}</Banner>}
      {done === 'withdrawn' && <Banner tone="info">{t('jobs.withdrawn')}</Banner>}
      {done && !['accepted', 'rejected', 'withdrawn'].includes(done) && (
        <Banner tone={done === 'cancelled' || done === 'reported' ? 'info' : 'success'}>{t(`jobs.done.${done}`, { number: arrived?.caseNumber ?? '' })}</Banner>
      )}
      {(accept.isError || reject.isError) && <Banner tone="danger">{jobErrorText(t, accept.error ?? reject.error)}</Banner>}
      {dueOver && <Banner tone="warning">{t('jobs.answerTimeOver')}</Banner>}

      <NextJobStep job={b} online={online} onDone={afterStep}
        context={{ needsOnSitePrice: startingFrom && onSiteThread?.latest.status !== 'Approved', extraWorkPending, member: me.data?.activeRole === 'CompanyMember' }} />

      {answering && (b.openExtraWorkFlags ?? []).length > 0 && (
        <section className={`${styles.card} ${styles.next}`} aria-labelledby="flags-title">
          <h2 id="flags-title">{t('jobs.flags.title')}</h2>
          <ul className={styles.flagList}>
            {(b.openExtraWorkFlags ?? []).map((f) => (
              <li key={f.flagId}>
                <p>{f.note}</p>
                <p className={styles.muted}>{t('jobs.flags.by', { name: f.flaggedBy ?? t('jobs.flags.member'), time: formatDayTime(f.createdAtUtc, lang) })}</p>
              </li>
            ))}
          </ul>
          {canPrice && <Link className={buttonClass()} to={`/work/jobs/${bookingId}/price`}>{t('jobs.flags.price')}</Link>}
        </section>
      )}

      <section className={styles.card} aria-labelledby="where-title">
        <h2 id="where-title">{t('jobs.whenWhere')}</h2>
        <dl className={styles.facts}>
          <dt>{t('jobs.when')}</dt><dd>{when}</dd>
          <dt>{t('jobs.where')}</dt>
          <dd>
            {b.address.text ?? t('work.area', { municipality: b.address.municipality, ward: b.address.wardNo })}
            {!b.address.text && b.status === 'Requested' && <><br /><span className={styles.muted}>{t('jobs.addressLater')}</span></>}
            {b.address.latitude != null && b.address.longitude != null && (
              <JobPin latitude={b.address.latitude} longitude={b.address.longitude} />
            )}
          </dd>
          {b.customer.firstName && (
            <>
              <dt>{t('jobs.customer')}</dt>
              <dd>
                {b.customer.firstName}
                {b.customer.phone ? <> · <a href={`tel:${b.customer.phone}`}>{b.customer.phone}</a></> : ` · ${t('jobs.phoneVerified')}`}
              </dd>
            </>
          )}
          {b.quantity !== null && <><dt>{t('detail.quantity')}</dt><dd>{formatNumber(b.quantity, lang)}</dd></>}
          {b.description && <><dt>{t('confirm.problem')}</dt><dd style={{ whiteSpace: 'pre-line' }}>{b.description}</dd></>}
        </dl>
        {b.photos.length > 0 && <BookingPhotos fileIds={b.photos.map((p) => p.fileId)} label={t('photos.summary')} />}
      </section>

      <MoneyCard job={b} />

      {me.data?.activeRole === 'CompanyAdmin' && (
        <section className={styles.card} aria-labelledby="member-title">
          <h2 id="member-title">{t('detail.member')}</h2>
          <p>{b.member ? b.member.firstName : t('detail.notAssigned')}</p>
          {!b.member && b.assignDueAtUtc && b.status !== 'Completed' && b.status !== 'Cancelled' && <p className={b.assignmentOverdue ? styles.due : styles.muted}>{t('jobs.assignBy', { time: formatDayTime(b.assignDueAtUtc, lang) })}</p>}
          {can('reassign') && <Link to={`/work/jobs/${bookingId}/assign`}>{t('company.assign.titleChange')}</Link>}
        </section>
      )}

      {b.cancellation && (
        <Banner tone="info">
          {t('jobs.cancelledOn', { when: formatDayTime(b.cancellation.cancelledAtUtc, lang) })}
          {b.cancellation.reasonLabel ? ` ${b.cancellation.reasonLabel}.` : ''}
        </Banner>
      )}

      {prices.data && prices.data.items.length > 0 && (
        <section className={styles.card} aria-labelledby="prices-title">
          <h2 id="prices-title">{t('jobs.prices')}</h2>
          {prices.data.items.map((thread) => (
            <PriceThread key={thread.quoteId} job={b} thread={thread} answering={answering && online}
              onWithdrawn={async () => { setDone('withdrawn'); await refresh() }} />
          ))}
        </section>
      )}

      {(can('accept') || can('reject')) && panel === null && (
        <div className={styles.actions}>
          {can('accept') && <Button disabled={!online} onClick={() => setPanel('accept')}>{t(`jobs.accept.${b.bookingType}`)}</Button>}
          {can('reject') && <Button variant="secondary" disabled={!online} onClick={() => { setReason(noReason); setReasonErrors({}); setPanel('reject') }}>{t('jobs.reject')}</Button>}
        </div>
      )}
      {panel === 'accept' && (
        <ConfirmBox busy={accept.isPending} confirmLabel={t(`jobs.accept.${b.bookingType}`)}
          message={t(`jobs.acceptSure.${b.bookingType}`, { when, money: total === null ? '' : money(total) })}
          onConfirm={() => accept.mutate()} onCancel={() => setPanel(null)} />
      )}
      {panel === 'reject' && (
        <section className={styles.panel} aria-labelledby="reject-title">
          <h2 id="reject-title">{t('jobs.reject')}</h2>
          <p className={styles.muted}>{t('jobs.rejectIntro')}</p>
          <ReasonPicker list="reason" codes={rejectReasons} value={reason} onChange={setReason} errors={reasonErrors} />
          <div className={styles.actions}>
            <Button onClick={sendRejected} disabled={reject.isPending}>{reject.isPending ? t('common.sending') : t('jobs.rejectSend')}</Button>
            <Button variant="secondary" onClick={() => setPanel(null)} disabled={reject.isPending}>{t('common.back')}</Button>
          </div>
        </section>
      )}
      {canPrice && (
        <div className={styles.actions}>
          <Link className={buttonClass(b.status === 'InProgress' ? 'secondary' : 'primary')} to={`/work/jobs/${bookingId}/price`}>{t(`jobs.sendPrice.${priceLabel[b.status]}`)}</Link>
        </div>
      )}
      {!online && b.allowedActions.length > 0 && <p className={styles.muted}>{t('jobs.needsInternet')}</p>}

      {history.data && history.data.items.length > 0 && (
        <details className={styles.card}>
          <summary>{t('detail.timeline')}</summary>
          <Timeline items={history.data.items} viewer="provider" />
        </details>
      )}

      {b.status !== 'Requested' && (
        <div className={styles.actions}>
          <Link className={buttonClass('secondary')} to={`/work/jobs/${bookingId}/chat`}>{t('chat.open')}</Link>
        </div>
      )}

      <nav className={styles.menu} aria-label={t('jobs.moreActions')}>
        {can('cancel') && <Link to={`/work/jobs/${bookingId}/cancel`}>{t('jobs.cancel.link')}</Link>}
        {can('report-problem') && <Link to={`/work/jobs/${bookingId}/report`}>{t('jobs.report.link')}</Link>}
        <Link to="/cases/new">{t('jobs.contactSupport')}</Link>
      </nav>
    </>
  )
}

/** Money as the provider sees it: price, visit fee, platform fee and roughly what they keep (D-014). */
function MoneyCard({ job }: { job: ProviderJobDetail }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const p = job.priceSummary
  const money = (n: number) => formatMoney(n, lang)
  const total = p.currentTotal ?? p.baseAmount
  if (total === null && p.visitFee === null) return null
  return (
    <section className={styles.card} aria-labelledby="money-title">
      <h2 id="money-title">{t('jobs.money')}</h2>
      <ul className={styles.money}>
        {p.baseAmount !== null && p.currentTotal !== null && p.currentTotal !== p.baseAmount && (
          <li><span>{t('jobs.basePrice')}</span><span>{money(p.baseAmount)}</span></li>
        )}
        {total !== null && <li><span>{t('jobs.total')}</span><span>{money(total)}</span></li>}
        {p.visitFee !== null && <li><span>{t('jobs.visitFee')}</span><span>{money(p.visitFee)}</span></li>}
        {p.commissionPercent !== null && <li><span>{t('jobs.platformFee')}</span><span>{localDigits(p.commissionPercent, lang)}%</span></li>}
        {p.estimatedNet !== null && <li className={styles.net}><span>{t('jobs.youGet')}</span><span>{money(p.estimatedNet)}</span></li>}
      </ul>
      <p className={styles.muted}>{t(`jobs.payment.${job.paymentMethod}`)}</p>
      {(job.payments ?? []).map((item) => (
        <div key={item.purpose} className={styles.payment}>
          <p style={{ margin: 0, display: 'flex', gap: 'var(--space-2)', flexWrap: 'wrap', alignItems: 'center' }}>
            <PaymentChip status={item.status} />
            <span>{t(`payPurpose.${item.purpose}`)}: <strong>{money(item.amountDue)}</strong></span>
          </p>
          {item.cashRecordedAmount !== null && (
            <p className={styles.muted}>{t('cash.youRecorded', { money: money(item.cashRecordedAmount) })}</p>
          )}
          {item.status === 'CashMismatch' && item.customerConfirmedAmount !== null && (
            <Banner tone="info">{t('cash.mismatch', { money: money(item.customerConfirmedAmount) })}</Banner>
          )}
          {item.method === 'Cash' && item.status === 'Pending' && item.cashRecordedAmount !== null && (
            <p className={styles.muted}>{t('cash.awaitingCustomer')}</p>
          )}
          {item.canRecordCash && (
            <Link className={buttonClass()} to={`/work/jobs/${job.publicId}/cash?purpose=${item.purpose}`}>
              {t(item.purpose === 'CancellationFee' ? 'cash.recordFee' : 'cash.record')}</Link>
          )}
        </div>
      ))}
    </section>
  )
}

/** One price on the booking: its latest version, earlier versions, and what the provider can do with it now. */
function PriceThread({ job, thread, answering, onWithdrawn }: {
  job: ProviderJobDetail
  thread: BookingQuoteThread
  answering: boolean
  onWithdrawn: () => Promise<void>
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [withdrawing, setWithdrawing] = useState(false)
  const [reason, setReason] = useState<ReasonValue>(noReason)
  const [errors, setErrors] = useState<{ code?: string; note?: string }>({})
  const key = useRef(crypto.randomUUID())
  const latest = thread.latest
  // Taking back the on-site price ends the booking, so it needs a cancel reason (server BookingQuoteService).
  const cancels = thread.purpose === 'OnSite'
  const withdraw = useMutation({
    mutationFn: () => workApi.withdrawQuote(thread.quoteId, latest.versionNo,
      { reasonCode: cancels ? reason.code : null, note: reason.note.trim() || null }, key.current),
    onSuccess: async () => { setWithdrawing(false); await onWithdrawn() },
  })
  const pending = isPending(latest)
  const canChange = answering && (pending || (latest.status === 'Approved' && isMainPrice(thread.purpose) && job.status === 'QuotationApproved'))
  const confirmWithdraw = () => {
    const found = cancels ? reasonProblems(reason, false, t('errors.field.REQUIRED')) : {}
    setErrors(found)
    if (!found.code && !found.note) withdraw.mutate()
  }
  return (
    <div className={styles.thread}>
      <div className={styles.threadHead}>
        <h3>{t(`quotePurpose.${thread.purpose}`)} · {t('quote.version', { n: localDigits(latest.versionNo, lang) })}</h3>
        <QuoteChip version={latest} />
      </div>
      <QuoteView version={latest} previous={thread.versions.find((v) => v.versionNo === latest.versionNo - 1)} />
      {thread.versions.length > 1 && (
        <details>
          <summary>{t('quote.history')}</summary>
          <VersionHistory versions={thread.versions} viewer="provider" />
        </details>
      )}
      {withdraw.isError && <Banner tone="danger">{jobErrorText(t, withdraw.error)}</Banner>}
      {withdrawing ? (
        <div className={styles.panel}>
          <p>{t(cancels ? 'jobs.withdrawCancels' : 'jobs.withdrawSure')}</p>
          {cancels && <ReasonPicker list="cancelReason" codes={cancelReasons} value={reason} onChange={setReason} errors={errors} />}
          <div className={styles.actions}>
            <Button onClick={confirmWithdraw} disabled={withdraw.isPending}>{withdraw.isPending ? t('common.sending') : t('jobs.withdraw')}</Button>
            <Button variant="secondary" onClick={() => setWithdrawing(false)} disabled={withdraw.isPending}>{t('common.back')}</Button>
          </div>
        </div>
      ) : (canChange || (answering && pending)) && (
        <div className={styles.actions}>
          {canChange && <Link className={buttonClass('secondary')} to={`/work/jobs/${job.publicId}/price?quote=${thread.quoteId}`}>{t('jobs.changePrice')}</Link>}
          {answering && pending && <Button variant="secondary" onClick={() => setWithdrawing(true)}>{t('jobs.withdraw')}</Button>}
        </div>
      )}
    </div>
  )
}
