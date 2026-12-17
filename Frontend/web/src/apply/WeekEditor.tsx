import { useTranslation } from 'react-i18next'
import type { DayHours } from '../api/applications'
import { Button } from '../components/Button'
import { Checkbox, SelectField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { localDigits } from '../i18n'
import styles from './Apply.module.css'
import { dayName, halfHours } from './week'

/** Weekly hours editor (P-07): each day on or off, up to four times a day, and "copy to all working days". */
export function WeekEditor({ week, onChange }: { week: DayHours[]; onChange: (next: DayHours[]) => void }) {
  const { t, i18n } = useTranslation()
  const name = (d: number) => dayName(d, i18n.language)
  const update = (d: number, ranges: DayHours['ranges']) => onChange(week.map((x) => (x.dayOfWeek === d ? { ...x, ranges } : x)))
  const first = week.find((d) => d.ranges.length > 0)

  return (
    <>
      <div className={styles.section}>
        {week.map((d) => (
          <div key={d.dayOfWeek} className={styles.day}>
            <div className={styles.dayHead}>
              <Checkbox label={<strong>{name(d.dayOfWeek)}</strong>} checked={d.ranges.length > 0}
                onChange={(e) => update(d.dayOfWeek, e.target.checked ? [{ start: '09:00', end: '17:00' }] : [])} />
              {d.ranges.length === 0 && <span className={styles.muted}>{t('apply.hours.off')}</span>}
            </div>
            {d.ranges.map((r, i) => (
              <div key={i} className={styles.range}>
                <SelectField label={t('apply.hours.from')} value={r.start}
                  onChange={(e) => update(d.dayOfWeek, d.ranges.map((x, j) => (j === i ? { ...x, start: e.target.value } : x)))}>
                  {halfHours.map((time) => <option key={time} value={time}>{localDigits(time, i18n.language)}</option>)}
                </SelectField>
                <SelectField label={t('apply.hours.to')} value={r.end}
                  onChange={(e) => update(d.dayOfWeek, d.ranges.map((x, j) => (j === i ? { ...x, end: e.target.value } : x)))}>
                  {halfHours.slice(1).map((time) => <option key={time} value={time}>{localDigits(time, i18n.language)}</option>)}
                </SelectField>
                <button type="button" className={formStyles.linkButton}
                  aria-label={t('apply.hours.removeNamed', { day: name(d.dayOfWeek) })}
                  onClick={() => update(d.dayOfWeek, d.ranges.filter((_, j) => j !== i))}>{t('photos.remove')}</button>
              </div>
            ))}
            {d.ranges.length > 0 && d.ranges.length < 4 && (
              <button type="button" className={formStyles.linkButton}
                onClick={() => update(d.dayOfWeek, [...d.ranges, { start: '18:00', end: '20:00' }])}>{t('apply.hours.addRange')}</button>
            )}
          </div>
        ))}
      </div>
      {first && (
        <Button variant="secondary" onClick={() => onChange(week.map((d) => (d.ranges.length ? { ...d, ranges: first.ranges } : d)))}>
          {t('apply.hours.copy', { day: name(first.dayOfWeek) })}
        </Button>
      )}
    </>
  )
}
