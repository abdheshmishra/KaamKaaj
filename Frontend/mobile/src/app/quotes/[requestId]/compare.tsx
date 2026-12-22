import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import type { PaymentMethod } from '../../../api/bookings'
import type { BadgeType } from '../../../api/catalog'
import { ApiError, newIdempotencyKey } from '../../../api/client'
import { quotesApi, type ComparedQuote, type CompareSort, type InspectionOffer } from '../../../api/quotes'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { Card } from '../../../components/Card'
import { ChoiceList } from '../../../components/Choice'
import { ConfirmBox } from '../../../components/ConfirmBox'
import { Badges, Rating } from '../../../components/ProviderBits'
import { Screen } from '../../../components/Screen'
import { Section } from '../../../components/Section'
import { Segments } from '../../../components/Segments'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../../components/States'
import { localDigits } from '../../../i18n'
import { errorText } from '../../../lib/errorText'
import { bookingFlashKey, flash } from '../../../lib/flash'
import { formatDayTime, formatMoney, formatNumber } from '../../../lib/format'
import { useOnline } from '../../../lib/useOnline'
import { QuoteChip, QuoteView, VersionHistory } from '../../../quotes/quoteParts'
import { color, space } from '../../../theme'

type Choice = { kind: 'quote'; quote: ComparedQuote } | { kind: 'offer'; offer: InspectionOffer }

/** Conflicts the server can answer when a choice is no longer possible (C-16 validation). */
const goneCodes = ['QUOTE_EXPIRED', 'QUOTE_SUPERSEDED', 'QUOTE_NOT_AVAILABLE', 'OFFER_NOT_AVAILABLE', 'JOB_REQUEST_CLOSED',
  'INVALID_STATE_TRANSITION']

export default function CompareScreen() {
  return <SignedInOnly><Compare /></SignedInOnly>
}

/**
 * C-16 Compare responses: one card per quote with the same rows in the same order (the website's side-by-side table,
 * stacked for a phone), inspection offers, then payment and choosing one. Choosing a quote counts as approving it
 * once the provider confirms the time (FR-QUO-013).
 */
function Compare() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { requestId } = useLocalSearchParams<{ requestId: string }>()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [sort, setSort] = useState<CompareSort>('total:asc')
  const [choice, setChoice] = useState<Choice | null>(null)
  const [payment, setPayment] = useState<PaymentMethod | ''>('')
  const [problem, setProblem] = useState<string | null>(null)
  const [openQuote, setOpenQuote] = useState<string | null>(null)
  const key = useRef(newIdempotencyKey())

  const request = useQuery({ queryKey: ['job-request', requestId, lang], queryFn: () => quotesApi.get(requestId) })
  const compared = useQuery({ queryKey: ['job-request-quotes', requestId, sort, lang], queryFn: () => quotesApi.compare(requestId, sort) })

  const choose = useMutation({
    meta: { blocking: 'mobile.busy.sendingBooking' },
    mutationFn: (c: Choice) => c.kind === 'quote'
      ? quotesApi.selectQuote(requestId, c.quote.quoteId, { versionNo: c.quote.latest.versionNo, paymentMethod: payment as PaymentMethod }, key.current)
      : quotesApi.selectInspection(requestId, c.offer.offerId, { paymentMethod: payment as PaymentMethod }, key.current),
    onSuccess: async (booking, c) => {
      await queryClient.invalidateQueries({ queryKey: ['job-request', requestId] })
      void queryClient.invalidateQueries({ queryKey: ['job-requests'] })
      void queryClient.invalidateQueries({ queryKey: ['bookings'] })
      flash.set(bookingFlashKey(booking.publicId), { sentTo: c.kind === 'quote' ? c.quote.provider.displayName : c.offer.provider.displayName })
      router.replace(`/booking/${booking.publicId}`)
    },
    onError: (error) => {
      setChoice(null)
      key.current = newIdempotencyKey()
      if (error instanceof ApiError && goneCodes.includes(error.code)) {
        void request.refetch()
        void compared.refetch()
        return setProblem(t('compare.gone'))
      }
      setProblem(errorText(t, error))
    },
  })

  if (request.isPending || compared.isPending) return <Screen back><LoadingState /></Screen>
  const loadError = request.error ?? compared.error
  if (loadError) {
    return <Screen back><ErrorState error={loadError} onRetry={() => { void request.refetch(); void compared.refetch() }} /></Screen>
  }
  const r = request.data!
  const quotes = compared.data!.items
  const offers = r.inspectionOffers.filter((o) => o.status === 'Offered')
  const canQuote = r.allowedActions.includes('select-quote')
  const canInspect = r.allowedActions.includes('select-inspection')
  const money = (n: number) => formatMoney(n, lang)

  if (quotes.length === 0 && offers.length === 0) {
    return <Screen back><EmptyState message={t('compare.empty')} action={{ label: t('compare.back'), onPress: () => router.back() }} /></Screen>
  }

  function ask(c: Choice) {
    if (!payment) return setProblem(t('confirm.choosePayment'))
    setProblem(null)
    setChoice(c)
  }

  const rows: { label: string; value: (q: ComparedQuote) => string }[] = [
    { label: t('quoteItem.Labour'), value: (q) => money(q.latest.subtotalsByType.labour) },
    { label: t('quoteItem.Materials'), value: (q) => money(q.latest.subtotalsByType.materials) },
    { label: t('quoteItem.Travel'), value: (q) => money(q.latest.subtotalsByType.travel) },
    { label: t('quoteItem.Other'), value: (q) => money(q.latest.subtotalsByType.other) },
    { label: t('quote.discount'), value: (q) => (q.latest.discount > 0 ? `− ${money(q.latest.discount)}` : '—') },
    { label: t('quote.duration'), value: (q) => q.latest.estimatedDuration ?? '—' },
    { label: t('quote.proposedTime'), value: (q) => (q.latest.proposedSlotStartUtc ? formatDayTime(q.latest.proposedSlotStartUtc, lang) : '—') },
    { label: t('quote.validUntil'), value: (q) => formatDayTime(q.latest.validUntilUtc, lang) },
    {
      label: t('compare.versionRow'), value: (q) => q.latest.versionNo > 1
        ? t('compare.changedFrom', { n: localDigits(q.latest.versionNo, lang), prev: localDigits(q.latest.versionNo - 1, lang) })
        : t('quote.version', { n: localDigits(1, lang) }),
    },
  ]

  return (
    <Screen back title={t('compare.title', { count: quotes.length + offers.length, n: localDigits(quotes.length + offers.length, lang) })}
      footer={choice
        ? <ConfirmBox
            message={choice.kind === 'quote'
              ? t('compare.sureQuote', { name: choice.quote.provider.displayName, n: localDigits(choice.quote.latest.versionNo, lang), money: money(choice.quote.latest.total) })
              : t('compare.sureInspection', { name: choice.offer.provider.displayName, money: money(choice.offer.fee) })}
            confirmLabel={choice.kind === 'quote' ? t('compare.choose') : t('compare.chooseInspection')}
            busy={choose.isPending} onConfirm={() => choose.mutate(choice)} onCancel={() => setChoice(null)} />
        : undefined}>
      {problem && <Banner tone="danger">{problem}</Banner>}

      {(canQuote || canInspect) && (
        <Section title={t('confirm.payment')}>
          <ChoiceList hideLabel label={t('confirm.payment')} value={payment} onChange={(v) => setPayment(v as PaymentMethod)} testID="payment"
            options={[{ value: 'Cash', label: t('confirm.cash') }, { value: 'Online', label: t('confirm.online') }]} />
          <AppText variant="small" tone="muted">{t('confirm.paymentHelper')}</AppText>
          <AppText>{t('compare.note')}</AppText>
        </Section>
      )}

      {quotes.length > 0 && (
        <>
          <AppText variant="h2">{t('request.quotes')}</AppText>
          {quotes.length > 1 && (
            <Segments label={t('compare.sort')} value={sort} onChange={setSort}
              options={[{ value: 'total:asc', label: t('compare.sortTotal') }, { value: 'rating:desc', label: t('compare.sortRating') }]} />
          )}
          {quotes.map((q) => {
            const isOpen = openQuote === q.quoteId
            return (
              <Card key={q.quoteId} testID={`quote-${q.provider.displayName}`}>
                <Button variant="link" label={q.provider.displayName} onPress={() => router.push(`/provider/${q.provider.publicId}`)} />
                <View style={styles.meta}>
                  <AppText variant="small" tone="muted">{t(`providers.${q.provider.type === 'Company' ? 'company' : 'individual'}`)}</AppText>
                  <Rating average={q.provider.ratingAverage} count={q.provider.ratingCount} isNew={q.provider.ratingCount < 3} />
                  <AppText variant="small" tone="muted">
                    {t('provider.jobs', { count: q.provider.completedJobCount, n: formatNumber(q.provider.completedJobCount, lang) })}
                  </AppText>
                </View>
                <Badges badges={q.provider.labels.map((l) => ({ badge: l as BadgeType }))} />
                <View style={[styles.row, styles.totalRow]}>
                  <AppText variant="bodyStrong">{t('compare.total')}</AppText>
                  <AppText variant="h2">{money(q.latest.total)}</AppText>
                </View>
                {rows.map((row) => (
                  <View key={row.label} style={styles.row}>
                    <AppText variant="small" tone="muted">{row.label}</AppText>
                    <AppText variant="small" style={styles.value}>{row.value(q)}</AppText>
                  </View>
                ))}
                {q.latest.isExpired && <QuoteChip version={q.latest} />}
                <Button variant="secondary" label={isOpen ? t('compare.hideQuote') : t('compare.viewQuote')}
                  onPress={() => setOpenQuote(isOpen ? null : q.quoteId)} />
                {isOpen && (
                  <>
                    <QuoteView version={q.latest} previous={q.versions.find((v) => v.versionNo === q.latest.versionNo - 1)} />
                    {q.versions.length > 1 && <VersionHistory versions={q.versions} />}
                  </>
                )}
                {canQuote && (
                  <>
                    <Button label={t('compare.choose')} onPress={() => ask({ kind: 'quote', quote: q })} testID="choose-quote"
                      disabled={!online || q.latest.isExpired || q.latest.status !== 'Submitted'} />
                    {q.latest.isExpired && <AppText variant="small" tone="muted">{t('compare.expired')}</AppText>}
                  </>
                )}
              </Card>
            )
          })}
        </>
      )}

      {offers.length > 0 && (
        <>
          <AppText variant="h2">{t('request.offers')}</AppText>
          {offers.map((o) => (
            <Card key={o.offerId}>
              <AppText variant="bodyStrong">{o.provider.displayName}</AppText>
              <AppText variant="bodyStrong" tone="primary">{t('request.inspectionFee', { money: money(o.fee) })}</AppText>
              <AppText>{t('compare.visitAt', { when: formatDayTime(o.proposedSlotStartUtc, lang) })}</AppText>
              <AppText>{o.termsText}</AppText>
              <AppText variant="small" tone="muted">{t('compare.inspectSteps', { name: o.provider.displayName })}</AppText>
              {canInspect && (
                <Button variant="secondary" label={t('compare.chooseInspection')} onPress={() => ask({ kind: 'offer', offer: o })}
                  disabled={!online} testID="choose-inspection" />
              )}
            </Card>
          ))}
        </>
      )}
      {!online && <AppText variant="small" tone="muted">{t('service.offline')}</AppText>}
    </Screen>
  )
}

const styles = StyleSheet.create({
  meta: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', gap: space[2] },
  row: { flexDirection: 'row', justifyContent: 'space-between', gap: space[3], paddingVertical: 2 },
  totalRow: { borderBottomWidth: 1, borderBottomColor: color.border, paddingBottom: space[2], alignItems: 'center' },
  value: { flexShrink: 1, textAlign: 'right' },
})
