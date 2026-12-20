import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { rejectReasons, workApi, type ProviderJobRequest } from '../../api/work'
import { BookingPhotos } from '../../booking/BookingParts'
import { Button } from '../../components/Button'
import { buttonClass } from '../../components/buttonClass'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner, TextArea } from '../../components/Form'
import { ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatDay, formatDayTime } from '../../format/dates'
import { addDays, formatMoney, formatTime, nepalDateOf, nepalToday } from '../../format/format'
import { localDigits } from '../../i18n'
import chip from '../../booking/StatusChip.module.css'
import { OfferChip, QuoteChip, QuoteView } from '../../quotes/QuoteParts'
import { requestKey } from '../queryKeys'
import { isConflict, jobErrorText } from './jobErrorText'
import { nepalMomentUtc, visitProblems, maxValidDays, type VisitTime } from './quoteDraft'
import { ReasonPicker } from './ReasonPicker'
import { noReason, type ReasonValue } from './reasons'
import { VisitTimeFields } from './VisitTimeFields'
import styles from './Jobs.module.css'

const isOpen = (r: ProviderJobRequest) => r.status === 'Open' || r.status === 'QuotesReceived'

/**
 * P-11 for a quote request: what the customer needs (area only — never the street or phone), then the provider's one
 * answer: a quote (P-12), an inspection offer, or "not interested". After answering it shows that answer.
 */
export function RequestDetailPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { requestId = '' } = useParams()
  const online = useOnline()
  const location = useLocation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  // "Quote sent" comes from the quote page once; a reload should not repeat it.
  const [sent] = useState(() => (location.state as { sent?: number } | null)?.sent)
  useEffect(() => {
    if (location.state) void navigate(location.pathname, { replace: true, state: null })
  }, [location.state, location.pathname, navigate])
  const [panel, setPanel] = useState<'inspect' | 'decline' | 'withdraw' | null>(null)
  const [done, setDone] = useState<'offered' | 'declined' | 'withdrawn' | null>(null)

  const key = [...requestKey(requestId), lang]
  const request = useQuery({ queryKey: key, queryFn: () => workApi.request(requestId) })
  const after = (what: typeof done) => async () => {
    setPanel(null)
    setDone(what)
    await queryClient.invalidateQueries({ queryKey: requestKey(requestId) })
    void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
  }
  const onError = (error: unknown) => { if (isConflict(error)) void request.refetch() }

  const withdrawKey = useRef(crypto.randomUUID())
  const withdraw = useMutation({
    mutationFn: (offerId: string) => workApi.withdrawOffer(requestId, offerId, withdrawKey.current),
    onSuccess: after('withdrawn'), onError,
  })

  if (request.isPending) return <LoadingState />
  if (request.isError) return <ErrorState error={request.error} onRetry={() => void request.refetch()} />
  const r = request.data
  const money = (n: number) => formatMoney(n, lang)
  const can = (action: string) => r.allowedActions.includes(action)
  const mine = r.myResponse
  const budget = r.budgetMin !== null && r.budgetMax !== null
    ? t('jobs.request.budgetRange', { min: money(r.budgetMin), max: money(r.budgetMax) })
    : r.budgetMax !== null ? t('request.budgetUpTo', { money: money(r.budgetMax) }) : null

  return (
    <>
      <p className={styles.backLink}><Link to="/work/jobs?tab=inbox">{t('jobs.backToJobs')}</Link></p>
      <h1>{r.service.name}</h1>
      <div className={styles.header}>
        <span className={`${chip.chip} ${chip[isOpen(r) ? 'warning' : 'neutral']}`}>{t(`jobs.requestStatus.${r.status}`)}</span>
        <span className={styles.muted}>{t('work.quoteRequest')}</span>
        {isOpen(r) && <span className={styles.due}>{t('work.openUntil', { time: formatDayTime(r.expiresAtUtc, lang) })}</span>}
      </div>

      {sent !== undefined && <Banner tone="success">{t('jobs.request.quoteSent', { n: localDigits(sent, lang) })}</Banner>}
      {done && <Banner tone={done === 'offered' ? 'success' : 'info'}>{t(`jobs.request.done.${done}`)}</Banner>}
      {withdraw.isError && <Banner tone="danger">{jobErrorText(t, withdraw.error)}</Banner>}
      {!isOpen(r) && mine.response === 'Pending' && <Banner tone="info">{t('jobs.request.closed')}</Banner>}

      <section className={styles.card} aria-labelledby="request-title">
        <h2 id="request-title">{t('jobs.request.what')}</h2>
        <dl className={styles.facts}>
          <dt>{t('jobs.where')}</dt>
          <dd>{t('work.area', { municipality: r.area.municipality, ward: r.area.wardNo })}<br /><span className={styles.muted}>{t('jobs.addressLater')}</span></dd>
          {r.preferredFromUtc && r.preferredToUtc && (
            <>
              <dt>{t('jobs.request.when')}</dt>
              <dd>
                {formatDay(nepalDateOf(r.preferredFromUtc), lang)} – {formatDay(nepalDateOf(r.preferredToUtc), lang)}
                {r.preferredTimeOfDay !== 'Any' ? ` · ${t(`timeOfDay.${r.preferredTimeOfDay}`)}` : ''}
              </dd>
            </>
          )}
          {r.customer.firstName && <><dt>{t('jobs.customer')}</dt><dd>{r.customer.firstName} · {t('jobs.phoneVerified')}</dd></>}
          {budget && <><dt>{t('request.budget')}</dt><dd>{budget}</dd></>}
          <dt>{t('confirm.problem')}</dt><dd style={{ whiteSpace: 'pre-line' }}>{r.description}</dd>
        </dl>
        {r.photos.length > 0 && <BookingPhotos fileIds={r.photos.map((p) => p.fileId)} label={t('photos.summary')} />}
      </section>

      {mine.quote && (
        <section className={styles.card} aria-labelledby="my-quote">
          <div className={styles.threadHead}>
            <h2 id="my-quote">{t('jobs.request.yourQuote', { n: localDigits(mine.quote.versionNo, lang) })}</h2>
            <QuoteChip version={mine.quote} />
          </div>
          <QuoteView version={mine.quote} />
          {can('revise-quote') && (
            <Link className={buttonClass('secondary')} to={`/work/requests/${requestId}/quote`}>{t('jobs.changePrice')}</Link>
          )}
        </section>
      )}

      {mine.inspectionOffer && (
        <section className={styles.card} aria-labelledby="my-offer">
          <div className={styles.threadHead}>
            <h2 id="my-offer">{t('jobs.request.yourOffer')}</h2>
            <OfferChip status={mine.inspectionOffer.status} />
          </div>
          <dl className={styles.facts}>
            <dt>{t('jobs.inspect.fee')}</dt><dd>{money(mine.inspectionOffer.fee)}</dd>
            <dt>{t('quote.proposedTime')}</dt>
            <dd>{formatDayTime(mine.inspectionOffer.proposedSlotStartUtc, lang)} – {formatTime(mine.inspectionOffer.proposedSlotEndUtc, lang)}</dd>
            <dt>{t('quote.terms')}</dt><dd style={{ whiteSpace: 'pre-line' }}>{mine.inspectionOffer.termsText}</dd>
          </dl>
          {can('withdraw-offer') && (panel === 'withdraw' ? (
            <ConfirmBox danger message={t('jobs.inspect.withdrawSure')} confirmLabel={t('jobs.inspect.withdraw')} busy={withdraw.isPending}
              onConfirm={() => withdraw.mutate(mine.inspectionOffer!.offerId)} onCancel={() => setPanel(null)} />
          ) : (
            <div className={styles.actions}>
              <Button variant="secondary" disabled={!online} onClick={() => setPanel('withdraw')}>{t('jobs.inspect.withdraw')}</Button>
            </div>
          ))}
        </section>
      )}

      {mine.response === 'Declined' && <Banner tone="info">{t('jobs.request.declined')}</Banner>}

      {can('submit-quote') && panel === null && (
        <div className={styles.actions}>
          <Link className={buttonClass()} to={`/work/requests/${requestId}/quote`}>{t('jobs.request.createQuote')}</Link>
          {can('offer-inspection') && <Button variant="secondary" disabled={!online} onClick={() => setPanel('inspect')}>{t('jobs.inspect.offer')}</Button>}
          {can('decline') && <Button variant="secondary" disabled={!online} onClick={() => setPanel('decline')}>{t('jobs.request.notInterested')}</Button>}
        </div>
      )}
      {!online && can('submit-quote') && <p className={styles.muted}>{t('jobs.needsInternet')}</p>}
      {panel === 'inspect' && r.inspectionFee !== null && (
        <InspectionOfferPanel request={r} onDone={after('offered')} onCancel={() => setPanel(null)} onConflict={() => void request.refetch()} />
      )}
      {panel === 'decline' && <DeclinePanel requestId={requestId} onDone={after('declined')} onCancel={() => setPanel(null)} />}
    </>
  )
}

function InspectionOfferPanel({ request, onDone, onCancel, onConflict }: {
  request: ProviderJobRequest
  onDone: () => Promise<void>
  onCancel: () => void
  onConflict: () => void
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const today = nepalToday()
  const window = {
    min: request.preferredFromUtc && nepalDateOf(request.preferredFromUtc) > today ? nepalDateOf(request.preferredFromUtc) : today,
    max: request.preferredToUtc ? nepalDateOf(request.preferredToUtc) : addDays(today, maxValidDays),
  }
  const [terms, setTerms] = useState('')
  const [visit, setVisit] = useState<VisitTime>({ day: '', start: '10:00', end: '11:00' })
  const [problems, setProblems] = useState<{ terms?: string; day?: string; end?: string }>({})
  const [confirming, setConfirming] = useState(false)
  const sendKey = useRef(crypto.randomUUID())
  const send = useMutation({
    mutationFn: () => workApi.offerInspection(request.publicId, {
      termsText: terms.trim(), proposedSlotStartUtc: nepalMomentUtc(visit.day, visit.start), proposedSlotEndUtc: nepalMomentUtc(visit.day, visit.end),
    }, sendKey.current),
    onSuccess: onDone,
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) sendKey.current = crypto.randomUUID()
      if (isConflict(error)) onConflict()
    },
  })
  const check = () => {
    const found = { ...visitProblems(visit, t, window), ...(terms.trim() ? {} : { terms: t('errors.field.REQUIRED') }) }
    setProblems(found)
    if (Object.keys(found).length === 0) setConfirming(true)
  }
  return (
    <section className={styles.panel} aria-labelledby="inspect-title">
      <h2 id="inspect-title">{t('jobs.inspect.offer')}</h2>
      <p>{t('jobs.inspect.intro', { money: formatMoney(request.inspectionFee ?? 0, lang) })}</p>
      {send.isError && <Banner tone="danger">{jobErrorText(t, send.error)}</Banner>}
      <TextArea label={t('jobs.inspect.terms')} helper={t('jobs.inspect.termsHelper')} maxLength={1000} rows={3} value={terms}
        error={problems.terms} onChange={(e) => setTerms(e.target.value)} />
      <VisitTimeFields value={visit} onChange={setVisit} min={window.min} max={window.max} errors={problems} />
      {confirming ? (
        <ConfirmBox message={t('jobs.inspect.sendSure')} confirmLabel={t('jobs.inspect.send')} busy={send.isPending}
          onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <div className={styles.actions}>
          <Button onClick={check}>{t('jobs.inspect.send')}</Button>
          <Button variant="secondary" onClick={onCancel}>{t('common.back')}</Button>
        </div>
      )}
    </section>
  )
}

function DeclinePanel({ requestId, onDone, onCancel }: { requestId: string; onDone: () => Promise<void>; onCancel: () => void }) {
  const { t } = useTranslation()
  const [reason, setReason] = useState<ReasonValue>(noReason)
  const sendKey = useRef(crypto.randomUUID())
  const send = useMutation({
    mutationFn: () => workApi.decline(requestId, { reasonCode: reason.code || null, note: reason.note.trim() || null }, sendKey.current),
    onSuccess: onDone,
  })
  return (
    <section className={styles.panel} aria-labelledby="decline-title">
      <h2 id="decline-title">{t('jobs.request.notInterested')}</h2>
      <p className={styles.muted}>{t('jobs.request.declineIntro')}</p>
      {send.isError && <Banner tone="danger">{jobErrorText(t, send.error)}</Banner>}
      <ReasonPicker list="reason" codes={rejectReasons} value={reason} onChange={setReason} optional errors={{}} />
      <div className={styles.actions}>
        <Button onClick={() => send.mutate()} disabled={send.isPending}>{send.isPending ? t('common.sending') : t('jobs.request.declineSend')}</Button>
        <Button variant="secondary" onClick={onCancel} disabled={send.isPending}>{t('common.back')}</Button>
      </div>
    </section>
  )
}
