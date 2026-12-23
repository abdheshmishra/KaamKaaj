import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useParams, useSearchParams } from 'react-router'
import { ApiError } from '../api/client'
import { paymentsApi } from '../api/payments'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { Banner } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { formatDayTime } from '../format/dates'
import { formatMoney } from '../format/format'
import { PaymentChip } from './PaymentParts'
import styles from './Payments.module.css'

/**
 * C-20 Receipt: what was paid, to whom and how, with any refunds. No phone numbers (D-017); a receipt, not a tax
 * invoice (OD-04). "Print" uses the browser, which can also save it as a PDF (no PDF library, D-104).
 */
export function ReceiptPage() {
  const { t, i18n } = useTranslation()
  const lang = i18n.language
  const { bookingId = '' } = useParams()
  const [search] = useSearchParams()
  const location = useLocation()
  const [paid] = useState(() => (location.state as { paid?: boolean } | null)?.paid === true)
  const paymentId = search.get('paymentId') ?? undefined
  const receipt = useQuery({
    queryKey: ['receipt', bookingId, paymentId, lang], queryFn: () => paymentsApi.receipt(bookingId, paymentId),
    retry: (count, error) => !(error instanceof ApiError && error.status < 500) && count < 2,
  })

  if (receipt.isPending) return <LoadingState />
  if (receipt.isError) {
    if (receipt.error instanceof ApiError && (receipt.error.status === 404 || receipt.error.status === 409)) {
      return (
        <>
          <h1>{t('receipt.title')}</h1>
          <EmptyState message={t('receipt.notYet')}
            action={<Link className={buttonClass()} to={`/bookings/${bookingId}/pay`}>{t('receipt.goToPayment')}</Link>} />
        </>
      )
    }
    return <ErrorState error={receipt.error} onRetry={() => void receipt.refetch()} />
  }
  const r = receipt.data

  return (
    <>
      <div className={styles.noPrint}>
        <Link className={formStyles.helper} to={`/bookings/${bookingId}`}>{t('cancel.backToBooking')}</Link>
        <h1>{t('receipt.title')}</h1>
        {paid && <Banner tone="success">{t('receipt.paid')}</Banner>}
        <div className={styles.actions} style={{ marginBottom: 'var(--space-4)' }}>
          <Button variant="secondary" onClick={() => window.print()}>{t('receipt.print')}</Button>
        </div>
      </div>
      <article className={styles.receipt} aria-labelledby="receipt-title">
        <header className={styles.receiptHead}>
          <h2 id="receipt-title">{t('app.name')} · {t('receipt.document')}</h2>
          <strong>{r.receiptNumber}</strong>
        </header>
        <dl className={styles.facts}>
          <dt>{t('receipt.booking')}</dt><dd>{r.bookingNumber}</dd>
          <dt>{t('receipt.issued')}</dt><dd>{formatDayTime(r.issuedAtUtc, lang)}</dd>
          {r.customerName && <><dt>{t('receipt.customer')}</dt><dd>{r.customerName}</dd></>}
          <dt>{t('receipt.provider')}</dt>
          <dd>{r.provider.displayName}
            {r.provider.companyRegistrationNo && <> · {t('receipt.regNo', { no: r.provider.companyRegistrationNo })}</>}
            {r.provider.panVatNo && <> · {t('receipt.pan', { no: r.provider.panVatNo })}</>}</dd>
          <dt>{t('receipt.service')}</dt><dd>{r.service}</dd>
          {r.area && <><dt>{t('receipt.area')}</dt><dd>{r.area}</dd></>}
        </dl>
        <ul className={styles.lines}>
          {r.lines.map((line) => <li key={line.label}><span>{line.label}</span><span>{formatMoney(line.amount, lang)}</span></li>)}
          <li className={styles.total}><span>{t('pay.total')}</span><span>{formatMoney(r.total, lang)}</span></li>
        </ul>
        <dl className={styles.facts}>
          <dt>{t('receipt.method')}</dt>
          <dd>{r.payment.method === 'Cash' ? t('receipt.cash') : t('receipt.online', { provider: r.payment.onlineProvider ?? '' })}</dd>
          <dt>{t('receipt.status')}</dt><dd><PaymentChip status={r.payment.status} /></dd>
          {r.payment.paidAtUtc && <><dt>{t('receipt.paidAt')}</dt><dd>{formatDayTime(r.payment.paidAtUtc, lang)}</dd></>}
          {r.payment.transactionReference && <><dt>{t('receipt.reference')}</dt><dd>{r.payment.transactionReference}</dd></>}
        </dl>
        {r.refunds.length > 0 && (
          <section aria-labelledby="refunds-title">
            <h3 id="refunds-title">{t('receipt.refunds')}</h3>
            <ul className={styles.lines}>
              {r.refunds.map((refund, i) => (
                <li key={i}>
                  <span>{t(`refundStatus.${refund.status}`, { defaultValue: refund.status })}
                    {refund.processedAtUtc && <> · {formatDayTime(refund.processedAtUtc, lang)}</>}
                    {refund.manualTransferRef && <> · {refund.manualTransferRef}</>}</span>
                  <span>− {formatMoney(refund.amount, lang)}</span>
                </li>
              ))}
            </ul>
          </section>
        )}
        <p className={styles.note}>{r.taxNote ?? t('receipt.notTaxInvoice')}</p>
      </article>
    </>
  )
}
