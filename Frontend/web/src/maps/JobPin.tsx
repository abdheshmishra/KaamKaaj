import { lazy, Suspense } from 'react'
import { useTranslation } from 'react-i18next'
import { mapsLink } from './mapsLink'
import styles from './Maps.module.css'

const PinMap = lazy(() => import('./PinMap'))

/**
 * The customer's pin on the job page (D-102): the server sends it only inside the contact window, so this shows
 * whenever it is there. A small map that can't be changed, and "Open in maps".
 */
export function JobPin({ latitude, longitude }: { latitude: number; longitude: number }) {
  const { t } = useTranslation()
  return (
    <div className={styles.jobPin}>
      <Suspense fallback={<div className={[styles.mapLoading, styles.small].join(' ')}>{t('maps.loading')}</div>}>
        <PinMap value={{ latitude, longitude }} label={t('maps.jobMapLabel')} compact />
      </Suspense>
      <a href={mapsLink(latitude, longitude)} target="_blank" rel="noopener noreferrer">{t('maps.openInMaps')}</a>
    </div>
  )
}
