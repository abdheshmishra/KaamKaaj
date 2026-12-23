import { lazy, Suspense, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { formStyles } from '../components/formStyles'
import styles from './Maps.module.css'
import type { Pin } from './PinMap'

const PinMap = lazy(() => import('./PinMap'))

/** Rough box around Nepal, the same as the server's (D-102), so a location abroad is caught before saving. */
const inNepal = (pin: Pin) => pin.latitude >= 26.3 && pin.latitude <= 30.5 && pin.longitude >= 80 && pin.longitude <= 88.3

type LocateState = 'idle' | 'asking' | 'denied' | 'failed' | 'abroad'

/**
 * Optional map pin on the address form (C-11, D-020, D-102). The map opens only when asked for; the browser is
 * asked for the location only when "Use my current location" is tapped, after the text above it says why.
 */
export function PinPicker({ value, onChange, error }: {
  value: Pin | null
  onChange: (pin: Pin | null) => void
  error?: string
}) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(value !== null)
  const [locate, setLocate] = useState<LocateState>('idle')
  const canLocate = typeof navigator !== 'undefined' && 'geolocation' in navigator

  function locateMe() {
    setLocate('asking')
    setOpen(true)
    navigator.geolocation.getCurrentPosition(
      (position) => {
        const pin = {
          latitude: Math.round(position.coords.latitude * 1e6) / 1e6,
          longitude: Math.round(position.coords.longitude * 1e6) / 1e6,
        }
        if (!inNepal(pin)) {
          setLocate('abroad')
          return
        }
        setLocate('idle')
        onChange(pin)
      },
      (failure) => setLocate(failure.code === failure.PERMISSION_DENIED ? 'denied' : 'failed'),
      { enableHighAccuracy: true, timeout: 15000, maximumAge: 60000 },
    )
  }

  const message = locate === 'denied' ? t('maps.denied')
    : locate === 'failed' ? t('maps.failed')
      : locate === 'abroad' ? t('maps.abroad')
        : undefined

  return (
    <section className={styles.picker} aria-labelledby="pin-title">
      <h2 id="pin-title">{t('maps.title')}</h2>
      <p className={[styles.status, value ? styles.set : ''].join(' ')} role="status">
        {value ? t('maps.pinSet') : t('maps.noPin')}
      </p>
      <p className={formStyles.helper}>{t('maps.why')}</p>
      {open && (
        <Suspense fallback={<div className={styles.mapLoading}>{t('maps.loading')}</div>}>
          <PinMap value={value} onChange={onChange} label={t('maps.mapLabel')} />
        </Suspense>
      )}
      {open && <p className={formStyles.helper}>{t('maps.howTo')}</p>}
      {message && <p className={formStyles.error} role="alert">{message}</p>}
      {error && <p className={formStyles.error} role="alert">{error}</p>}
      <div className={styles.actions}>
        {!open && (
          <button type="button" className={formStyles.linkButton} onClick={() => setOpen(true)}>
            {t('maps.open')}
          </button>
        )}
        {canLocate && (
          <button type="button" className={formStyles.linkButton} onClick={locateMe} disabled={locate === 'asking'}>
            {locate === 'asking' ? t('maps.locating') : t('maps.useLocation')}
          </button>
        )}
        {value && (
          <button type="button" className={formStyles.linkButton} onClick={() => onChange(null)}>
            {t('maps.remove')}
          </button>
        )}
      </div>
    </section>
  )
}
