import { useQuery } from '@tanstack/react-query'
import { router, useFocusEffect, useLocalSearchParams } from 'expo-router'
import { useWatchBooking } from '../../../realtime/useLive'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Linking, StyleSheet, View } from 'react-native'
import { bookingsApi, type BookingStatus } from '../../../api/bookings'
import { paymentsApi } from '../../../api/payments'
import { quotesApi } from '../../../api/quotes'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { BookingPhotos, NextStep, StatusChip, Timeline } from '../../../components/BookingParts'
import { Button } from '../../../components/Button'
import { Screen } from '../../../components/Screen'
import { Fact, Section } from '../../../components/Section'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../components/States'
import { bookingFlashKey, flash, type BookingFlash } from '../../../lib/flash'
import { formatDay, formatDayTime, formatMoney, formatNumber, nepalDateOf } from '../../../lib/format'
import { formatPhone } from '../../../lib/phone'
import { useOnline } from '../../../lib/useOnline'
import { PaymentChip } from '../../../payments/PaymentParts'
import { space } from '../../../theme'

const finished: BookingStatus[] = ['Completed', 'Cancelled', 'Refunded']
const working: BookingStatus[] = ['InProgress', 'WorkSubmitted']
const withPayment: BookingStatus[] = ['Completed', 'Cancelled', 'Refunded', 'Disputed']
const settled = ['Paid', 'Refunded', 'PartiallyRefunded']


export default function BookingDetailScreen() {
  return <SignedInOnly><BookingDetail /></SignedInOnly>
}

/**
 * C-15 Booking detail: status and the one next step, contact (only while the job is under way, D-017), provider,
 * job, price, payment and the history. Refreshes itself every 20 seconds while the booking is still going.
 */
function BookingDetail() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const online = useOnline()
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  useWatchBooking(bookingId) // live changes (step 8.4)
  const [message, setMessage] = useState<BookingFlash | undefined>()
  useFocusEffect(useCallback(() => {
    const next = flash.take<BookingFlash>(bookingFlashKey(bookingId))
    if (next) setMessage(next)
  }, [bookingId]))

  const live = (status?: BookingStatus) => (online && status && !finished.includes(status) ? 20_000 : false)
  const booking = useQuery({
    queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId),
    refetchInterval: (q) => live(q.state.data?.status),
  })
  const timeline = useQuery({
    queryKey: ['booking-timeline', bookingId, lang, booking.data?.status], queryFn: () => bookingsApi.timeline(bookingId),
    enabled: booking.isSuccess,
  })
  const quotes = useQuery({
    queryKey: ['booking-quotes', bookingId, lang, booking.data?.status], queryFn: () => quotesApi.bookingQuotes(bookingId),
    enabled: booking.isSuccess, refetchInterval: () => live(booking.data?.status),
  })

  const payment = useQuery({
    queryKey: ['payment', bookingId, lang, booking.data?.status], queryFn: () => paymentsApi.get(bookingId),
    enabled: booking.data !== undefined && withPayment.includes(booking.data.status),
  })

  if (booking.isPending) return <Screen back><LoadingState /></Screen>
  if (booking.isError) return <Screen back><ErrorState error={booking.error} onRetry={() => void booking.refetch()} /></Screen>
  const b = booking.data
  const items = timeline.data?.items ?? []
  const contact = b.contact
  const issuePhotos = b.photos.filter((p) => p.kind === 'CustomerIssuePhoto').map((p) => p.fileId)
  const workPhotos = b.photos.filter((p) => p.kind === 'WorkEvidence').map((p) => p.fileId)
  const pendingPrices = quotes.data?.pendingCount ?? 0
  const go = (path: string) => router.push(`/booking/${b.publicId}/${path}` as never)
  const call = (phone: string) => void Linking.openURL(`tel:${phone}`)
  const payItems = payment.data?.items ?? []
  const owed = payment.data?.paymentActionsPaused ? undefined : payItems.find((i) => !settled.includes(i.status) && i.status !== 'CashMismatch')

  return (
    <Screen back title={t('detail.title', { number: b.bookingNumber })}
      onRefresh={() => { void booking.refetch(); void timeline.refetch() }} refreshing={booking.isRefetching}>
      <View style={styles.header}>
        <StatusChip status={b.status} />
        <AppText variant="small" tone="muted">{t(`bookingType.${b.bookingType}`)}</AppText>
      </View>
      {message?.sentTo && <Banner tone="success">{t('detail.sent', { name: message.sentTo })}</Banner>}
      {message?.cancelled && <Banner tone="success">{t('detail.cancelled')}</Banner>}
      {message?.confirmed && <Banner tone="success">{t('detail.confirmed')}</Banner>}
      {message?.reported && <Banner tone="info">{t('detail.reported', { number: message.reported })}</Banner>}
      {message?.priceApproved && <Banner tone="success">{t('detail.priceApproved', { money: message.priceApproved })}</Banner>}
      {message?.priceRejected && <Banner tone="info">{t('detail.priceRejected', { outcome: message.priceRejected })}</Banner>}
      {message?.reviewed && <Banner tone="success">{t('detail.reviewed')}</Banner>}

      <Section title={t('detail.nextStep')} testID="next">
        <NextStep booking={b} timeline={items} />
        {b.status === 'WorkSubmitted' && b.allowedActions.includes('confirm-completion') && (
          <Button label={t('detail.checkAndConfirm')} onPress={() => go('check')} testID="check-work" />
        )}
        {owed && (
          <Button testID="go-pay" onPress={() => go('pay')} label={owed.method === 'Cash' ? t('pay.seeCash')
            : t(owed.purpose === 'CancellationFee' ? 'pay.payFee' : 'pay.payNow', { money: formatMoney(owed.amountDue, lang) })} />
        )}
        {pendingPrices > 0 && <Button label={t('detail.reviewPrice')} onPress={() => go('prices')} testID="review-price" />}
        {(quotes.data?.items.length ?? 0) > 0 && pendingPrices === 0 && (
          <Button variant="link" label={t('detail.pricesLink')} onPress={() => go('prices')} />
        )}
        {b.allowedActions.includes('review') && (
          <>
            <Button label={t('reviews.write')} onPress={() => go('review')} testID="write-review" />
            {b.reviewDueAtUtc && <AppText variant="small" tone="muted">{t('reviews.until', { date: formatDay(nepalDateOf(b.reviewDueAtUtc), lang) })}</AppText>}
          </>
        )}
        {b.reviewed && <Button variant="link" label={t('detail.yourReview')} onPress={() => go('review')} />}
        {b.status === 'Cancelled' && b.bookingType === 'FixedPrice' && (
          <Button variant="secondary" label={t('detail.bookAgain')} onPress={() => router.push(`/book/${b.service.publicId}`)} />
        )}
      </Section>

      {(contact.providerPhone || contact.memberPhone || contact.companyPhone) && (
        <Section title={t('detail.contact')}>
          {contact.providerPhone && (
            <Button variant="secondary" label={`${t('detail.call', { name: b.provider.displayName })} · ${formatPhone(contact.providerPhone)}`}
              onPress={() => call(contact.providerPhone!)} />
          )}
          {b.provider.type === 'Company' && (
            <AppText>{t('detail.member')}: {b.member?.firstName ?? t('detail.notAssigned')}</AppText>
          )}
          {contact.memberPhone && (
            <Button variant="secondary" label={`${t('detail.call', { name: b.member?.firstName ?? t('detail.member') })} · ${formatPhone(contact.memberPhone)}`}
              onPress={() => call(contact.memberPhone!)} />
          )}
          {contact.companyPhone && (
            <Button variant="secondary" label={`${t('detail.callCompany')} · ${formatPhone(contact.companyPhone)}`}
              onPress={() => call(contact.companyPhone!)} />
          )}
        </Section>
      )}

      <Section title={t('detail.provider')}>
        <Button variant="link" label={b.provider.displayName} onPress={() => router.push(`/provider/${b.provider.publicId}`)} />
      </Section>

      <Section title={t('confirm.job')}>
        <Fact label={t('confirm.service')} value={b.service.name} />
        {b.quantity !== null && <Fact label={t('detail.quantity')} value={formatNumber(b.quantity, lang)} />}
        <Fact label={t('confirm.when')} value={formatDayTime(b.slotStartUtc, lang)} />
        <Fact label={t('confirm.address')} value={`${b.address.label ? `${b.address.label} — ` : ''}${b.address.text}`} />
        {b.description && <Fact label={t('confirm.problem')} value={b.description} />}
        <BookingPhotos fileIds={issuePhotos} label={t('photos.label')} />
      </Section>

      {workPhotos.length > 0 && (
        <Section title={t('check.evidence')}>
          <BookingPhotos fileIds={workPhotos} label={t('check.evidence')} />
        </Section>
      )}

      <Section title={t('confirm.price')}>
        {b.priceSummary.currentTotal !== null && (
          <AppText variant="bodyStrong" testID="total">
            {t(b.status === 'Completed' ? 'detail.total' : 'confirm.estimatedTotal')}: {formatMoney(b.priceSummary.currentTotal, lang)}
          </AppText>
        )}
        {b.priceSummary.visitFee !== null && <AppText>{t('confirm.visitFee', { money: formatMoney(b.priceSummary.visitFee, lang) })}</AppText>}
        <AppText>{t('detail.paymentMethod')}: {t(b.paymentMethod === 'Cash' ? 'confirm.cash' : 'confirm.online')}</AppText>
        <AppText variant="small" tone="muted">{t('service.payAfter')}</AppText>
      </Section>

      {payItems.length > 0 && (
        <Section title={t('pay.cardTitle')} testID="payments">
          {payItems.map((item) => (
            <View key={item.paymentPublicId} style={styles.payment}>
              <View style={styles.header}>
                <PaymentChip status={item.status} />
                <AppText style={{ flex: 1 }}>{t(`payPurpose.${item.purpose}`)}: {formatMoney(item.amountDue, lang)}</AppText>
              </View>
              {item.receiptAvailable && (
                <Button variant="link" label={t('pay.viewReceipt')}
                  onPress={() => router.push({ pathname: '/booking/[bookingId]/receipt', params: { bookingId: b.publicId, paymentId: item.paymentPublicId } })} />
              )}
            </View>
          ))}
          <Button variant="link" label={t('pay.details')} onPress={() => go('pay')} />
        </Section>
      )}

      <Section title={t('detail.timeline')}>
        {timeline.isPending ? <LoadingState /> : <Timeline items={items} />}
      </Section>

      <View style={styles.footer}>
        {b.status !== 'Requested' && (
          <Button variant="secondary" label={t('chat.open')} onPress={() => go('chat')} testID="open-chat" />
        )}
        {b.allowedActions.includes('cancel') && (online
          ? <Button variant="secondary" label={t('detail.cancel')} onPress={() => go('cancel')} testID="cancel-booking" />
          : <AppText variant="small" tone="muted">{t('service.offline')}</AppText>)}
        {working.includes(b.status) && <AppText variant="small" tone="muted">{t('detail.cantCancelWorking')}</AppText>}
        {b.allowedActions.includes('report-problem') && b.status !== 'WorkSubmitted' && (
          <Button variant="link" label={t('detail.reportProblem')} onPress={() => go('report')} testID="report-problem" />
        )}
        {!b.allowedActions.includes('report-problem') && (
          <Button variant="link" label={t('detail.complain')}
            onPress={() => router.push({ pathname: '/cases/new', params: { booking: b.publicId } })} testID="complain" />
        )}
      </View>
    </Screen>
  )
}

const styles = StyleSheet.create({
  header: { flexDirection: 'row', alignItems: 'center', gap: space[3], marginTop: -space[2] },
  footer: { gap: space[2] },
  payment: { gap: space[1] },
})
