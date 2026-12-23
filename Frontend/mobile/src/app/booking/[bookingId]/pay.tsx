import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ActivityIndicator, StyleSheet, View } from 'react-native'
import { bookingsApi, type PaymentMethod } from '../../../api/bookings'
import { ApiError, newIdempotencyKey } from '../../../api/client'
import { paymentsApi, type PaymentItem, type PaymentVerification } from '../../../api/payments'
import { AppText } from '../../../components/AppText'
import { Banner } from '../../../components/Banner'
import { Button } from '../../../components/Button'
import { ChoiceList } from '../../../components/Choice'
import { ConfirmBox } from '../../../components/ConfirmBox'
import { Screen } from '../../../components/Screen'
import { Section } from '../../../components/Section'
import { SignedInOnly } from '../../../components/SignedInOnly'
import { EmptyState, ErrorState, LoadingState } from '../../../components/States'
import { TextField } from '../../../components/TextField'
import { errorText } from '../../../lib/errorText'
import { formatDayTime, formatMoney } from '../../../lib/format'
import { useOnline } from '../../../lib/useOnline'
import { parseAmount } from '../../../payments/amount'
import { openCheckout, returnUrl } from '../../../payments/checkout'
import { PaymentChip } from '../../../payments/PaymentParts'
import { color, radius, space } from '../../../theme'

const settled = ['Paid', 'Refunded', 'PartiallyRefunded']

export default function PayScreen() {
  return <SignedInOnly><Pay /></SignedInOnly>
}

type Returned = { paymentId: string; attemptId: string; providerReturn: Record<string, string> }

/**
 * C-19 Payment: what is owed (the final amount, or a visit fee), online or in cash. Online opens the payment company's
 * page in the browser, which sends the customer back here; only the server's check with the company counts
 * (FR-PAY-003). Cash: wait for the provider's record, then confirm the amount (a difference goes to review).
 */
function Pay() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const params = useLocalSearchParams<Record<string, string>>()
  const { bookingId } = params
  const online = useOnline()
  const queryClient = useQueryClient()
  const payment = useQuery({ queryKey: ['payment', bookingId, lang], queryFn: () => paymentsApi.get(bookingId) })
  const booking = useQuery({ queryKey: ['booking', bookingId, lang], queryFn: () => bookingsApi.get(bookingId) })

  const returned = useRef<Returned | null>(null)
  const [check, setCheck] = useState<'checking' | PaymentVerification | ApiError | null>(null)
  const verify = async () => {
    if (!returned.current) return
    setCheck('checking')
    try {
      const { paymentId, attemptId, providerReturn } = returned.current
      const result = await paymentsApi.verify(paymentId, attemptId, providerReturn, newIdempotencyKey())
      void queryClient.invalidateQueries({ queryKey: ['payment', bookingId] })
      void queryClient.invalidateQueries({ queryKey: ['booking', bookingId] })
      if (result.verification === 'Verified') {
        router.replace({ pathname: '/booking/[bookingId]/receipt', params: { bookingId, paymentId, paid: '1' } })
        return
      }
      setCheck(result)
    } catch (error) {
      setCheck(error instanceof ApiError ? error : new ApiError(0, 'NETWORK_ERROR', '', null))
    }
  }
  // Back from the payment company (an app link with the attempt): check with the server once.
  useEffect(() => {
    const { paymentId, attemptId } = params
    if (!paymentId || !attemptId || returned.current?.attemptId === attemptId) return
    const providerReturn: Record<string, string> = {}
    for (const [key, value] of Object.entries(params)) {
      if (!['bookingId', 'paymentId', 'attemptId'].includes(key) && typeof value === 'string') providerReturn[key] = value
    }
    returned.current = { paymentId, attemptId, providerReturn }
    void verify()
    // verify reads the ref; runs again only for a new attempt.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [params.attemptId])

  if (payment.isPending) return <Screen back><LoadingState /></Screen>
  if (payment.isError) return <Screen back><ErrorState error={payment.error} onRetry={() => void payment.refetch()} /></Screen>
  const p = payment.data
  const name = booking.data?.provider.displayName ?? ''
  const item = p.items.find((i) => !settled.includes(i.status)) ?? p.items[0]

  return (
    <Screen back title={item?.purpose === 'CancellationFee' ? t('pay.titleFee') : t('pay.title')}
      onRefresh={() => void payment.refetch()} refreshing={payment.isRefetching}>
      {p.paymentActionsPaused && <Banner tone="warning">{t('pay.paused')}</Banner>}
      {check === 'checking' && (
        <View style={styles.checking} accessibilityRole="progressbar" accessibilityLabel={t('pay.checking')}>
          <ActivityIndicator color={color.primary} />
          <AppText>{t('pay.checking')}</AppText>
        </View>
      )}
      {check instanceof ApiError && (
        <>
          <Banner tone="danger">{errorText(t, check)}</Banner>
          <Button variant="secondary" label={t('pay.checkAgain')} onPress={() => void verify()} />
        </>
      )}
      {!item ? (
        <EmptyState message={t(p.bookingStatus === 'WorkSubmitted' || !['Completed', 'Cancelled', 'Refunded', 'Disputed'].includes(p.bookingStatus)
          ? 'pay.notYet' : 'pay.nothing')} action={{ label: t('cancel.backToBooking'), onPress: () => router.back() }} />
      ) : (
        <ItemCard key={item.paymentPublicId} bookingId={bookingId} item={item} name={name} paused={p.paymentActionsPaused}
          online={online} check={check !== 'checking' && !(check instanceof ApiError) ? check : null} onCheckAgain={() => void verify()} />
      )}
      {p.items.filter((i) => i !== item && i.receiptAvailable).map((i) => (
        <Button key={i.paymentPublicId} variant="link" label={t('pay.otherReceipt', { money: formatMoney(i.amountDue, lang) })}
          onPress={() => router.push({ pathname: '/booking/[bookingId]/receipt', params: { bookingId, paymentId: i.paymentPublicId } })} />
      ))}
    </Screen>
  )
}

function ItemCard({ bookingId, item, name, paused, online, check, onCheckAgain }: {
  bookingId: string
  item: PaymentItem
  name: string
  paused: boolean
  online: boolean
  check: PaymentVerification | null
  onCheckAgain: () => void
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const queryClient = useQueryClient()
  const money = formatMoney(item.amountDue, lang)
  const can = (action: PaymentItem['allowedActions'][number]) => !paused && item.allowedActions.includes(action)
  const refresh = () => Promise.all([
    queryClient.invalidateQueries({ queryKey: ['payment', bookingId] }),
    queryClient.invalidateQueries({ queryKey: ['booking', bookingId] }),
  ])
  const [noBrowser, setNoBrowser] = useState(false)

  const initiateKey = useRef(newIdempotencyKey())
  const start = useMutation({
    meta: { blocking: 'mobile.busy.openingPayment' },
    mutationFn: () => paymentsApi.initiate(bookingId, item.purpose, returnUrl(bookingId, item.paymentPublicId), initiateKey.current),
    onSuccess: async (checkout) => {
      initiateKey.current = newIdempotencyKey() // a later "try again" is a new try
      setNoBrowser(!(await openCheckout(checkout.launch)))
    },
  })
  const method = useMutation({
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: (to: PaymentMethod) => paymentsApi.changeMethod(bookingId, to),
    onSuccess: () => refresh(),
  })

  const failed = item.status === 'Failed' || check?.verification === 'Failed'
    || (check === null && item.lastAttempt !== null && ['Failed', 'Abandoned'].includes(item.lastAttempt.status) && item.status === 'Pending')
  const stillPending = check?.verification === 'StillPending'
  const goReceipt = () => router.push({ pathname: '/booking/[bookingId]/receipt', params: { bookingId, paymentId: item.paymentPublicId } })

  return (
    <Section testID="payment-card">
      <View style={styles.row}>
        <PaymentChip status={item.status} />
        <AppText variant="small" tone="muted">{t(`payPurpose.${item.purpose}`)}</AppText>
      </View>
      <AppText variant="small" tone="muted">{settled.includes(item.status) ? t('pay.amountPaid') : t('pay.amountDue')}</AppText>
      <AppText variant="h1" testID="amount-due">{money}</AppText>
      <View style={styles.lines}>
        {item.lines.map((line) => (
          <View key={line.label} style={styles.line}><AppText style={styles.grow}>{line.label}</AppText><AppText>{formatMoney(line.amount, lang)}</AppText></View>
        ))}
        <View style={[styles.line, styles.total]}><AppText variant="bodyStrong" style={styles.grow}>{t('pay.total')}</AppText><AppText variant="bodyStrong">{money}</AppText></View>
      </View>

      {settled.includes(item.status) && (
        <>
          {item.paidAtUtc && <AppText>{t('pay.paidAt', { time: formatDayTime(item.paidAtUtc, lang) })}</AppText>}
          {item.receiptAvailable && <Button label={t('pay.viewReceipt')} onPress={goReceipt} testID="view-receipt" />}
        </>
      )}
      {item.status === 'CashMismatch' && <Banner tone="info">{t('pay.mismatch')}</Banner>}

      {!settled.includes(item.status) && item.status !== 'CashMismatch' && (
        <>
          {(can('switchToCash') || can('switchToOnline')) && (
            <ChoiceList label={t('pay.howToPay')} value={item.method} testID="pay-method"
              options={[{ value: 'Online', label: t('pay.online') }, { value: 'Cash', label: t('pay.cashTo', { name }) }]}
              onChange={(value) => { if (online && value !== item.method) method.mutate(value as PaymentMethod) }} />
          )}
          {method.isError && <Banner tone="danger">{errorText(t, method.error)}</Banner>}

          {item.method === 'Online' ? (
            <>
              {stillPending && (
                <>
                  <Banner tone="info">{t('pay.stillChecking')}</Banner>
                  <Button variant="secondary" label={t('pay.checkAgain')} onPress={onCheckAgain} disabled={!online} />
                </>
              )}
              {failed && !stillPending && (
                <Banner tone="warning">{item.lastAttempt?.reference
                  ? `${t('pay.notConfirmed')} ${t('pay.contactSupport', { ref: item.lastAttempt.reference })}` : t('pay.notConfirmed')}</Banner>
              )}
              {start.isError && <Banner tone="danger">{errorText(t, start.error)}</Banner>}
              {noBrowser && <Banner tone="info">{t('mobile.pay.useWebsite')}</Banner>}
              {can('payOnline') && (
                <Button label={failed ? t('pay.tryAgain') : t('pay.payOnline', { money })} onPress={() => start.mutate()}
                  disabled={!online || start.isPending} testID="pay-online" />
              )}
              {failed && can('switchToCash') && (
                <Button variant="secondary" label={t('pay.cashInstead')} onPress={() => method.mutate('Cash')}
                  disabled={!online || method.isPending} testID="cash-instead" />
              )}
              <AppText variant="small" tone="muted">{t('pay.onlineNote')}</AppText>
            </>
          ) : (
            <CashPart bookingId={bookingId} item={item} name={name} online={online} canConfirm={can('confirmCash')}
              onDone={async (status) => { await refresh(); if (status === 'Paid') goReceipt() }} />
          )}
          {!online && <AppText variant="small" tone="muted">{t('pay.offline')}</AppText>}
        </>
      )}
    </Section>
  )
}

/** Cash: wait for the provider's record, then "Yes, I paid Rs. x" or the amount the customer really paid. */
function CashPart({ bookingId, item, name, online, canConfirm, onDone }: {
  bookingId: string
  item: PaymentItem
  name: string
  online: boolean
  canConfirm: boolean
  onDone: (status: string) => Promise<void>
}) {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const [different, setDifferent] = useState(false)
  const [typed, setTyped] = useState('')
  const [asking, setAsking] = useState<number | null>(null)
  const [touched, setTouched] = useState(false)
  const key = useRef(newIdempotencyKey())
  const confirm = useMutation({
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: (amount: number) => paymentsApi.confirmCash(bookingId, item.purpose, amount, key.current),
    onSuccess: (result) => onDone(result.status),
    onSettled: () => setAsking(null),
  })

  if (item.cashRecordedAmount === null) {
    return (
      <View style={styles.cash} testID="cash-waiting">
        <AppText variant="bodyStrong">{t('pay.payCash', { money: formatMoney(item.amountDue, lang), name })}</AppText>
        <AppText>{t('pay.waitingRecord', { name })}</AppText>
      </View>
    )
  }
  const recorded = item.cashRecordedAmount
  const amount = parseAmount(typed)
  return (
    <View style={styles.cash}>
      <AppText variant="bodyStrong">{t('pay.recorded', { name, money: formatMoney(recorded, lang) })}</AppText>
      {confirm.isError && <Banner tone="danger">{errorText(t, confirm.error)}</Banner>}
      {asking !== null ? (
        <ConfirmBox message={t('pay.sureCash', { money: formatMoney(asking, lang) })} confirmLabel={t('pay.confirmAmount')}
          busy={confirm.isPending} onConfirm={() => confirm.mutate(asking)} onCancel={() => setAsking(null)} />
      ) : canConfirm && (different ? (
        <>
          <TextField label={t('pay.youPaid')} keyboardType="decimal-pad" prefix={t('pay.rs')} value={typed} onChangeText={setTyped}
            error={touched && amount === null ? t('pay.amountInvalid') : undefined} testID="cash-amount" />
          <Button label={t('pay.confirmAmount')} disabled={!online} testID="confirm-amount"
            onPress={() => { setTouched(true); if (amount !== null) setAsking(amount) }} />
          <Button variant="secondary" label={t('common.back')} onPress={() => setDifferent(false)} />
        </>
      ) : (
        <>
          <Button label={t('pay.yesPaid', { money: formatMoney(recorded, lang) })} onPress={() => setAsking(recorded)} disabled={!online} testID="yes-paid" />
          <Button variant="secondary" label={t('pay.paidDifferent')} onPress={() => setDifferent(true)} disabled={!online} testID="paid-different" />
        </>
      ))}
    </View>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: space[2] },
  lines: { gap: space[1] },
  line: { flexDirection: 'row', gap: space[3] },
  grow: { flex: 1 },
  total: { borderTopWidth: 1, borderTopColor: color.border, paddingTop: space[2], marginTop: space[1] },
  checking: { flexDirection: 'row', alignItems: 'center', gap: space[3], padding: space[3], borderRadius: radius.md, backgroundColor: color.infoSubtle },
  cash: { gap: space[3], padding: space[4], borderRadius: radius.md, backgroundColor: color.accentSubtle, borderWidth: 1, borderColor: color.accent },
})
