import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { useMe } from '../auth/useMe'
import { Banner } from '../components/Form'

/** A-06 banner variant: shown on every page while the account is restricted (FR-AUTH-012). */
export function RestrictedBanner() {
  const { t } = useTranslation()
  const me = useMe()
  if (me.data?.status !== 'Restricted') return null
  return (
    <div style={{ padding: 'var(--space-2) var(--page-padding)' }}>
      <Banner tone="warning">
        <p>{t('status.restrictedBanner')} <Link to="/account-status">{t('status.details')}</Link></p>
      </Banner>
    </div>
  )
}
