import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import type { RoleId } from '../api/account'
import { isProviderRole } from '../api/work'
import { useMe } from '../auth/useMe'
import { useSwitchRole } from '../auth/useSwitchRole'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { Banner } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import styles from './Account.module.css'

/**
 * A-04 Role switcher. Everyone can book as a customer; people with a provider role can open provider mode in the
 * same web app (D-076). Staff roles never appear here.
 */
export function ChooseRolePage() {
  const { t } = useTranslation()
  const online = useOnline()
  const me = useMe()
  const switchRole = useSwitchRole()
  if (me.isError) return <ErrorState error={me.error} onRetry={() => void me.refetch()} />
  if (!me.data) return <LoadingState />

  // Only roles the person holds can be chosen; the current one is always shown (sample accounts may lack Customer).
  const holds = me.data.roles.map((r) => r.role)
  const held = holds.filter(isProviderRole)
  const roles: RoleId[] = [...new Set<RoleId>([me.data.activeRole, ...holds])]
    .filter((role) => role === 'Customer' || isProviderRole(role))
    .sort((a, b) => (a === 'Customer' ? -1 : b === 'Customer' ? 1 : 0))
  return (
    <>
      <h1>{t('roles.title')}</h1>
      {switchRole.isError && <Banner tone="danger">{errorText(t, switchRole.error)}</Banner>}
      <ul className={styles.list}>
        {roles.map((role) => (
          <li key={role} className={`${styles.card} ${styles.roleRow}`}>
            <span className={styles.roleIcon} aria-hidden="true">{role === 'Customer' ? '⌂' : '⚒'}</span>
            <span className={styles.roleText}>
              <strong>{t(`roles.name.${role}`)}</strong>
              <span className={formStyles.helper}>{t(`roles.about.${role}`)}</span>
            </span>
            {role === me.data.activeRole
              ? <span className={`${styles.chip} ${styles.current}`}>{t('roles.current')}</span>
              : (
                <Button variant={isProviderRole(role) ? 'primary' : 'secondary'} disabled={!online || switchRole.isPending}
                  onClick={() => switchRole.mutate(role)} aria-label={t('roles.continueAs', { role: t(`roles.name.${role}`) })}>
                  {t('roles.continue')}
                </Button>
              )}
          </li>
        ))}
      </ul>
      {held.length === 0 && <p className={formStyles.helper}>{t('roles.workWithUs')} <Link to="/work-with-us">{t('roles.startApplication')}</Link></p>}
      <Link className={buttonClass('secondary')} to={isProviderRole(me.data.activeRole) ? '/work' : '/account'}>{t('common.back')}</Link>
    </>
  )
}
