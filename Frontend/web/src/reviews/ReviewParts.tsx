import { useTranslation } from 'react-i18next'
import { formatDay } from '../format/dates'
import { nepalDateOf } from '../format/format'
import { localDigits } from '../i18n'
import type { ReviewReply } from '../api/reviews'
import styles from './Reviews.module.css'

/** "★★★★☆" with a spoken label ("4 out of 5 stars"). */
export function Stars({ rating }: { rating: number }) {
  const { t, i18n } = useTranslation()
  return (
    <span className={styles.stars} role="img" aria-label={t('reviews.starsLabel', { n: localDigits(rating, i18n.language) })}>
      {'★'.repeat(rating)}{'☆'.repeat(5 - rating)}
    </span>
  )
}

/** Five radio buttons drawn as stars, with the meaning of the chosen number underneath. */
export function StarPicker({ value, onChange }: { value: number; onChange: (rating: number) => void }) {
  const { t, i18n } = useTranslation()
  return (
    <fieldset className={styles.picker}>
      <legend>{t('reviews.ratingLegend')}</legend>
      <div className={styles.pickerStars}>
        {[1, 2, 3, 4, 5].map((n) => (
          <label key={n} className={`${styles.star} ${n <= value ? styles.on : ''}`}>
            <input type="radio" name="rating" value={n} checked={value === n} onChange={() => onChange(n)}
              aria-label={t('reviews.starsLabel', { n: localDigits(n, i18n.language) })} />
            <span aria-hidden="true">★</span>
          </label>
        ))}
      </div>
      <p className={styles.pickerText} aria-live="polite">{value ? t(`reviews.meaning.${value}`) : ''}</p>
    </fieldset>
  )
}

/** The provider's public answer, indented under the review. */
export function Reply({ reply, name }: { reply: ReviewReply; name: string }) {
  const { t, i18n } = useTranslation()
  return (
    <div className={styles.reply}>
      <p className={styles.muted}>{t('reviews.replyFrom', { name })} · {formatDay(nepalDateOf(reply.createdAtUtc), i18n.language)}</p>
      <p className={styles.comment}>{reply.body}</p>
    </div>
  )
}
