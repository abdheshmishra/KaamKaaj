import { useTranslation } from 'react-i18next'
import { halfHours } from '../../apply/week'
import { SelectField, TextField } from '../../components/Form'
import type { VisitTime } from './quoteDraft'
import styles from './Jobs.module.css'

/** The visit time the provider proposes: a day inside the customer's dates, then a start and end time (Nepal time). */
export function VisitTimeFields({ value, onChange, min, max, errors }: {
  value: VisitTime
  onChange: (next: VisitTime) => void
  min: string
  max: string
  errors: { day?: string; end?: string }
}) {
  const { t } = useTranslation()
  return (
    <div className={styles.three}>
      <TextField label={t('jobs.visit.day')} type="date" min={min} max={max} value={value.day} error={errors.day}
        onChange={(e) => onChange({ ...value, day: e.target.value })} />
      <SelectField label={t('jobs.visit.from')} value={value.start} onChange={(e) => onChange({ ...value, start: e.target.value })}>
        {halfHours.map((h) => <option key={h} value={h}>{h}</option>)}
      </SelectField>
      <SelectField label={t('jobs.visit.to')} value={value.end} error={errors.end} onChange={(e) => onChange({ ...value, end: e.target.value })}>
        {halfHours.map((h) => <option key={h} value={h}>{h}</option>)}
      </SelectField>
    </div>
  )
}
