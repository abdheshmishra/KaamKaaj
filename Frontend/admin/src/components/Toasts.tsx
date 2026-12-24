import styles from './Toasts.module.css'
import { useToasts } from './toast'

export function Toasts() {
  const toasts = useToasts()
  return (
    <div className={styles.stack} role="status" aria-live="polite">
      {toasts.map((t) => <div key={t.id} className={`${styles.toast} ${styles[t.tone]}`}>{t.message}</div>)}
    </div>
  )
}
