import { useTranslation } from 'react-i18next'

/** C-02 Home. Categories, search and recent bookings come in step 5.3. */
export function HomePage() {
  const { t } = useTranslation()
  return (
    <>
      <h1>{t('home.title')}</h1>
      <p>{t('home.intro')}</p>
    </>
  )
}
