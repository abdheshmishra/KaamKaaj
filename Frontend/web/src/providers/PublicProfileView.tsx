import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import type { PublicProfile } from '../api/catalog'
import { rateText } from '../catalog/price'
import { Button } from '../components/Button'
import { formatMonthYear } from '../format/dates'
import { formatNumber } from '../format/format'
import { localDigits } from '../i18n'
import { Badges, Rating } from './ProviderBits'
import styles from './Providers.module.css'

/**
 * What customers see of a provider (C-07): photo, name, type, member since, labels, rating, jobs, bio, services with
 * rates and areas served. Never phone, full name or address (FR-WRK-011). Used on C-07 and the provider's own
 * "Public view" (P-18), so both always match.
 */
export function PublicProfileView({ p }: { p: PublicProfile }) {
  const { t, i18n } = useTranslation()
  const [allAreas, setAllAreas] = useState(false)
  const areas = allAreas ? p.areas : p.areas.slice(0, 5)
  return (
    <>
      <div className={styles.top} style={{ marginBottom: 'var(--space-3)' }}>
        {p.photo ? <img className={`${styles.avatar} ${styles.bigAvatar}`} src={p.photo.url} alt="" />
          : <span className={`${styles.avatar} ${styles.bigAvatar}`} aria-hidden="true">{p.displayName.charAt(0)}</span>}
        <div>
          <h1 style={{ margin: 0 }}>{p.displayName}</h1>
          <p className={styles.meta}>
            <span>{t(`providers.${p.type === 'Company' ? 'company' : 'individual'}`)}</span>
            {p.memberSince && <span>{t('provider.memberSince', { date: formatMonthYear(p.memberSince, i18n.language) })}</span>}
          </p>
        </div>
      </div>
      {!p.isBookable && <p className={styles.meta}>{t('provider.notTakingBookings')}</p>}
      <Badges explain badges={p.badges} />
      <p className={styles.meta}>
        <Rating average={p.ratingAverage} count={p.ratingCount} isNew={p.isNew} />
        <span>{t('provider.jobs', { count: p.completedJobCount, n: formatNumber(p.completedJobCount, i18n.language) })}</span>
      </p>
      {p.bio && <p style={{ whiteSpace: 'pre-line' }}>{p.bio}</p>}

      <section className="section" aria-labelledby="rates-title" style={{ marginTop: 'var(--space-6)' }}>
        <h2 id="rates-title">{t('provider.services')}</h2>
        {p.services.length === 0 ? <p>{t('provider.noServices')}</p> : (
          <ul className={styles.rows}>
            {p.services.map((s) => (
              <li key={s.serviceId}>
                <span>{s.name}<br /><span className={styles.meta}>{s.categoryName}</span></span>
                <span className={styles.price} style={{ margin: 0, textAlign: 'end' }}>
                  {s.rate === null ? t('price.byQuote') : rateText(t, s.rate, s.priceBasis, s.unitName, i18n.language)}
                  {s.priceBasis === 'PerHour' && s.minHours ? <><br /><span className={styles.meta}>{t('provider.minHours', { n: formatNumber(s.minHours, i18n.language) })}</span></> : null}
                </span>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section aria-labelledby="areas-title" style={{ marginTop: 'var(--space-6)' }}>
        <h2 id="areas-title">{t('provider.areas')}</h2>
        <ul className={styles.rows}>
          {areas.map((a) => (
            <li key={a.municipalityId}>
              <span>{a.municipalityName}</span>
              <span className={styles.meta}>{t('provider.wards', { list: a.wardNos.map((w) => localDigits(w, i18n.language)).join(', ') })}</span>
            </li>
          ))}
        </ul>
        {p.areas.length > 5 && !allAreas && <Button variant="secondary" onClick={() => setAllAreas(true)}>{t('provider.showAll')}</Button>}
      </section>
    </>
  )
}
