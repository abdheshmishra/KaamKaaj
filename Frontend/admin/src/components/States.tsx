import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { ApiError } from '../api/client'
import { Button } from './Button'
import { buttonClass } from './buttonClass'
import styles from './States.module.css'
import { useOnline } from './useOnline'

/** First load: a skeleton of rows (DESIGN_SYSTEM §5.2). */
export function LoadingState({ rows = 6, label = 'Loading' }: { rows?: number; label?: string }) {
  return (
    <div className={styles.skeleton} role="status" aria-live="polite">
      <span className="visually-hidden">{label}</span>
      {Array.from({ length: rows }, (_, i) => <div key={i} className={styles.bar} style={{ width: `${92 - (i % 3) * 14}%` }} />)}
    </div>
  )
}

export function EmptyState({ title, message, action }: { title?: string; message: string; action?: ReactNode }) {
  return (
    <div className={styles.state}>
      <div className={styles.emptyMark} aria-hidden="true" />
      {title && <h2>{title}</h2>}
      <p className="muted">{message}</p>
      {action && <div className={styles.actions}>{action}</div>}
    </div>
  )
}

/** "You don't have access to this" — never says whether the record exists. */
export function NoAccess({ home = '/' }: { home?: string }) {
  return (
    <div className={styles.state} role="alert">
      <div className={styles.lock} aria-hidden="true">🔒</div>
      <h2>You don't have access to this</h2>
      <p className="muted">Ask an administrator with staff management access if you need it.</p>
      <div className={styles.actions}><Link className={buttonClass()} to={home}>Go to dashboard</Link></div>
    </div>
  )
}

/** Any failed load: 403 → no access, 404 → back, others → Retry with the reference support asks for. */
export function ErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const status = error instanceof ApiError ? error.status : -1
  if (status === 403) return <NoAccess />
  if (status === 404) {
    return (
      <div className={styles.state} role="alert">
        <h2>We couldn't find this</h2>
        <div className={styles.actions}><Button variant="secondary" onClick={() => history.back()}>Go back</Button></div>
      </div>
    )
  }
  const network = error instanceof ApiError && error.isNetwork
  const reference = error instanceof ApiError ? error.traceId : null
  return (
    <div className={styles.state} role="alert">
      <h2>{network ? "Couldn't reach the server" : 'Something went wrong'}</h2>
      <p className="muted">{network ? 'Check the connection and try again.' : 'Please try again. If it keeps happening, tell support the reference below.'}</p>
      {reference && <p className={styles.reference}>Reference: {reference}</p>}
      {onRetry && <div className={styles.actions}><Button onClick={onRetry}>Retry</Button></div>}
    </div>
  )
}

/** A short error line for forms and dialogs, with the reference when there is one. */
export function InlineError({ error }: { error: unknown }) {
  if (!error) return null
  const message = error instanceof ApiError
    ? (error.isNetwork ? "Couldn't reach the server. Check the connection." : error.message || 'Something went wrong.')
    : 'Something went wrong.'
  const reference = error instanceof ApiError ? error.traceId : null
  return (
    <div className={styles.inline} role="alert">
      {message}{reference && <span className={styles.reference}> Reference: {reference}</span>}
    </div>
  )
}

export function OfflineBanner() {
  const online = useOnline()
  if (online) return null
  return <div className={styles.offline} role="status">You're offline. Showing the last loaded information. Actions need a connection.</div>
}
