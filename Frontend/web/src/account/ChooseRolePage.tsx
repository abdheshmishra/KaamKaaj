import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { useMe } from '../auth/useMe'
import { buttonClass } from '../components/buttonClass'
import { formStyles } from '../components/formStyles'
import { ErrorState, LoadingState } from '../components/States'
import styles from './Account.module.css'

/**
 * A-04 Role switcher. The customer website always signs in as Customer; provider and company modes open in the same
 * web app with Phase 6 (provider web), so until then provider roles are listed but cannot be chosen here.
 */
export function ChooseRolePage() {
  const { t } = useTranslation()
  const me = useMe()
  if (me.isError) return <ErrorState error={me.error} onRetry={() => void me.refetch()} />
  if (!me.data) return <LoadingState />

  const roles = me.data.roles.map((r) => r.role).filter((role) => role !== 'Admin' && role !== 'SupportAgent')
  return (
    <>
      <h1>{t('roles.title')}</h1>
      <ul className={styles.list}>
        {roles.map((role) => (
          <li key={role} className={`${styles.card} ${styles.row}`}>
            <span>{t(`roles.name.${role}`)}</span>
            {role === me.data.activeRole
              ? <span className={`${styles.chip} ${styles.current}`}>{t('roles.current')}</span>
              : <span className={formStyles.helper}>{t('roles.providerLater')}</span>}
          </li>
        ))}
      </ul>
      {roles.length === 1 && <p className={formStyles.helper}>{t('roles.workWithUs')}</p>}
      <Link className={buttonClass('secondary')} to="/account">{t('common.back')}</Link>
    </>
  )
}
