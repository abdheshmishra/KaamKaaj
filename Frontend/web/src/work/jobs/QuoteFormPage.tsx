import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { ApiError } from '../../api/client'
import { quotesApi, type QuoteVersion } from '../../api/quotes'
import { workApi, type BookingQuotePurpose, type QuoteInput } from '../../api/work'
import { Button } from '../../components/Button'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner } from '../../components/Form'
import { ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { addDays, formatMoney, nepalDateOf, nepalToday } from '../../format/format'
import { localDigits } from '../../i18n'
import { QuoteView } from '../../quotes/QuoteParts'
import { jobKey, jobQuotesKey, requestKey } from '../queryKeys'
import { jobErrorText } from './jobErrorText'
import { QuoteForm } from './QuoteForm'
import { draftProblems, draftToInput, draftTotals, maxValidDays, startDraft, type QuoteDraft } from './quoteDraft'
import styles from './Jobs.module.css'
import { useWorkJob } from './useWorkJob'

/** What the page is pricing, worked out from the request or booking. */
interface Target {
  heading: string
  context: string
  /** The version being changed, if this is a new version of an existing price. */
  current: QuoteVersion | null
  visitWindow: { min: string; max: string } | null
  back: string
  send: (input: QuoteInput, key: string) => Promise<QuoteVersion>
}

/** P-12 for a quote request: the first price (with a proposed visit time) or a new version of it. */
export function RequestQuotePage() {
  const { t, i18n } = useTranslation()
  const { requestId = '' } = useParams()
  const request = useQuery({ queryKey: [...requestKey(requestId), i18n.language], queryFn: () => workApi.request(requestId) })
  if (request.isPending) return <LoadingState />
  if (request.isError) return <ErrorState error={request.error} onRetry={() => void request.refetch()} />
  const r = request.data
  const back = `/work/requests/${requestId}`
  const current = r.myResponse.quote
  const revising = current !== null && r.allowedActions.includes('revise-quote')
  if (!revising && !r.allowedActions.includes('submit-quote')) return <NotNow back={back} />
  const today = nepalToday()
  const target: Target = {
    heading: revising ? t('jobs.quote.reviseTitle', { n: localDigits(current.versionNo + 1, i18n.language) }) : t('jobs.quote.newTitle'),
    context: `${r.service.name} · ${t('work.area', { municipality: r.area.municipality, ward: r.area.wardNo })}${r.customer.firstName ? ` · ${r.customer.firstName}` : ''}`,
    current: revising ? current : null,
    visitWindow: {
      min: r.preferredFromUtc && nepalDateOf(r.preferredFromUtc) > today ? nepalDateOf(r.preferredFromUtc) : today,
      max: r.preferredToUtc ? nepalDateOf(r.preferredToUtc) : addDays(today, maxValidDays),
    },
    back,
    send: async (input, key) => (revising ? (await workApi.reviseQuote(current.quoteId, input, key)).quote : workApi.sendQuote(requestId, input, key)),
  }
  return <QuotePageBody target={target} refresh={requestKey(requestId)} />
}

/** Which price a booking takes at its current step (server BookingQuoteService). */
const purposeFor: Partial<Record<string, BookingQuotePurpose>> = { Inspection: 'AfterInspection', Arrived: 'Initial', InProgress: 'ExtraWork' }

/** P-12 on a booking: the price after inspecting, the on-site price, extra work, or a new version of one (`?quote=`). */
export function BookingPricePage() {
  const { t, i18n } = useTranslation()
  const { bookingId = '' } = useParams()
  const [params] = useSearchParams()
  const job = useWorkJob(bookingId, i18n.language)
  const prices = useQuery({ queryKey: jobQuotesKey(bookingId), queryFn: () => quotesApi.bookingQuotes(bookingId) })
  if (job.isPending || prices.isPending) return <LoadingState />
  if (job.isError) return <ErrorState error={job.error} onRetry={() => void job.refetch()} />
  if (prices.isError) return <ErrorState error={prices.error} onRetry={() => void prices.refetch()} />
  const b = job.data
  const back = `/work/jobs/${bookingId}`
  const thread = prices.data.items.find((q) => q.quoteId === params.get('quote'))
  const purpose = purposeFor[b.status]
  // The on-site price (Arrived) isn't in allowedActions: the server checks the job is "starting from".
  if (!thread && (!purpose || (b.status !== 'Arrived' && !b.allowedActions.includes('submit-quote')))) return <NotNow back={back} />
  const lang = i18n.language
  // A new extra-work price answers the member's oldest open note, so it leaves the admin's to-do list.
  const flag = !thread && purpose === 'ExtraWork' ? b.openExtraWorkFlags?.[0] : undefined
  const target: Target = {
    heading: thread
      ? t('jobs.quote.reviseTitle', { n: localDigits(thread.latest.versionNo + 1, lang) })
      : t(`jobs.quote.bookingTitle.${purpose}`),
    context: `${b.service.name} · ${b.bookingNumber}${b.customer.firstName ? ` · ${b.customer.firstName}` : ''}${flag ? ` — ${t('jobs.flags.line', { name: flag.flaggedBy ?? t('jobs.flags.member'), note: flag.note })}` : ''}`,
    current: thread?.latest ?? null,
    visitWindow: null,
    back,
    send: async (input, key) => (thread
      ? (await workApi.reviseQuote(thread.quoteId, input, key)).quote
      : (await workApi.sendBookingQuote(bookingId, { ...input, purpose: purpose!, ...(flag ? { extraWorkFlagId: flag.flagId } : {}) }, key)).quote),
  }
  return <QuotePageBody target={target} refresh={jobKey(bookingId)} />
}

function NotNow({ back }: { back: string }) {
  const { t } = useTranslation()
  return (
    <>
      <p className={styles.backLink}><Link to={back}>{t('jobs.back')}</Link></p>
      <Banner tone="info">{t('jobs.quote.notNow')}</Banner>
    </>
  )
}

function QuotePageBody({ target, refresh }: { target: Target; refresh: readonly unknown[] }) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [draft, setDraft] = useState<QuoteDraft>(() => startDraft(target.current))
  const [problems, setProblems] = useState<Record<string, string>>({})
  const [confirming, setConfirming] = useState(false)
  const sendKey = useRef(crypto.randomUUID())
  const versionNo = (target.current?.versionNo ?? 0) + 1

  const send = useMutation({
    mutationFn: () => target.send(draftToInput(draft, target.visitWindow !== null), sendKey.current),
    onSuccess: async (version) => {
      await queryClient.invalidateQueries({ queryKey: refresh })
      void queryClient.invalidateQueries({ queryKey: ['work', 'jobs'] })
      void navigate(target.back, { state: { sent: version.versionNo } })
    },
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) {
        // The server turned this one down, so a corrected price is a new request. After a network error the same
        // key is kept: if the first try did arrive, the server answers it again instead of sending twice.
        sendKey.current = crypto.randomUUID()
        setProblems(Object.fromEntries(Object.entries(error.fieldErrors).map(([field, codes]) =>
          [field, t(`errors.field.${codes[0]}`, { defaultValue: t('errors.field.INVALID_VALUE') })])))
      }
    },
  })

  const check = () => {
    const found = draftProblems(draft, t, target.visitWindow)
    setProblems(found)
    if (Object.keys(found).length === 0) setConfirming(true)
  }
  const total = Math.max(0, draftTotals(draft).total)

  return (
    <>
      <p className={styles.backLink}><Link to={target.back}>{t('jobs.back')}</Link></p>
      <h1>{target.heading}</h1>
      <p className={styles.muted}>{target.context}</p>
      {target.current && (
        <details className={styles.card}>
          <summary>{t('jobs.quote.currentVersion', { n: localDigits(target.current.versionNo, lang), money: formatMoney(target.current.total, lang) })}</summary>
          <QuoteView version={target.current} />
        </details>
      )}
      {send.isError && <Banner tone="danger">{jobErrorText(t, send.error)}</Banner>}
      {Object.keys(problems).length > 0 && !send.isError && <Banner tone="danger">{t('apply.error.checkFields')}</Banner>}
      <form className={styles.form} noValidate onSubmit={(e) => { e.preventDefault(); check() }}>
        <QuoteForm draft={draft} onChange={setDraft} problems={problems} visitWindow={target.visitWindow} />
        {confirming ? (
          <ConfirmBox busy={send.isPending} confirmLabel={t('jobs.quote.send')}
            message={t('jobs.quote.sendSure', { n: localDigits(versionNo, lang), money: formatMoney(total, lang) })}
            onConfirm={() => send.mutate()} onCancel={() => setConfirming(false)} />
        ) : (
          <div className={styles.actions}>
            <Button type="submit" disabled={!online}>{t('jobs.quote.send')}</Button>
            {!online && <p className={styles.muted}>{t('jobs.needsInternet')}</p>}
          </div>
        )}
      </form>
    </>
  )
}
