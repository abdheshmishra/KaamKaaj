import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useFocusEffect, useLocalSearchParams } from 'expo-router'
import { useCallback, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { StyleSheet, View } from 'react-native'
import { newIdempotencyKey } from '../../../api/client'
import { quotesApi, type JobRequestDetail } from '../../../api/quotes'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { BookingPhotos } from '../../../components/BookingParts'
import { Button } from '../../../components/Button'
import { Card } from '../../../components/Card'
import { ConfirmBox } from '../../../components/ConfirmBox'
import { Screen } from '../../../components/Screen'
import { Fact, Section } from '../../../components/Section'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../components/States'
import { localDigits } from '../../../i18n'
import { errorText } from '../../../lib/errorText'
import { flash, requestSentKey } from '../../../lib/flash'
import { formatDay, formatDayTime, formatMoney, nepalDateOf } from '../../../lib/format'
import { useNow } from '../../../lib/useNow'
import { useOnline } from '../../../lib/useOnline'
import { OfferChip, QuoteChip, RequestChip } from '../../../quotes/quoteParts'
import { space } from '../../../theme'

const open = (status: JobRequestDetail['status']) => status === 'Open' || status === 'QuotesReceived'

export default function QuoteRequestScreen() {
  return <SignedInOnly><QuoteRequest /></SignedInOnly>
}

/**
 * C-10 Quote request: status, days left, how many providers were invited, the request itself, quotes and
 * inspection offers as they arrive (refreshes every 30 s while open), then compare and choose.
 */
function QuoteRequest() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { requestId } = useLocalSearchParams<{ requestId: string }>()
  const online = useOnline()
  const queryClient = useQueryClient()
  const now = useNow(60_000)
  const [sent, setSent] = useState(false)
  useFocusEffect(useCallback(() => {
    if (flash.take(requestSentKey(requestId))) setSent(true)
  }, [requestId]))
  const [cancelling, setCancelling] = useState(false)
  const [showRequest, setShowRequest] = useState(false)
  const cancelKey = useRef(newIdempotencyKey())

  const request = useQuery({
    queryKey: ['job-request', requestId, lang], queryFn: () => quotesApi.get(requestId),
    refetchInterval: (q) => (online && q.state.data && open(q.state.data.status) ? 30_000 : false),
  })
  const cancel = useMutation({
    meta: { blocking: 'mobile.busy.cancelling' },
    mutationFn: () => quotesApi.cancel(requestId, cancelKey.current),
    onSuccess: async () => {
      setCancelling(false)
      await queryClient.invalidateQueries({ queryKey: ['job-request', requestId] })
      void queryClient.invalidateQueries({ queryKey: ['job-requests'] })
    },
  })

  if (request.isPending) return <Screen back><LoadingState /></Screen>
  if (request.isError) return <Screen back><ErrorState error={request.error} onRetry={() => void request.refetch()} /></Screen>
  const r = request.data
  const money = (n: number) => formatMoney(n, lang)
  const daysLeft = Math.max(0, Math.ceil((Date.parse(r.expiresAtUtc) - now) / 86_400_000))
  const { quotes, inspectionOffers: offers } = r
  const canChoose = r.allowedActions.includes('select-quote') || r.allowedActions.includes('select-inspection')
  const newRequest = () => router.push(`/quote/${r.service.publicId}`)

  return (
    <Screen back title={t('request.title', { service: r.service.name })} onRefresh={() => void request.refetch()} refreshing={request.isRefetching}
      footer={canChoose && (quotes.length > 0 || offers.length > 0)
        ? <Button label={quotes.length > 0 ? t('request.compare') : t('request.reviewOffers')} testID="compare"
            onPress={() => router.push(`/quotes/${r.publicId}/compare`)} />
        : undefined}>
      <View style={styles.header}>
        <RequestChip status={r.status} />
        {open(r.status) && (
          <AppText variant="small" tone="muted" style={{ flex: 1 }}>
            {t('request.openUntil', { date: formatDay(nepalDateOf(r.expiresAtUtc), lang), days: localDigits(daysLeft, lang), count: daysLeft })}
          </AppText>
        )}
      </View>
      {sent && <Banner tone="success">{t('request.sent')}</Banner>}
      {cancel.isError && <Banner tone="danger">{errorText(t, cancel.error)}</Banner>}
      <AppText>
        {t('request.progress', { invited: localDigits(r.invitedCount, lang), quotes: localDigits(quotes.length, lang), offers: localDigits(offers.length, lang) })}
      </AppText>

      {r.status === 'Booked' && r.bookedBookingId && (
        <>
          <Banner tone="success">{t('request.booked')}</Banner>
          <Button variant="secondary" label={t('request.openBooking')} onPress={() => router.push(`/booking/${r.bookedBookingId}`)} />
        </>
      )}
      {r.status === 'Expired' && (
        <>
          <Banner tone="warning">{t('request.expired', { date: formatDayTime(r.expiresAtUtc, lang) })}</Banner>
          <Button variant="link" label={t('request.newRequest')} onPress={newRequest} />
        </>
      )}
      {r.status === 'Cancelled' && (
        <>
          <Banner tone="info">{t('request.cancelled')}</Banner>
          <Button variant="link" label={t('request.newRequest')} onPress={newRequest} />
        </>
      )}

      <Card>
        <Button variant="link" label={`${showRequest ? '▾' : '▸'} ${t('request.yourRequest')}`} onPress={() => setShowRequest((s) => !s)} />
        {showRequest && (
          <>
            <Fact label={t('confirm.problem')} value={r.description} />
            <Fact label={t('confirm.address')} value={`${r.address.label ? `${r.address.label} — ` : ''}${r.address.text}`} />
            {r.preferredFromUtc && r.preferredToUtc && (
              <Fact label={t('quoteForm.when')} value={`${formatDay(nepalDateOf(r.preferredFromUtc), lang)} – ${formatDay(nepalDateOf(r.preferredToUtc), lang)}${
                r.preferredTimeOfDay !== 'Any' ? ` · ${t(`timeOfDay.${r.preferredTimeOfDay}`)}` : ''}`} />
            )}
            {r.budgetMax !== null && <Fact label={t('request.budget')} value={t('request.budgetUpTo', { money: money(r.budgetMax) })} />}
            <BookingPhotos fileIds={r.photos.map((p) => p.fileId)} label={t('photos.summary')} />
          </>
        )}
      </Card>

      {quotes.length === 0 && offers.length === 0 && open(r.status) && (
        <Card><AppText>{r.invitedCount === 0 ? t('request.noProviders') : t('request.waiting')}</AppText></Card>
      )}

      {quotes.length > 0 && (
        <Section title={t('request.quotes')}>
          {quotes.map((q) => (
            <View key={q.quoteId} style={styles.row}>
              <View style={{ flex: 1, gap: 2 }}>
                <AppText variant="bodyStrong">{q.provider.displayName}</AppText>
                <AppText variant="small" tone="muted">
                  {t('quote.version', { n: localDigits(q.latestVersionNo, lang) })} · {t('request.validUntil', { date: formatDayTime(q.validUntilUtc, lang) })}
                </AppText>
                <QuoteChip version={{ status: q.status, isExpired: Date.parse(q.validUntilUtc) < now }} />
              </View>
              <AppText variant="bodyStrong">{money(q.total)}</AppText>
            </View>
          ))}
        </Section>
      )}

      {offers.length > 0 && (
        <Section title={t('request.offers')}>
          {offers.map((o) => (
            <View key={o.offerId} style={styles.row}>
              <View style={{ flex: 1, gap: 2 }}>
                <AppText variant="bodyStrong">{o.provider.displayName}</AppText>
                <AppText variant="small" tone="muted">{o.termsText}</AppText>
                <OfferChip status={o.status} />
              </View>
              <AppText variant="bodyStrong">{t('request.inspectionFee', { money: money(o.fee) })}</AppText>
            </View>
          ))}
        </Section>
      )}

      {r.allowedActions.includes('cancel-request') && (cancelling
        ? <ConfirmBox message={t('request.cancelSure')} confirmLabel={t('request.cancel')} danger busy={cancel.isPending}
            onConfirm={() => cancel.mutate()} onCancel={() => setCancelling(false)} />
        : <Button variant="secondary" label={t('request.cancel')} onPress={() => setCancelling(true)} disabled={!online} testID="cancel-request" />)}
    </Screen>
  )
}

const styles = StyleSheet.create({
  header: { flexDirection: 'row', alignItems: 'center', gap: space[3], marginTop: -space[2] },
  row: { flexDirection: 'row', alignItems: 'flex-start', gap: space[3], paddingVertical: space[2] },
})
