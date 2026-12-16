import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import type { PaymentMethod } from '../api/bookings'
import { ApiError } from '../api/client'
import { quotesApi, type ComparedQuote, type CompareSort, type InspectionOffer } from '../api/quotes'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, ChoiceGroup, SelectField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import { formatMoney, formatNumber } from '../format/format'
import { localDigits } from '../i18n'
import type { BadgeType } from '../api/catalog'
import { Badges, Rating } from '../providers/ProviderBits'
import { QuoteChip, QuoteView, VersionHistory } from './QuoteParts'
import styles from './Quotes.module.css'

type Choice = { kind: 'quote'; quote: ComparedQuote } | { kind: 'offer'; offer: InspectionOffer }

/** Conflicts the server can answer when a choice is no longer possible (C-16 validation). */
const goneCodes = ['QUOTE_EXPIRED', 'QUOTE_SUPERSEDED', 'QUOTE_NOT_AVAILABLE', 'OFFER_NOT_AVAILABLE', 'JOB_REQUEST_CLOSED',
  'INVALID_STATE_TRANSITION']

/**
 * C-16 Compare responses: quotes side by side (one column each, scrolls sideways on phones), inspection offers, and
 * choosing one. Choosing a quote counts as approving it once the provider confirms the time (FR-QUO-013).
 */
export function ComparePage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { requestId = '' } = useParams()
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [sort, setSort] = useState<CompareSort>('total:asc')
  const [choice, setChoice] = useState<Choice | null>(null)
  const [payment, setPayment] = useState<PaymentMethod | ''>('')
  const [problem, setProblem] = useState<string | null>(null)
  const [openQuote, setOpenQuote] = useState<string | null>(null)
  const key = useRef(crypto.randomUUID())

  const request = useQuery({ queryKey: ['job-request', requestId, lang], queryFn: () => quotesApi.get(requestId) })
  const compared = useQuery({ queryKey: ['job-request-quotes', requestId, sort, lang], queryFn: () => quotesApi.compare(requestId, sort) })

  const choose = useMutation({
    mutationFn: (c: Choice) => c.kind === 'quote'
      ? quotesApi.selectQuote(requestId, c.quote.quoteId, { versionNo: c.quote.latest.versionNo, paymentMethod: payment as PaymentMethod }, key.current)
      : quotesApi.selectInspection(requestId, c.offer.offerId, { paymentMethod: payment as PaymentMethod }, key.current),
    onSuccess: async (booking, c) => {
      await queryClient.invalidateQueries({ queryKey: ['job-request', requestId] })
      void queryClient.invalidateQueries({ queryKey: ['job-requests'] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      const name = c.kind === 'quote' ? c.quote.provider.displayName : c.offer.provider.displayName
      void navigate(`/bookings/${booking.publicId}`, { replace: true, state: { sentTo: name } })
    },
    onError: (error) => {
      setChoice(null)
      key.current = crypto.randomUUID()
      if (error instanceof ApiError && error.code && goneCodes.includes(error.code)) {
        void request.refetch()
        void compared.refetch()
        return setProblem(t('compare.gone'))
      }
      setProblem(errorText(t, error))
    },
  })

  if (request.isPending || compared.isPending) return <LoadingState />
  const loadError = request.error ?? compared.error
  if (loadError) return <ErrorState error={loadError} onRetry={() => { void request.refetch(); void compared.refetch() }} />
  const r = request.data!
  const quotes = compared.data!.items
  const offers = r.inspectionOffers.filter((o) => o.status === 'Offered')
  const canQuote = r.allowedActions.includes('select-quote')
  const canInspect = r.allowedActions.includes('select-inspection')
  const money = (n: number) => formatMoney(n, lang)
  const back = <Link to={`/quotes/${requestId}`}>{t('compare.back')}</Link>

  if (quotes.length === 0 && offers.length === 0) {
    return <EmptyState message={t('compare.empty')} action={<Link className={buttonClass()} to={`/quotes/${requestId}`}>{t('compare.back')}</Link>} />
  }

  function ask(c: Choice) {
    if (!payment) return setProblem(t('confirm.choosePayment'))
    setProblem(null)
    setChoice(c)
  }

  const rows: { label: string; cell: (q: ComparedQuote) => ReactNode; strong?: boolean }[] = [
    { label: t('compare.total'), cell: (q) => money(q.latest.total), strong: true },
    { label: t('quoteItem.Labour'), cell: (q) => money(q.latest.subtotalsByType.labour) },
    { label: t('quoteItem.Materials'), cell: (q) => money(q.latest.subtotalsByType.materials) },
    { label: t('quoteItem.Travel'), cell: (q) => money(q.latest.subtotalsByType.travel) },
    { label: t('quoteItem.Other'), cell: (q) => money(q.latest.subtotalsByType.other) },
    { label: t('quote.discount'), cell: (q) => (q.latest.discount > 0 ? `− ${money(q.latest.discount)}` : '—') },
    { label: t('quote.duration'), cell: (q) => q.latest.estimatedDuration ?? '—' },
    { label: t('quote.proposedTime'), cell: (q) => (q.latest.proposedSlotStartUtc ? formatDayTime(q.latest.proposedSlotStartUtc, lang) : '—') },
    { label: t('quote.validUntil'), cell: (q) => <>{formatDayTime(q.latest.validUntilUtc, lang)} {q.latest.isExpired && <QuoteChip version={q.latest} />}</> },
    {
      label: t('compare.versionRow'), cell: (q) => q.latest.versionNo > 1
        ? t('compare.changedFrom', { n: localDigits(q.latest.versionNo, lang), prev: localDigits(q.latest.versionNo - 1, lang) })
        : t('quote.version', { n: localDigits(1, lang) }),
    },
  ]

  return (
    <>
      <p>{back}</p>
      <h1>{t('compare.title', { count: quotes.length + offers.length, n: localDigits(quotes.length + offers.length, lang) })}</h1>
      {problem && <Banner tone="danger">{problem}</Banner>}

      {quotes.length > 0 && (
        <section aria-labelledby="compare-quotes">
          <div className={styles.header}>
            <h2 id="compare-quotes">{t('request.quotes')}</h2>
            <SelectField label={t('compare.sort')} value={sort} onChange={(e) => setSort(e.target.value as CompareSort)}>
              <option value="total:asc">{t('compare.sortTotal')}</option>
              <option value="rating:desc">{t('compare.sortRating')}</option>
            </SelectField>
          </div>
          <div className={styles.compareWrap}>
            <table className={styles.compare}>
              <thead>
                <tr>
                  <th scope="row">{t('compare.provider')}</th>
                  {quotes.map((q) => (
                    <td key={q.quoteId}>
                      <Link to={`/providers/${q.provider.publicId}`}><strong>{q.provider.displayName}</strong></Link><br />
                      <span className={styles.muted}>
                        {t(`providers.${q.provider.type === 'Company' ? 'company' : 'individual'}`)} ·{' '}
                        <Rating average={q.provider.ratingAverage} count={q.provider.ratingCount} isNew={q.provider.ratingCount < 3} /> ·{' '}
                        {t('provider.jobs', { count: q.provider.completedJobCount, n: formatNumber(q.provider.completedJobCount, lang) })}
                      </span>
                      <Badges badges={q.provider.labels.map((l) => ({ badge: l as BadgeType }))} />
                    </td>
                  ))}
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.label} className={row.strong ? styles.totalRow : undefined}>
                    <th scope="row">{row.label}</th>
                    {quotes.map((q) => <td key={q.quoteId}>{row.cell(q)}</td>)}
                  </tr>
                ))}
                <tr>
                  <th scope="row"><span className="visually-hidden">{t('compare.actions')}</span></th>
                  {quotes.map((q) => (
                    <td key={q.quoteId}>
                      <Button variant="secondary" onClick={() => setOpenQuote(openQuote === q.quoteId ? null : q.quoteId)}
                        aria-expanded={openQuote === q.quoteId}>
                        {openQuote === q.quoteId ? t('compare.hideQuote') : t('compare.viewQuote')}
                      </Button>
                      {canQuote && (
                        <>
                          <Button onClick={() => ask({ kind: 'quote', quote: q })}
                            disabled={!online || q.latest.isExpired || q.latest.status !== 'Submitted'}>
                            {t('compare.choose')}
                          </Button>
                          {q.latest.isExpired && <p className={formStyles.helper}>{t('compare.expired')}</p>}
                        </>
                      )}
                    </td>
                  ))}
                </tr>
              </tbody>
            </table>
          </div>
          {quotes.filter((q) => q.quoteId === openQuote).map((q) => (
            <section key={q.quoteId} className={styles.card} aria-label={t('compare.fullQuote', { name: q.provider.displayName })}>
              <h3>{t('compare.fullQuote', { name: q.provider.displayName })}</h3>
              <QuoteView version={q.latest} previous={q.versions.find((v) => v.versionNo === q.latest.versionNo - 1)} />
              {q.versions.length > 1 && <><h4>{t('quote.history')}</h4><VersionHistory versions={q.versions} /></>}
            </section>
          ))}
        </section>
      )}

      {offers.length > 0 && (
        <section aria-labelledby="compare-offers">
          <h2 id="compare-offers">{t('request.offers')}</h2>
          <ul className={styles.list}>
            {offers.map((o) => (
              <li key={o.offerId} className={`${styles.card} ${styles.offer}`}>
                <strong>{o.provider.displayName}</strong>
                <span className={styles.money}>{t('request.inspectionFee', { money: money(o.fee) })}</span>
                <span>{t('compare.visitAt', { when: formatDayTime(o.proposedSlotStartUtc, lang) })}</span>
                <span style={{ whiteSpace: 'pre-line' }}>{o.termsText}</span>
                <span className={styles.muted}>{t('compare.inspectSteps', { name: o.provider.displayName })}</span>
                {canInspect && (
                  <Button variant="secondary" onClick={() => ask({ kind: 'offer', offer: o })} disabled={!online}>
                    {t('compare.chooseInspection')}
                  </Button>
                )}
              </li>
            ))}
          </ul>
        </section>
      )}

      {(canQuote || canInspect) && (
        <section className={styles.card}>
          <ChoiceGroup legend={t('confirm.payment')} name="payment" value={payment}
            onChange={(v) => setPayment(v as PaymentMethod)}
            options={[{ value: 'Cash', label: t('confirm.cash') }, { value: 'Online', label: t('confirm.online') }]} />
          <p className={formStyles.helper}>{t('confirm.paymentHelper')}</p>
          <p>{t('compare.note')}</p>
        </section>
      )}

      {choice && (
        <ConfirmBox
          message={choice.kind === 'quote'
            ? t('compare.sureQuote', { name: choice.quote.provider.displayName, n: localDigits(choice.quote.latest.versionNo, lang), money: money(choice.quote.latest.total) })
            : t('compare.sureInspection', { name: choice.offer.provider.displayName, money: money(choice.offer.fee) })}
          confirmLabel={choice.kind === 'quote' ? t('compare.choose') : t('compare.chooseInspection')}
          busy={choose.isPending} onConfirm={() => choose.mutate(choice)} onCancel={() => setChoice(null)} />
      )}
      {!online && <p className={formStyles.helper}>{t('service.offline')}</p>}
    </>
  )
}
