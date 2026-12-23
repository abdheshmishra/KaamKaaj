import { useQuery } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import type { TFunction } from 'i18next'
import { useTranslation } from 'react-i18next'
import { Share, StyleSheet, View } from 'react-native'
import { ApiError } from '../../../api/client'
import { paymentsApi, type Receipt } from '../../../api/payments'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { Screen } from '../../../components/Screen'
import { Fact, Section } from '../../../components/Section'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../../components/States'
import { formatDayTime, formatMoney } from '../../../lib/format'
import { PaymentChip } from '../../../payments/PaymentParts'
import { color, space } from '../../../theme'

export default function ReceiptScreen() {
  return <SignedInOnly><ReceiptView /></SignedInOnly>
}

/**
 * C-20 Receipt: what was paid, to whom and how, with any refunds. No phone numbers (D-017); a receipt, not a tax
 * invoice (OD-04). "Share" sends it as text through the phone's own share sheet (no PDF library, D-104).
 */
function ReceiptView() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId, paymentId, paid } = useLocalSearchParams<{ bookingId: string; paymentId?: string; paid?: string }>()
  const receipt = useQuery({
    queryKey: ['receipt', bookingId, paymentId, lang], queryFn: () => paymentsApi.receipt(bookingId, paymentId),
    retry: (count, error) => !(error instanceof ApiError && error.status < 500) && count < 2,
  })

  if (receipt.isPending) return <Screen back><LoadingState /></Screen>
  if (receipt.isError) {
    if (receipt.error instanceof ApiError && (receipt.error.status === 404 || receipt.error.status === 409)) {
      return (
        <Screen back title={t('receipt.title')}>
          <EmptyState message={t('receipt.notYet')} action={{ label: t('receipt.goToPayment'),
            onPress: () => router.replace({ pathname: '/booking/[bookingId]/pay', params: { bookingId } }) }} />
        </Screen>
      )
    }
    return <Screen back><ErrorState error={receipt.error} onRetry={() => void receipt.refetch()} /></Screen>
  }
  const r = receipt.data
  const money = (n: number) => formatMoney(n, lang)
  const provider = [r.provider.displayName,
    r.provider.companyRegistrationNo ? t('receipt.regNo', { no: r.provider.companyRegistrationNo }) : null,
    r.provider.panVatNo ? t('receipt.pan', { no: r.provider.panVatNo }) : null].filter(Boolean).join(' · ')
  const method = r.payment.method === 'Cash' ? t('receipt.cash') : t('receipt.online', { provider: r.payment.onlineProvider ?? '' })

  return (
    <Screen back title={t('receipt.title')}>
      {paid === '1' && <Banner tone="success">{t('receipt.paid')}</Banner>}
      <Section testID="receipt">
        <View style={styles.head}>
          <AppText variant="h2" style={styles.grow}>{t('receipt.document')}</AppText>
          <AppText variant="bodyStrong" testID="receipt-number">{r.receiptNumber}</AppText>
        </View>
        <Fact label={t('receipt.booking')} value={r.bookingNumber} />
        <Fact label={t('receipt.issued')} value={formatDayTime(r.issuedAtUtc, lang)} />
        {r.customerName && <Fact label={t('receipt.customer')} value={r.customerName} />}
        <Fact label={t('receipt.provider')} value={provider} />
        <Fact label={t('receipt.service')} value={r.service} />
        {r.area && <Fact label={t('receipt.area')} value={r.area} />}
        <View style={styles.lines}>
          {r.lines.map((line) => (
            <View key={line.label} style={styles.line}><AppText style={styles.grow}>{line.label}</AppText><AppText>{money(line.amount)}</AppText></View>
          ))}
          <View style={[styles.line, styles.total]}>
            <AppText variant="bodyStrong" style={styles.grow}>{t('pay.total')}</AppText><AppText variant="bodyStrong">{money(r.total)}</AppText>
          </View>
        </View>
        <Fact label={t('receipt.method')} value={method} />
        <View style={styles.status}><AppText variant="small" tone="muted">{t('receipt.status')}</AppText><PaymentChip status={r.payment.status} /></View>
        {r.payment.paidAtUtc && <Fact label={t('receipt.paidAt')} value={formatDayTime(r.payment.paidAtUtc, lang)} />}
        {r.payment.transactionReference && <Fact label={t('receipt.reference')} value={r.payment.transactionReference} />}
        {r.refunds.length > 0 && (
          <View style={styles.lines}>
            <AppText variant="bodyStrong">{t('receipt.refunds')}</AppText>
            {r.refunds.map((refund, i) => (
              <View key={i} style={styles.line}>
                <AppText style={styles.grow}>{[t(`refundStatus.${refund.status}`, { defaultValue: refund.status }),
                  refund.processedAtUtc ? formatDayTime(refund.processedAtUtc, lang) : null, refund.manualTransferRef].filter(Boolean).join(' · ')}</AppText>
                <AppText>− {money(refund.amount)}</AppText>
              </View>
            ))}
          </View>
        )}
        <AppText variant="small" tone="muted">{r.taxNote ?? t('receipt.notTaxInvoice')}</AppText>
      </Section>
      <Button variant="secondary" label={t('mobile.receipt.share')} onPress={() => void Share.share({ message: receiptText(r, t, lang) })} testID="share-receipt" />
      <Button variant="link" label={t('cancel.backToBooking')} onPress={() => router.back()} />
    </Screen>
  )
}

function receiptText(r: Receipt, t: TFunction, lang: string): string {
  const money = (n: number) => formatMoney(n, lang)
  return [
    `${t('app.name')} · ${t('receipt.document')} ${r.receiptNumber}`,
    `${t('receipt.booking')}: ${r.bookingNumber}`,
    `${t('receipt.provider')}: ${r.provider.displayName}`,
    `${t('receipt.service')}: ${r.service}`,
    ...r.lines.map((l) => `${l.label}: ${money(l.amount)}`),
    `${t('pay.total')}: ${money(r.total)}`,
    `${t('receipt.method')}: ${r.payment.method === 'Cash' ? t('receipt.cash') : t('receipt.online', { provider: r.payment.onlineProvider ?? '' })}`,
    r.payment.paidAtUtc ? `${t('receipt.paidAt')}: ${formatDayTime(r.payment.paidAtUtc, lang)}` : null,
    r.payment.transactionReference ? `${t('receipt.reference')}: ${r.payment.transactionReference}` : null,
    r.taxNote ?? t('receipt.notTaxInvoice'),
  ].filter(Boolean).join('\n')
}

const styles = StyleSheet.create({
  head: { flexDirection: 'row', alignItems: 'center', gap: space[3], borderBottomWidth: 2, borderBottomColor: color.primary, paddingBottom: space[2] },
  grow: { flex: 1 },
  lines: { gap: space[1], marginVertical: space[2] },
  line: { flexDirection: 'row', gap: space[3] },
  total: { borderTopWidth: 1, borderTopColor: color.border, paddingTop: space[2], marginTop: space[1] },
  status: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
})
