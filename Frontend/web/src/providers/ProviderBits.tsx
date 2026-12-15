import { useTranslation } from 'react-i18next'
import type { BadgeType } from '../api/catalog'
import { formatNumber } from '../format/format'
import styles from './Providers.module.css'

/** Verification labels. Each says exactly what was checked when opened (FR-TRS-001, D-013). */
export function Badges({ badges, explain = false }: { badges: { badge: BadgeType; categoryName?: string | null }[]; explain?: boolean }) {
  const { t } = useTranslation()
  const shown = badges.filter((b) => b.badge !== 'PhoneVerified')
  if (shown.length === 0) return null
  if (!explain) {
    return (
      <ul className={styles.badges} aria-label={t('provider.labels')}>
        {shown.map((b, i) => <li key={`${b.badge}-${i}`} className={styles.badge}>✓ {t(`badge.${b.badge}.name`)}</li>)}
      </ul>
    )
  }
  return (
    <div className={styles.badgeList}>
      {shown.map((b, i) => (
        <details key={`${b.badge}-${i}`} className={styles.badgeDetails}>
          <summary className={styles.badge}>
            ✓ {t(`badge.${b.badge}.name`)}{b.categoryName ? ` — ${b.categoryName}` : ''}
          </summary>
          <p>{t(`badge.${b.badge}.what`)}</p>
        </details>
      ))}
    </div>
  )
}

/** "★ 4.6 · 23 reviews", or "New" while there are fewer than 3 reviews (D-022). */
export function Rating({ average, count, isNew }: { average: number | null; count: number; isNew: boolean }) {
  const { t, i18n } = useTranslation()
  if (isNew || average === null) return <span className={styles.new}>{t('provider.new')}</span>
  return (
    <span aria-label={t('provider.ratingLabel', { rating: average.toFixed(1), count })}>
      ★ {formatNumber(average, i18n.language)} · {t('provider.reviews', { count, n: formatNumber(count, i18n.language) })}
    </span>
  )
}
