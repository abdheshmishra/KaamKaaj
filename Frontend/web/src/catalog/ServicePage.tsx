import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'
import { catalogApi } from '../api/catalog'
import { buttonClass } from '../components/buttonClass'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatMoney } from '../format/format'
import styles from './Catalog.module.css'
import { priceExplained } from './price'

/**
 * C-04 Service detail: how the price works, what's included, the visit fee in the admin's own words (FR-CAT-005),
 * cancellation and pay-after-work notes. "Book now" starts the booking flow; "Get quotes" starts a quote request (step 5.5).
 */
export function ServicePage() {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const { serviceId = '' } = useParams()
  const service = useQuery({
    queryKey: ['service', serviceId, i18n.language], queryFn: () => catalogApi.service(serviceId),
  })

  if (service.isPending) return <LoadingState />
  if (service.isError) return <ErrorState error={service.error} onRetry={() => void service.refetch()} />
  const s = service.data
  if (!s.isActive) {
    return <EmptyState message={t('service.inactive')}
      action={<Link className={buttonClass()} to={`/categories/${s.category.categoryId}`}>{t('service.otherServices')}</Link>} />
  }

  return (
    <>
      <Link className={styles.crumb} to={`/categories/${s.category.categoryId}`}>{s.category.name}</Link>
      <h1>{s.name}</h1>
      {s.description && <p>{s.description}</p>}
      <section className={styles.box}>
        <h2>{t('service.howPrice')}</h2>
        <p>{priceExplained(t, s, i18n.language)}</p>
      </section>
      {s.whatsIncluded && (
        <section className={styles.box}>
          <h2>{t('service.included')}</h2>
          <p style={{ whiteSpace: 'pre-line' }}>{s.whatsIncluded}</p>
        </section>
      )}
      {s.visitFee !== null && (
        <section className={styles.box}>
          <h2>{t('service.visitFee')}</h2>
          <p className={styles.price}>{formatMoney(s.visitFee, i18n.language)}</p>
          {s.feeDisclosure && <p>{s.feeDisclosure}</p>}
        </section>
      )}
      <section className={styles.box}>
        <h2>{t('service.cancellation')}</h2>
        <p>{t('service.cancellationText')}</p>
        <p>{t('service.payAfter')}</p>
      </section>
      <div className={styles.actionBar}>
        {s.bookingMode !== 'Quotation' && (online
          ? <Link className={buttonClass()} to={`/services/${s.serviceId}/book`}>{t('service.bookNow')}</Link>
          : <p className={styles.muted}>{t('service.offline')}</p>)}
        {s.bookingMode !== 'FixedPrice' && (online
          ? <Link className={buttonClass(s.bookingMode === 'Both' ? 'secondary' : 'primary')} to={`/services/${s.serviceId}/quotes/new`}>{t('service.getQuotes')}</Link>
          : s.bookingMode === 'Quotation' && <p className={styles.muted}>{t('service.offline')}</p>)}
      </div>
    </>
  )
}
