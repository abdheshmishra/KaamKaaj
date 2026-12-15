import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { ApiError } from '../api/client'
import { Button } from './Button'
import { buttonClass } from './buttonClass'
import styles from './States.module.css'
import { useOnline } from './useOnline'

/** First load: a skeleton of the final layout (DESIGN_SYSTEM §5.2). */
export function LoadingState() {
  const { t } = useTranslation()
  return (
    <div className={styles.skeleton} role="status" aria-live="polite">
      <span className="visually-hidden">{t('state.loading')}</span>
      <div className={styles.bar} />
      <div className={styles.bar} />
      <div className={styles.bar} />
    </div>
  )
}

export function EmptyState({ message, action }: { message: string; action?: ReactNode }) {
  return (
    <div className={styles.state}>
      <p>{message}</p>
      {action && <div className={styles.actions}>{action}</div>}
    </div>
  )
}

/**
 * Any failed load. 403 never says whether the record exists; 404 offers to go back; others offer Retry and show the
 * reference (traceId) support asks for.
 */
export function ErrorState({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const { t } = useTranslation()
  const status = error instanceof ApiError ? error.status : -1

  if (status === 403) {
    return (
      <div className={styles.state} role="alert">
        <h2>{t('state.forbiddenTitle')}</h2>
        <div className={styles.actions}><Link className={buttonClass()} to="/">{t('state.goHome')}</Link></div>
      </div>
    )
  }

  if (status === 404) {
    return (
      <div className={styles.state} role="alert">
        <h2>{t('state.notFoundTitle')}</h2>
        <div className={styles.actions}>
          <Button variant="secondary" onClick={() => history.back()}>{t('state.goBack')}</Button>
        </div>
      </div>
    )
  }

  const reference = error instanceof ApiError ? error.traceId : null
  return (
    <div className={styles.state} role="alert">
      <h2>{t('state.errorTitle')}</h2>
      <p className={styles.muted}>{t('state.errorBody')}</p>
      {reference && <p className={styles.reference}>{reference}</p>}
      {onRetry && <div className={styles.actions}><Button onClick={onRetry}>{t('state.retry')}</Button></div>}
    </div>
  )
}

/** Shown at the top of every page while offline. */
export function OfflineBanner() {
  const { t } = useTranslation()
  const online = useOnline()
  if (online) return null
  return <div className={styles.offline} role="status">{t('state.offline')}</div>
}
