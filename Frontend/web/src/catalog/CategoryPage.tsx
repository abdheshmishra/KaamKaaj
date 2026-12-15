import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'
import { catalogApi } from '../api/catalog'
import { EmptyState, ErrorState, LoadingState } from '../components/States'
import styles from './Catalog.module.css'
import { priceLine } from './price'

/** C-03 Services in a category, with booking type tags and the starting price. */
export function CategoryPage() {
  const { t, i18n } = useTranslation()
  const { categoryId = '' } = useParams()
  const services = useQuery({
    queryKey: ['category-services', categoryId, i18n.language], queryFn: () => catalogApi.categoryServices(categoryId),
  })

  if (services.isPending) return <LoadingState />
  if (services.isError) return <ErrorState error={services.error} onRetry={() => void services.refetch()} />
  const { category, items } = services.data
  return (
    <>
      <Link className={styles.crumb} to="/">{t('nav.home')}</Link>
      <h1>{category.name}</h1>
      {category.description && <p>{category.description}</p>}
      {items.length === 0 ? <EmptyState message={t('category.empty')} /> : (
        <ul className={styles.cards}>
          {items.map((service) => (
            <li key={service.serviceId}>
              <Link className={styles.card} to={`/services/${service.serviceId}`}>
                <p className={styles.cardTitle}>{service.name}</p>
                {service.description && <p className={styles.muted}>{service.description}</p>}
                <p className={styles.price}>{priceLine(t, service, i18n.language)}</p>
                <div className={styles.tags}>
                  {service.bookingMode !== 'Quotation' && <span className={styles.tag}>{t('category.fixedPrice')}</span>}
                  {service.bookingMode !== 'FixedPrice' && <span className={styles.tag}>{t('category.getQuotes')}</span>}
                </div>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
