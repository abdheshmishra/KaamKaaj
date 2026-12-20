import { useTranslation } from 'react-i18next'
import { SelectField, TextArea } from '../../components/Form'
import type { ReasonValue } from './reasons'

/** A reason from a server list (labels `jobs.reason.*` / `jobs.cancelReason.*`) and a note; "Other" asks for the note. */
export function ReasonPicker({ list, codes, value, onChange, optional = false, errors }: {
  list: 'reason' | 'cancelReason'
  codes: readonly string[]
  value: ReasonValue
  onChange: (next: ReasonValue) => void
  optional?: boolean
  errors: { code?: string; note?: string }
}) {
  const { t } = useTranslation()
  return (
    <>
      <SelectField label={optional ? t('jobs.reasonOptional') : t('jobs.reasonLabel')} value={value.code} error={errors.code}
        onChange={(e) => onChange({ ...value, code: e.target.value })}>
        <option value="">{optional ? t('jobs.noReason') : t('jobs.chooseReason')}</option>
        {codes.map((c) => <option key={c} value={c}>{t(`jobs.${list}.${c}`)}</option>)}
      </SelectField>
      <TextArea label={value.code === 'other' && !optional ? t('jobs.noteRequired') : t('jobs.noteOptional')} maxLength={500}
        value={value.note} error={errors.note} onChange={(e) => onChange({ ...value, note: e.target.value })} rows={3} />
    </>
  )
}
