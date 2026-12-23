import { useMutation, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { newIdempotencyKey } from '../../../../api/client'
import { paymentsApi } from '../../../../api/payments'
import { AppText } from '../../../../components/AppText'
import { Banner } from '../../../../components/Banner'
import { Button } from '../../../../components/Button'
import { ConfirmBox } from '../../../../components/ConfirmBox'
import { Screen } from '../../../../components/Screen'
import { SignedInOnly } from '../../../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../../../components/States'
import { TextField } from '../../../../components/TextField'
import { localDigits } from '../../../../i18n'
import { errorText } from '../../../../lib/errorText'
import { flash, jobFlashKey } from '../../../../lib/flash'
import { formatMoney } from '../../../../lib/format'
import { useOnline } from '../../../../lib/useOnline'
import { parseAmount } from '../../../../payments/amount'
import { jobKey } from '../../../../work/queryKeys'
import { useWorkJob } from '../../../../work/useWorkJob'

export default function RecordCashScreen() {
  return <SignedInOnly><RecordCash /></SignedInOnly>
}

/**
 * P-16 Record cash received: the person doing the job types the amount they really got (never prefilled). A different
 * amount is allowed after a warning: the customer confirms theirs and our team looks at any difference.
 */
function RecordCash() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId, purpose: purposeParam } = useLocalSearchParams<{ bookingId: string; purpose?: string }>()
  const purpose = purposeParam === 'CancellationFee' ? 'CancellationFee' : 'BookingPayment'
  const online = useOnline()
  const queryClient = useQueryClient()
  const job = useWorkJob(bookingId, lang)
  const [typed, setTyped] = useState('')
  const [touched, setTouched] = useState(false)
  const [asking, setAsking] = useState<number | null>(null)
  const key = useRef(newIdempotencyKey())
  const record = useMutation({
    meta: { blocking: 'mobile.busy.saving' },
    mutationFn: (amount: number) => paymentsApi.recordCash(bookingId, purpose, amount, key.current),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: jobKey(bookingId) })
      flash.set(jobFlashKey(bookingId), { note: 'cashRecorded' })
      // To this job's screen, also when this screen was opened from a link ("back" could land anywhere).
      router.dismissTo({ pathname: '/work/job/[bookingId]', params: { bookingId } })
    },
    onSettled: () => setAsking(null),
  })
  const title = t(purpose === 'CancellationFee' ? 'cash.titleFee' : 'cash.title')

  if (job.isPending) return <Screen back><LoadingState /></Screen>
  if (job.isError) return <Screen back><ErrorState error={job.error} onRetry={() => void job.refetch()} /></Screen>
  const j = job.data
  const item = j.payments?.find((p) => p.purpose === purpose)
  if (!item || !item.canRecordCash) {
    return (
      <Screen back title={title}>
        <Banner tone="info">{item?.cashRecordedAmount != null
          ? t('cash.already', { money: formatMoney(item.cashRecordedAmount, lang) }) : t('cash.notNow')}</Banner>
        <Button variant="link" label={t('cash.backToJob')} onPress={() => router.back()} />
      </Screen>
    )
  }
  const amount = parseAmount(typed)
  const due = item.amountDue
  const name = j.customer.firstName ?? t('cash.theCustomer')
  const commission = j.priceSummary.commissionPercent

  return (
    <Screen back title={title}>
      <AppText variant="bodyStrong">{t('cash.due', { money: formatMoney(due, lang) })}</AppText>
      <AppText tone="muted">{j.service.name} · {j.bookingNumber}</AppText>
      {record.isError && <Banner tone="danger">{errorText(t, record.error)}</Banner>}
      {asking !== null ? (
        <>
          {asking !== due && <Banner tone="warning">{t('cash.differs', { money: formatMoney(due, lang) })}</Banner>}
          <ConfirmBox message={t('cash.sure', { money: formatMoney(asking, lang), name })} confirmLabel={t('cash.record')}
            busy={record.isPending} onConfirm={() => record.mutate(asking)} onCancel={() => setAsking(null)} />
        </>
      ) : (
        <>
          <TextField label={t('cash.received')} keyboardType="decimal-pad" prefix={t('pay.rs')} value={typed} onChangeText={setTyped}
            error={touched && amount === null ? t('pay.amountInvalid') : undefined} testID="cash-received"
            helper={purpose === 'CancellationFee' ? t('cash.feeNote') : t('cash.jobNote')} />
          {commission !== null && purpose !== 'CancellationFee' && (
            <AppText variant="small" tone="muted">{t('cash.commissionNote', { percent: localDigits(commission, lang) })}</AppText>
          )}
          <Button label={t('cash.record')} disabled={!online} testID="record-cash-submit"
            onPress={() => { setTouched(true); if (amount !== null) setAsking(amount) }} />
          {!online && <AppText variant="small" tone="muted">{t('cash.offline')}</AppText>}
        </>
      )}
    </Screen>
  )
}
