import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router'
import { isProviderRole } from '../api/work'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { Banner } from '../components/Form'
import { errorText } from '../components/errorText'
import styles from '../components/States.module.css'
import { useOnline } from '../components/useOnline'
import { useMe } from './useMe'
import { useSwitchRole } from './useSwitchRole'

/**
 * Shown instead of a page that needs the other mode: customer pages while in provider mode, provider pages while in
 * customer mode. Offers the switch (A-04) when the person holds the role, and stays on the same page afterwards;
 * otherwise explains how to become a provider.
 */
export function ModeNotice({ want }: { want: 'customer' | 'provider' }) {
  const { t } = useTranslation()
  const online = useOnline()
  const me = useMe()
  const switchRole = useSwitchRole()
  const location = useLocation()
  const providerRole = me.data?.roles.map((r) => r.role).find(isProviderRole)

  if (want === 'provider' && !providerRole) {
    return (
      <div className={styles.state}>
        <h1>{t('mode.notProviderTitle')}</h1>
        <p>{t('mode.notProviderBody')}</p>
        <div className={styles.actions}>
          <Link className={buttonClass()} to="/work-with-us">{t('roles.startApplication')}</Link>
          <Link className={buttonClass('secondary')} to="/">{t('state.goHome')}</Link>
        </div>
      </div>
    )
  }

  const holdsCustomer = me.data?.roles.some((r) => r.role === 'Customer') ?? false
  const target = want === 'provider' ? providerRole! : 'Customer'
  return (
    <div className={styles.state}>
      <h1>{t(want === 'provider' ? 'mode.needProviderTitle' : 'mode.needCustomerTitle')}</h1>
      <p>{t(want === 'provider' ? 'mode.needProviderBody' : holdsCustomer ? 'mode.needCustomerBody' : 'mode.noCustomerBody')}</p>
      {switchRole.isError && <Banner tone="danger">{errorText(t, switchRole.error)}</Banner>}
      <div className={styles.actions}>
        {(want === 'provider' || holdsCustomer) && (
          <Button disabled={!online || switchRole.isPending} onClick={() => switchRole.mutate({ role: target, to: location.pathname + location.search })}>
            {t(want === 'provider' ? 'mode.switchToProvider' : 'mode.switchToCustomer')}
          </Button>
        )}
        {want === 'customer' && <Link className={buttonClass('secondary')} to="/work">{t('mode.backToWork')}</Link>}
      </div>
    </div>
  )
}
