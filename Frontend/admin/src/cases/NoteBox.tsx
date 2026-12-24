import { useState } from 'react'
import { ApiError, newIdempotencyKey } from '../api/client'
import { Button } from '../components/Button'
import { InlineError } from '../components/States'
import styles from '../components/Screens.module.css'
import { useOnline } from '../components/useOnline'

/** Internal note (staff only): 1–2,000 characters, one Idempotency-Key per note so a retry adds it once. */
export function NoteBox({ onSave }: { onSave: (body: string, key: string) => Promise<unknown> }) {
  const online = useOnline()
  const [text, setText] = useState('')
  const [key, setKey] = useState(newIdempotencyKey)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const body = text.trim()

  async function save() {
    if (!body) return
    setBusy(true)
    setError(null)
    try {
      await onSave(body, key)
      setText('')
      setKey(newIdempotencyKey())
    } catch (e) {
      setError(e)
      if (e instanceof ApiError && !e.isNetwork) setKey(newIdempotencyKey())
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className={styles.composer}>
      <label htmlFor="case-note" className="visually-hidden">Internal note</label>
      <textarea id="case-note" rows={3} maxLength={2000} value={text} onChange={(e) => setText(e.target.value)} placeholder="Add an internal note (only staff see it)" />
      <div className={styles.composerBar}>
        <small className="muted">{text.length}/2,000 · only staff see notes</small>
        <Button small busy={busy} disabled={!online || !body} onClick={save}>Add note</Button>
      </div>
      <InlineError error={error} />
    </div>
  )
}
