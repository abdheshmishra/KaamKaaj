import { useTranslation } from 'react-i18next'
import { Link, Navigate, useNavigate } from 'react-router'
import { useSession } from '../api/session'
import { useMe, useSignOut } from '../auth/useMe'
import { buttonClass } from '../components/buttonClass'
import { Button } from '../components/Button'
import { formStyles } from '../components/formStyles'
import { ErrorState, LoadingState } from '../components/States'
import styles from './Account.module.css'

/**
 * A-06 Account restricted / suspended / closed. The reason comes only from the server's user-safe field (FR-TRS-002).
 * Contact support, cases and payments arrive with their own steps (5.7, Phase 9); until then the support hours show.
 */
export function AccountStatusPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const session = useSession()
  const me = useMe()
  const signOut = useSignOut()

  if (session.status === 'signedOut') return <Navigate to="/sign-in" replace />
  if (me.isError) return <ErrorState error={me.error} onRetry={() => void me.refetch()} />
  if (!me.data) return <LoadingState />

  const status = me.data.status
  if (status === 'Active' || status === 'PendingProfile') return <Navigate to="/" replace />
  const kind = status === 'Restricted' ? 'restricted' : status === 'Suspended' ? 'suspended' : 'closed'
  const reason = me.data.restriction?.reason

  return (
    <>
      <span className={`${styles.chip} ${styles[kind]}`}>{t(`status.chip.${kind}`)}</span>
      <h1>{t(`status.title.${kind}`)}</h1>
      <p>{reason ?? t('status.noReason')}</p>
      {kind !== 'closed' && (
        <>
          <h2>{t('status.canStillDo')}</h2>
          <ul>{(t(`status.allowed.${kind}`, { returnObjects: true }) as string[]).map((item) => <li key={item}>{item}</li>)}</ul>
          <p className={formStyles.helper}>{t('status.supportHours')}</p>
        </>
      )}
      <div className={formStyles.actions}>
        {kind === 'restricted' && <Link className={buttonClass()} to="/bookings">{t('status.goToBookings')}</Link>}
        <Button variant="secondary" onClick={() => void signOut().then(() => navigate('/welcome', { replace: true }))}>
          {t('account.signOut')}
        </Button>
      </div>
    </>
  )
}
