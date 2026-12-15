import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { buttonClass } from '../components/buttonClass'
import { EmptyState } from '../components/States'

/** C-25 My bookings. The list itself comes in step 5.4. */
export function BookingsPage() {
  const { t } = useTranslation()
  return (
    <>
      <h1>{t('bookings.title')}</h1>
      <EmptyState message={t('bookings.empty')}
        action={<Link className={buttonClass()} to="/">{t('bookings.emptyAction')}</Link>} />
    </>
  )
}
