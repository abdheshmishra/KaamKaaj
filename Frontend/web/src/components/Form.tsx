import { forwardRef, useId, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes } from 'react'
import styles from './Form.module.css'

interface FieldProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string
  helper?: ReactNode
  error?: string
  prefix?: string
}

/** Labelled text input with helper text and an error that screen readers announce (DESIGN_SYSTEM §5.1). */
export const TextField = forwardRef<HTMLInputElement, FieldProps>(function TextField(
  { label, helper, error, prefix, id, ...input }, ref) {
  const autoId = useId()
  const inputId = id ?? autoId
  const helperId = `${inputId}-helper`
  const errorId = `${inputId}-error`
  const describedBy = [helper ? helperId : null, error ? errorId : null].filter(Boolean).join(' ') || undefined
  const field = (
    <input ref={ref} id={inputId} className={styles.input} aria-invalid={error ? true : undefined}
      aria-describedby={describedBy} {...input} />
  )
  return (
    <div className={styles.field}>
      <label className={styles.label} htmlFor={inputId}>{label}</label>
      {prefix ? <div className={styles.prefixed}><span className={styles.prefix}>{prefix}</span>{field}</div> : field}
      {helper && <span id={helperId} className={styles.helper}>{helper}</span>}
      {error && <span id={errorId} className={styles.error} role="alert">{error}</span>}
    </div>
  )
})

interface SelectProps extends SelectHTMLAttributes<HTMLSelectElement> {
  label: string
  error?: string
  children: ReactNode
}

export const SelectField = forwardRef<HTMLSelectElement, SelectProps>(function SelectField(
  { label, error, id, children, ...select }, ref) {
  const autoId = useId()
  const selectId = id ?? autoId
  return (
    <div className={styles.field}>
      <label className={styles.label} htmlFor={selectId}>{label}</label>
      <select ref={ref} id={selectId} className={styles.select} aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${selectId}-error` : undefined} {...select}>
        {children}
      </select>
      {error && <span id={`${selectId}-error`} className={styles.error} role="alert">{error}</span>}
    </div>
  )
})

export const Checkbox = forwardRef<HTMLInputElement, InputHTMLAttributes<HTMLInputElement> & { label: ReactNode }>(
  function Checkbox({ label, id, ...input }, ref) {
    const autoId = useId()
    const inputId = id ?? autoId
    return (
      <div className={styles.check}>
        <input ref={ref} id={inputId} type="checkbox" {...input} />
        <label htmlFor={inputId}>{label}</label>
      </div>
    )
  })

/** A row of pill-shaped radio choices (e.g. Home / Work / Other). */
export function ChoiceGroup({ legend, name, options, value, onChange }: {
  legend: string
  name: string
  options: { value: string; label: string }[]
  value: string
  onChange: (value: string) => void
}) {
  return (
    <fieldset className={styles.choices}>
      <legend>{legend}</legend>
      {options.map((option) => (
        <label key={option.value} className={styles.choice}>
          <input type="radio" name={name} value={option.value} checked={value === option.value}
            onChange={() => onChange(option.value)} />
          {option.label}
        </label>
      ))}
    </fieldset>
  )
}

export function Banner({ tone, children }: { tone: 'danger' | 'warning' | 'info' | 'success'; children: ReactNode }) {
  return (
    <div className={`${styles.banner} ${styles[tone]}`} role={tone === 'danger' ? 'alert' : 'status'}>
      {children}
    </div>
  )
}


interface TextAreaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  label: string
  helper?: ReactNode
  error?: string
}

/** Multi-line text with a character counter when `maxLength` is set. */
export function TextArea({ label, helper, error, id, maxLength, value, ...input }: TextAreaProps) {
  const autoId = useId()
  const inputId = id ?? autoId
  const helperId = `${inputId}-helper`
  const errorId = `${inputId}-error`
  const count = typeof value === 'string' ? value.length : 0
  return (
    <div className={styles.field}>
      <label className={styles.label} htmlFor={inputId}>{label}</label>
      <textarea id={inputId} className={`${styles.input} ${styles.textarea}`} aria-invalid={error ? true : undefined}
        aria-describedby={[helperId, error ? errorId : null].filter(Boolean).join(' ')} maxLength={maxLength}
        value={value} {...input} />
      <span id={helperId} className={styles.helper}>
        {helper}{helper && maxLength ? ' · ' : ''}{maxLength ? `${count}/${maxLength}` : ''}
      </span>
      {error && <span id={errorId} className={styles.error} role="alert">{error}</span>}
    </div>
  )
}
