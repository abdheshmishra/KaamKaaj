import { useId, useState, type ReactNode } from 'react'
import { ApiError, newIdempotencyKey } from '../api/client'
import type { Reason } from '../api/endpoints'
import { Button } from './Button'
import { type ButtonVariant } from './buttonClass'
import { Dialog } from './Dialog'
import { InlineError } from './States'
import { isConflict, loggedNotice, type ReasonOption } from './dialogRules'
import styles from './SensitiveDialog.module.css'
import { useOnline } from './useOnline'


/**
 * The sensitive-action dialog (admin specs §0): restates the consequence, asks for a reason (picker where a list
 * exists, plus 10–1,000 characters of text), shows the logged notice, and sends one Idempotency-Key per opening so a
 * retry is done only once. A 409 / 412 offers "Reload" instead of guessing.
 */
export function SensitiveDialog({ open, title, consequence, actionLabel, variant = 'primary', reasons, reasonRequired = true,
  textLabel = 'Details', textHint, children, onConfirm, onClose, onReload, minText = 10, canConfirm = true }: {
  open: boolean
  title: string
  consequence: ReactNode
  actionLabel: string
  variant?: ButtonVariant
  reasons?: ReasonOption[]
  reasonRequired?: boolean
  textLabel?: string
  textHint?: string
  children?: ReactNode
  onConfirm: (reason: Reason, idempotencyKey: string) => Promise<unknown>
  onClose: () => void
  onReload?: () => void
  minText?: number
  canConfirm?: boolean
}) {
  const online = useOnline()
  const id = useId()
  const [code, setCode] = useState('')
  const [text, setText] = useState('')
  const [key, setKey] = useState(newIdempotencyKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const [touched, setTouched] = useState(false)

  const trimmed = text.trim()
  const textError = reasonRequired && (trimmed.length < minText || trimmed.length > 1000)
    ? `Write at least ${minText} characters (up to 1,000).` : null
  const codeError = reasons && reasons.length > 0 && !code ? 'Choose a reason.' : null

  function close() {
    if (busy) return
    setCode('')
    setText('')
    setError(null)
    setTouched(false)
    setKey(newIdempotencyKey())
    onClose()
  }

  async function confirm() {
    setTouched(true)
    if (textError || codeError || !canConfirm) return
    setBusy(true)
    setError(null)
    try {
      await onConfirm({ code: code || null, text: trimmed }, key)
      setBusy(false)
      setCode('')
      setText('')
      setTouched(false)
      setKey(newIdempotencyKey())
      onClose()
    } catch (e) {
      setBusy(false)
      setError(e)
      // A refused request did nothing: a new attempt is a new action.
      if (e instanceof ApiError && !e.isNetwork) setKey(newIdempotencyKey())
    }
  }

  const conflict = isConflict(error)
  return (
    <Dialog open={open} title={title} onClose={close} busy={busy}
      footer={<>
        <Button variant="secondary" onClick={close} disabled={busy}>Cancel</Button>
        {conflict && onReload
          ? <Button onClick={() => { close(); onReload() }}>Reload</Button>
          : <Button variant={variant} busy={busy} onClick={confirm} disabled={!online || !canConfirm}>{actionLabel}</Button>}
      </>}>
      <div className={styles.consequence}>{consequence}</div>
      {children}
      {reasons && reasons.length > 0 && (
        <div className={styles.field}>
          <label htmlFor={`${id}-code`}>Reason</label>
          <select id={`${id}-code`} value={code} onChange={(e) => setCode(e.target.value)} aria-invalid={touched && !!codeError}
            aria-describedby={touched && codeError ? `${id}-code-note` : undefined}>
            <option value="">Choose a reason</option>
            {reasons.map((r) => <option key={r.code} value={r.code}>{r.label}</option>)}
          </select>
          {touched && codeError && <small id={`${id}-code-note`} className={styles.error}>{codeError}</small>}
        </div>
      )}
      <div className={styles.field}>
        <label htmlFor={`${id}-text`}>{textLabel}{!reasonRequired && <em className="muted"> (optional)</em>}</label>
        <textarea id={`${id}-text`} rows={3} value={text} maxLength={1000} onChange={(e) => setText(e.target.value)}
          aria-invalid={touched && !!textError} aria-describedby={`${id}-text-note`} />
        <span id={`${id}-text-note`}>
          {textHint && <small className="muted">{textHint}</small>}
          {touched && textError && <small className={styles.error}> {textError}</small>}
        </span>
      </div>
      <p className={styles.notice}>{loggedNotice}</p>
      {!online && <p className={styles.error}>Needs a connection.</p>}
      {conflict
        ? <div className={styles.conflict} role="alert">This record changed since you opened it. Reload to see the latest version.</div>
        : <InlineError error={error} />}
    </Dialog>
  )
}
