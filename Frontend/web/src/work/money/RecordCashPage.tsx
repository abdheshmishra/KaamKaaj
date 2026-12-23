import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { newIdempotencyKey } from '../../api/client'
import { paymentsApi } from '../../api/payments'
import { Button } from '../../components/Button'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner, TextField } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { errorText } from '../../components/errorText'
import { ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatMoney } from '../../format/format'
import { localDigits } from '../../i18n'
import { parseAmount } from '../../payments/amount'
import { jobKey } from '../queryKeys'
import { useWorkJob } from '../jobs/useWorkJob'

/**
 * P-16 Record cash received: the person doing the job types the amount they really got (never prefilled). A
 * different amount is allowed after a warning: the customer confirms theirs and our team looks at any difference.
 */
export function RecordCashPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const [search] = useSearchParams()
  const purpose = (search.get('purpose') ?? 'BookingPayment') as 'BookingPayment' | 'CancellationFee'
  const navigate = useNavigate()
  const online = useOnline()
  const queryClient = useQueryClient()
  const job = useWorkJob(bookingId, lang)
  const [typed, setTyped] = useState('')
  const [touched, setTouched] = useState(false)
  const [asking, setAsking] = useState<number | null>(null)
  const key = useRef(newIdempotencyKey())
  const record = useMutation({
    mutationFn: (amount: number) => paymentsApi.recordCash(bookingId, purpose, amount, key.current),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: jobKey(bookingId) })
      void navigate(`/work/jobs/${bookingId}`, { replace: true, state: { note: 'cashRecorded' } })
    },
    onSettled: () => setAsking(null),
  })

  if (job.isPending) return <LoadingState />
  if (job.isError) return <ErrorState error={job.error} onRetry={() => void job.refetch()} />
  const j = job.data
  const item = j.payments?.find((p) => p.purpose === purpose)
  const back = <Link className={formStyles.helper} to={`/work/jobs/${bookingId}`}>{t('cash.backToJob')}</Link>
  if (!item || !item.canRecordCash) {
    return (
      <>
        {back}
        <h1>{t(purpose === 'CancellationFee' ? 'cash.titleFee' : 'cash.title')}</h1>
        <Banner tone="info">{item?.cashRecordedAmount != null
          ? t('cash.already', { money: formatMoney(item.cashRecordedAmount, lang) }) : t('cash.notNow')}</Banner>
      </>
    )
  }

  const amount = parseAmount(typed)
  const due = item.amountDue
  const name = j.customer.firstName ?? t('cash.theCustomer')
  const commission = j.priceSummary.commissionPercent

  return (
    <>
      {back}
      <h1>{t(purpose === 'CancellationFee' ? 'cash.titleFee' : 'cash.title')}</h1>
      <p>{t('cash.due', { money: formatMoney(due, lang) })} · {j.service.name} · {j.bookingNumber}</p>
      {record.isError && <Banner tone="danger">{errorText(t, record.error)}</Banner>}
      {asking !== null ? (
        <ConfirmBox message={t('cash.sure', { money: formatMoney(asking, lang), name })} confirmLabel={t('cash.record')}
          busy={record.isPending} onConfirm={() => record.mutate(asking)} onCancel={() => setAsking(null)}>
          {asking !== due && <Banner tone="warning">{t('cash.differs', { money: formatMoney(due, lang) })}</Banner>}
        </ConfirmBox>
      ) : (
        <form className={formStyles.form} noValidate onSubmit={(e) => {
          e.preventDefault()
          setTouched(true)
          if (amount !== null) setAsking(amount)
        }}>
          <TextField label={t('cash.received')} inputMode="decimal" prefix={t('pay.rs')} value={typed}
            onChange={(e) => setTyped(e.target.value)} error={touched && amount === null ? t('pay.amountInvalid') : undefined}
            helper={purpose === 'CancellationFee' ? t('cash.feeNote') : t('cash.jobNote')} />
          {commission !== null && purpose !== 'CancellationFee' && (
            <p className={formStyles.helper}>{t('cash.commissionNote', { percent: localDigits(commission, lang) })}</p>
          )}
          <Button type="submit" disabled={!online}>{t('cash.record')}</Button>
          {!online && <p className={formStyles.helper}>{t('cash.offline')}</p>}
        </form>
      )}
    </>
  )
}
