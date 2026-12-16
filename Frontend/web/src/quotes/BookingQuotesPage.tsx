import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { bookingsApi } from '../api/bookings'
import { ApiError } from '../api/client'
import { isMainPrice, isPending, quotesApi, type BookingQuoteThread, type RejectOutcome } from '../api/quotes'
import { Button } from '../components/Button'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, ChoiceGroup, TextArea } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatMoney } from '../format/format'
import { localDigits } from '../i18n'
import { QuoteChip, QuoteView, VersionHistory } from './QuoteParts'
import styles from './Quotes.module.css'

type Step = { quoteId: string; action: 'approve' } | { quoteId: string; action: 'reject' }

/**
 * C-17 on a booking: every price (after inspection, on-site, extra work) with its versions. The version waiting for
 * the customer can be approved, or turned down with a note; turning down the main price also asks whether to end
 * the job or ask for a new price (D-062).
 */
export function BookingQuotesPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [step, setStep] = useState<Step | null>(null)
  const [note, setNote] = useState('')
  const [outcome, setOutcome] = useState<RejectOutcome | ''>('')
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(crypto.randomUUID())

  const booking = useQuery({ queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId) })
  const quotes = useQuery({
    queryKey: ['booking-quotes', bookingId, lang], queryFn: () => quotesApi.bookingQuotes(bookingId),
    refetchInterval: online ? 20_000 : false,
  })

  const decide = useMutation({
    mutationFn: async ({ thread, action }: { thread: BookingQuoteThread; action: 'approve' | 'reject' }) => {
      const v = thread.latest
      if (action === 'approve') {
        await quotesApi.approve(thread.quoteId, v.versionNo, key.current)
        return { flash: { priceApproved: formatMoney(v.total, lang) } }
      }
      const result = await quotesApi.reject(thread.quoteId, v.versionNo, {
        note: note.trim() || undefined, outcome: isMainPrice(thread.purpose) ? (outcome as RejectOutcome) : undefined,
      }, key.current)
      return { flash: { priceRejected: result.outcomeText } }
    },
    onSuccess: async ({ flash }) => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['booking-quotes', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      void navigate(`/bookings/${bookingId}`, { replace: true, state: flash })
    },
    onError: (error) => {
      setStep(null)
      key.current = crypto.randomUUID()
      if (error instanceof ApiError && error.status === 409) {
        void quotes.refetch()
        return setProblem(t('bookingQuotes.changed'))
      }
      setProblem(errorText(t, error))
    },
  })

  if (booking.isPending || quotes.isPending) return <LoadingState />
  const loadError = booking.error ?? quotes.error
  if (loadError) return <ErrorState error={loadError} onRetry={() => { void booking.refetch(); void quotes.refetch() }} />
  const b = booking.data!
  const name = b.provider?.displayName ?? ''
  const threads = [...quotes.data!.items].sort((a, c) => Number(isPending(c.latest)) - Number(isPending(a.latest)))
  const current = quotes.data!.currentTotal

  function startReject(thread: BookingQuoteThread) {
    setProblem(null)
    setNote('')
    setOutcome('')
    setStep({ quoteId: thread.quoteId, action: 'reject' })
  }

  return (
    <>
      <p><Link to={`/bookings/${bookingId}`}>{t('bookingQuotes.back', { number: b.bookingNumber })}</Link></p>
      <h1>{t('bookingQuotes.title')}</h1>
      {problem && <Banner tone="danger">{problem}</Banner>}
      {threads.length === 0 && <EmptyState message={t('bookingQuotes.empty')} />}

      {threads.map((thread) => {
        const v = thread.latest
        const pending = isPending(v)
        const main = isMainPrice(thread.purpose)
        const here = step?.quoteId === thread.quoteId
        const previous = thread.versions.find((x) => x.versionNo === v.versionNo - 1)
        return (
          <section key={thread.quoteId} className={styles.card} aria-labelledby={`q-${thread.quoteId}`}>
            <div className={styles.header}>
              <h2 id={`q-${thread.quoteId}`}>{t('bookingQuotes.heading', { n: localDigits(v.versionNo, lang), name })}</h2>
              <span className={styles.tag}>{t(`quotePurpose.${thread.purpose}`)}</span>
              <QuoteChip version={v} />
            </div>
            {thread.purpose === 'ExtraWork' && current !== null && pending && (
              <p className={styles.progress}>{t('bookingQuotes.extraTotal', { now: formatMoney(current, lang), next: formatMoney(current + v.total, lang) })}</p>
            )}
            <QuoteView version={v} previous={previous} />
            {v.status === 'Submitted' && v.isExpired && <Banner tone="warning">{t('bookingQuotes.expired', { name })}</Banner>}

            {pending && !here && (
              <div className={formStyles.actions}>
                <Button onClick={() => { setProblem(null); setStep({ quoteId: thread.quoteId, action: 'approve' }) }} disabled={!online}>
                  {t('bookingQuotes.approve')}
                </Button>
                <Button variant="secondary" onClick={() => startReject(thread)} disabled={!online}>{t('bookingQuotes.reject')}</Button>
              </div>
            )}

            {here && step.action === 'approve' && (
              <ConfirmBox
                message={thread.purpose === 'ExtraWork'
                  ? t('bookingQuotes.sureExtra', { n: localDigits(v.versionNo, lang), money: formatMoney(v.total, lang) })
                  : t('bookingQuotes.sureApprove', { n: localDigits(v.versionNo, lang), money: formatMoney(v.total, lang) })}
                confirmLabel={t('bookingQuotes.approve')} busy={decide.isPending}
                onConfirm={() => decide.mutate({ thread, action: 'approve' })} onCancel={() => setStep(null)} />
            )}

            {here && step.action === 'reject' && (
              <div className={styles.card}>
                <TextArea label={t('bookingQuotes.rejectNote')} maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
                {main ? (
                  <ChoiceGroup legend={t('bookingQuotes.whatNext')} name="outcome" value={outcome}
                    onChange={(value) => setOutcome(value as RejectOutcome)}
                    options={[
                      { value: 'ask-new-price', label: t('bookingQuotes.askNewPrice') },
                      { value: 'end', label: t('bookingQuotes.endJob') },
                    ]} />
                ) : <p>{t('bookingQuotes.extraRejectNote', { name })}</p>}
                {main && outcome === 'end' && <p className={formStyles.helper}>{t('bookingQuotes.endNote')}</p>}
                <ConfirmBox danger
                  message={main
                    ? t(outcome === 'end' ? 'bookingQuotes.sureEnd' : outcome === 'ask-new-price' ? 'bookingQuotes.sureAskNew' : 'bookingQuotes.sureRejectMain', { name })
                    : t('bookingQuotes.sureRejectExtra', { name })}
                  confirmLabel={t('bookingQuotes.reject')} busy={decide.isPending}
                  onConfirm={() => (main && !outcome ? setProblem(t('bookingQuotes.chooseNext')) : decide.mutate({ thread, action: 'reject' }))}
                  onCancel={() => setStep(null)} />
              </div>
            )}

            {thread.versions.length > 1 && (
              <details className={styles.summary}>
                <summary>{t('quote.history')}</summary>
                <VersionHistory versions={thread.versions} />
              </details>
            )}
          </section>
        )
      })}
    </>
  )
}
