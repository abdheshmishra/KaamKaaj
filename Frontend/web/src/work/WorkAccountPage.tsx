import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router'
import styles from '../account/Account.module.css'
import { formatPhone } from '../account/phone'
import { useMe, useSignOut } from '../auth/useMe'
import { useSwitchRole } from '../auth/useSwitchRole'
import { Banner } from '../components/Form'
import { errorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'

/**
 * Provider-mode account: who is signed in, back to customer mode (A-04), application, help and sign out. Profile and
 * settings are under "Profile" (step 6.3); company admins also reach their team here (CO-03); reviews received are
 * under "Profile" too (step 6.7).
 */
export function WorkAccountPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const online = useOnline()
  const me = useMe()
  const signOut = useSignOut()
  const switchRole = useSwitchRole()
  if (me.isError) return <ErrorState error={me.error} onRetry={() => void me.refetch()} />
  if (!me.data) return <LoadingState />
  const name = me.data.fullName ?? ''

  return (
    <>
      <h1>{t('account.title')}</h1>
      {switchRole.isError && <Banner tone="danger">{errorText(t, switchRole.error)}</Banner>}
      <div className={styles.header}>
        <span className={styles.avatar} aria-hidden="true">{name.trim().charAt(0).toUpperCase() || '?'}</span>
        <div>
          <p className={styles.name}>{name}</p>
          <p className={styles.muted}>{t(`roles.name.${me.data.activeRole}`)} · {formatPhone(me.data.phone)}</p>
        </div>
      </div>
      <ul className={styles.menu}>
        {me.data.roles.some((r) => r.role === 'Customer') && (
          <li>
            <button type="button" disabled={!online || switchRole.isPending} onClick={() => switchRole.mutate('Customer')}>
              {t('mode.switchToCustomer')}
            </button>
          </li>
        )}
        {me.data.roles.filter((r) => r.role !== 'Customer').length > 1 && (
          <li><Link to="/account/roles">{t('account.menu.switchRole')}</Link></li>
        )}
        {me.data.activeRole === 'CompanyAdmin' && <li><Link to="/work/team">{t('company.team.title')}</Link></li>}
        {me.data.activeRole !== 'CompanyMember' && (
          <>
            <li><Link to="/work/earnings">{t('nav.earnings')}</Link></li>
            <li><Link to="/work/payouts">{t('payouts.title')}</Link></li>
          </>
        )}
        <li><Link to="/account/cases">{t('jobs.myCases')}</Link></li>
        <li><Link to="/work/account/notifications">{t('account.menu.notifications')}</Link></li>
        <li><Link to="/work/apply">{t('apply.home.seeApplication')}</Link></li>
        <li><Link to="/help">{t('legal.title')}</Link></li>
        <li>
          <button type="button" onClick={() => void signOut().then(() => navigate('/welcome', { replace: true }))}>
            {t('account.signOut')}
          </button>
        </li>
      </ul>
    </>
  )
}
