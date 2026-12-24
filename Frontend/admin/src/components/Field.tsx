import { useId, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes, type TextareaHTMLAttributes } from 'react'
import styles from './Field.module.css'

interface FieldProps { label: string; error?: string | null; hint?: ReactNode; optional?: boolean }

/** Label above, hint or error below; the hint / error is the control's description, not part of its name. */
function useField({ label, error, hint, optional }: FieldProps) {
  const id = useId()
  const noteId = `${id}-note`
  const note = error ?? hint
  return {
    control: { id, 'aria-invalid': !!error, 'aria-describedby': note ? noteId : undefined },
    wrap: (child: ReactNode) => (
      <div className={styles.field}>
        <label htmlFor={id} className={styles.label}>{label}{optional && <em className="muted"> (optional)</em>}</label>
        {child}
        {error ? <small id={noteId} className={styles.error}>{error}</small> : hint ? <small id={noteId} className="muted">{hint}</small> : null}
      </div>
    ),
  }
}

export function TextField({ label, error, hint, optional, ...input }: FieldProps & InputHTMLAttributes<HTMLInputElement>) {
  const f = useField({ label, error, hint, optional })
  return f.wrap(<input className={styles.input} {...f.control} {...input} />)
}

export function TextArea({ label, error, hint, optional, ...input }: FieldProps & TextareaHTMLAttributes<HTMLTextAreaElement>) {
  const f = useField({ label, error, hint, optional })
  return f.wrap(<textarea className={styles.input} rows={3} {...f.control} {...input} />)
}

export function SelectField({ label, error, hint, optional, children, ...input }: FieldProps & SelectHTMLAttributes<HTMLSelectElement>) {
  const f = useField({ label, error, hint, optional })
  return f.wrap(<select className={styles.input} {...f.control} {...input}>{children}</select>)
}
