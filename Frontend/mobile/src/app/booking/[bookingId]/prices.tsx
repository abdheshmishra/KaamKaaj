import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { bookingsApi } from '../../../api/bookings'
import { ApiError, newIdempotencyKey } from '../../../api/client'
import { isMainPrice, isPending, quotesApi, type BookingQuoteThread, type RejectOutcome } from '../../../api/quotes'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { ChoiceList } from '../../../components/Choice'
import { ConfirmBox } from '../../../components/ConfirmBox'
import { Tag } from '../../../components/ReviewParts'
import { Screen } from '../../../components/Screen'
import { Section } from '../../../components/Section'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../../components/States'
import { TextField } from '../../../components/TextField'
import { localDigits } from '../../../i18n'
import { errorText } from '../../../lib/errorText'
import { bookingFlashKey, flash, type BookingFlash } from '../../../lib/flash'
import { formatMoney } from '../../../lib/format'
import { useOnline } from '../../../lib/useOnline'
import { QuoteChip, QuoteView, VersionHistory } from '../../../quotes/quoteParts'
import { space } from '../../../theme'

type Step = { quoteId: string; action: 'approve' | 'reject' }

export default function BookingPricesScreen() {
  return <SignedInOnly><BookingPrices /></SignedInOnly>
}

/**
 * C-17 on a booking: every price (after inspection, on-site, extra work) with its versions. The version waiting for
 * the customer can be approved, or turned down with a note; turning down the main price also asks whether to end
 * the job or ask for a new price (D-062).
 */
function BookingPrices() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [step, setStep] = useState<Step | null>(null)
  const [note, setNote] = useState('')
  const [outcome, setOutcome] = useState<RejectOutcome | ''>('')
  const [problem, setProblem] = useState<string | null>(null)
  const [history, setHistory] = useState<string | null>(null)
  const key = useRef(newIdempotencyKey())

  const booking = useQuery({ queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId) })
  const quotes = useQuery({
    queryKey: ['booking-quotes', bookingId, lang], queryFn: () => quotesApi.bookingQuotes(bookingId),
    refetchInterval: online ? 20_000 : false,
  })

  const decide = useMutation({
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: async ({ thread, action }: { thread: BookingQuoteThread; action: 'approve' | 'reject' }): Promise<BookingFlash> => {
      const v = thread.latest
      if (action === 'approve') {
        await quotesApi.approve(thread.quoteId, v.versionNo, key.current)
        return { priceApproved: formatMoney(v.total, lang) }
      }
      const result = await quotesApi.reject(thread.quoteId, v.versionNo, {
        note: note.trim() || undefined, outcome: isMainPrice(thread.purpose) ? (outcome as RejectOutcome) : undefined,
      }, key.current)
      return { priceRejected: result.outcomeText }
    },
    onSuccess: async (message) => {
      await queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['booking-timeline', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['booking-quotes', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      flash.set(bookingFlashKey(bookingId), message)
      router.back()
    },
    onError: (error) => {
      setStep(null)
      key.current = newIdempotencyKey()
      if (error instanceof ApiError && error.status === 409) {
        void quotes.refetch()
        return setProblem(t('bookingQuotes.changed'))
      }
      setProblem(errorText(t, error))
    },
  })

  if (booking.isPending || quotes.isPending) return <Screen back><LoadingState /></Screen>
  const loadError = booking.error ?? quotes.error
  if (loadError) return <Screen back><ErrorState error={loadError} onRetry={() => { void booking.refetch(); void quotes.refetch() }} /></Screen>
  const b = booking.data!
  const name = b.provider.displayName
  const threads = [...quotes.data!.items].sort((a, c) => Number(isPending(c.latest)) - Number(isPending(a.latest)))
  const current = quotes.data!.currentTotal

  function start(thread: BookingQuoteThread, action: 'approve' | 'reject') {
    setProblem(null)
    setNote('')
    setOutcome('')
    setStep({ quoteId: thread.quoteId, action })
  }

  return (
    <Screen back title={t('bookingQuotes.title')}>
      <AppText tone="muted">{t('detail.title', { number: b.bookingNumber })}</AppText>
      {problem && <Banner tone="danger">{problem}</Banner>}
      {threads.length === 0 && <EmptyState message={t('bookingQuotes.empty')} />}

      {threads.map((thread) => {
        const v = thread.latest
        const pending = isPending(v)
        const main = isMainPrice(thread.purpose)
        const here = step?.quoteId === thread.quoteId
        const previous = thread.versions.find((x) => x.versionNo === v.versionNo - 1)
        return (
          <Section key={thread.quoteId} title={t('bookingQuotes.heading', { n: localDigits(v.versionNo, lang), name })}>
            <View style={styles.tags}>
              <Tag>{t(`quotePurpose.${thread.purpose}`)}</Tag>
              <QuoteChip version={v} />
            </View>
            {thread.purpose === 'ExtraWork' && current !== null && pending && (
              <AppText>{t('bookingQuotes.extraTotal', { now: formatMoney(current, lang), next: formatMoney(current + v.total, lang) })}</AppText>
            )}
            <QuoteView version={v} previous={previous} />
            {v.status === 'Submitted' && v.isExpired && <Banner tone="warning">{t('bookingQuotes.expired', { name })}</Banner>}

            {pending && !here && (
              <>
                <Button label={t('bookingQuotes.approve')} onPress={() => start(thread, 'approve')} disabled={!online} testID="approve-price" />
                <Button variant="secondary" label={t('bookingQuotes.reject')} onPress={() => start(thread, 'reject')} disabled={!online} testID="reject-price" />
              </>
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
              <View style={{ gap: space[3] }}>
                <TextField label={t('bookingQuotes.rejectNote')} maxLength={500} multiline value={note} onChangeText={setNote} />
                {main
                  ? <ChoiceList label={t('bookingQuotes.whatNext')} value={outcome} onChange={(v2) => setOutcome(v2 as RejectOutcome)} testID="outcome"
                      options={[{ value: 'ask-new-price', label: t('bookingQuotes.askNewPrice') }, { value: 'end', label: t('bookingQuotes.endJob') }]} />
                  : <AppText>{t('bookingQuotes.extraRejectNote', { name })}</AppText>}
                {main && outcome === 'end' && <AppText variant="small" tone="muted">{t('bookingQuotes.endNote')}</AppText>}
                <ConfirmBox danger
                  message={main
                    ? t(outcome === 'end' ? 'bookingQuotes.sureEnd' : outcome === 'ask-new-price' ? 'bookingQuotes.sureAskNew' : 'bookingQuotes.sureRejectMain', { name })
                    : t('bookingQuotes.sureRejectExtra', { name })}
                  confirmLabel={t('bookingQuotes.reject')} busy={decide.isPending}
                  onConfirm={() => (main && !outcome ? setProblem(t('bookingQuotes.chooseNext')) : decide.mutate({ thread, action: 'reject' }))}
                  onCancel={() => setStep(null)} />
              </View>
            )}

            {thread.versions.length > 1 && (
              <>
                <Button variant="link" label={`${history === thread.quoteId ? '▾' : '▸'} ${t('quote.history')}`}
                  onPress={() => setHistory(history === thread.quoteId ? null : thread.quoteId)} />
                {history === thread.quoteId && <VersionHistory versions={thread.versions} />}
              </>
            )}
          </Section>
        )
      })}
    </Screen>
  )
}

const styles = StyleSheet.create({
  tags: { flexDirection: 'row', flexWrap: 'wrap', gap: space[2] },
})
