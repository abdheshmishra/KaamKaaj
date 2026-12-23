import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate } from 'react-router'
import { profileKey } from '../account/queryKeys'
import { formatPhone } from '../account/phone'
import styles from '../account/Account.module.css'
import { accountApi, type SignedInDevice } from '../api/account'
import { useSession } from '../api/session'
import { isProviderRole } from '../api/work'
import { useMe, useSignOut } from '../auth/useMe'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { Banner } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'

const devicesKey = ['devices'] as const

/** C-28 Account hub. Signed-out visitors get a sign-in card and the reduced menu. */
export function AccountPage() {
  const { t } = useTranslation()
  const session = useSession()

  if (session.status === 'unknown') return <LoadingState />
  if (session.status === 'signedOut') {
    return (
      <>
        <h1>{t('account.title')}</h1>
        <div className={styles.card} style={{ marginBottom: 'var(--space-6)' }}>
          <p>{t('account.signedOutCard')}</p>
          <Link className={buttonClass()} to="/sign-in" state={{ from: '/account', reason: 'account' }}>
            {t('welcome.signIn')}
          </Link>
        </div>
        <ul className={styles.menu}>
          <li><Link to="/help">{t('legal.title')}</Link></li>
        </ul>
      </>
    )
  }
  return <SignedInAccount />
}

function SignedInAccount() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const saved = (useLocation().state as { saved?: boolean } | null)?.saved === true
  const me = useMe()
  const signOut = useSignOut()
  const profile = useQuery({ queryKey: profileKey, queryFn: accountApi.profile })
  const name = profile.data?.data.fullName ?? me.data?.fullName ?? ''
  const multiRole = (me.data?.roles.length ?? 0) > 1
  const isProvider = me.data?.roles.some((r) => isProviderRole(r.role)) ?? false

  return (
    <>
      <h1>{t('account.title')}</h1>
      {saved && <Banner tone="success">{t('profile.saved')}</Banner>}
      <div className={styles.header}>
        {profile.isPending ? <LoadingState /> : profile.isError
          ? <ErrorState error={profile.error} onRetry={() => void profile.refetch()} />
          : (
            <>
              <span className={styles.avatar} aria-hidden="true">{name.trim().charAt(0).toUpperCase() || '?'}</span>
              <div>
                <p className={styles.name}>{name}</p>
                <p className={styles.muted}>{formatPhone(profile.data.data.phone)}</p>
              </div>
              <Link to="/account/profile">{t('account.editProfile')}</Link>
            </>
          )}
      </div>
      <ul className={styles.menu}>
        <li><Link to="/bookings">{t('account.menu.bookings')}</Link></li>
        <li><Link to="/account/reviews">{t('account.menu.reviews')}</Link></li>
        <li><Link to="/account/cases">{t('account.menu.cases')}</Link></li>
        <li><Link to="/account/addresses">{t('account.menu.addresses')}</Link></li>
        <li><Link to="/account/notifications">{t('account.menu.notifications')}</Link></li>
        {isProvider && multiRole && <li><Link to="/account/roles">{t('account.menu.switchRole')}</Link></li>}
        {!isProvider && <li><Link to="/work-with-us">{t('account.menu.workWithUs')}</Link></li>}
        <li><Link to="/help">{t('legal.title')}</Link></li>
        <li>
          <button type="button" onClick={() => void signOut().then(() => navigate('/welcome', { replace: true }))}>
            {t('account.signOut')}
          </button>
        </li>
      </ul>
      <Devices />
    </>
  )
}

/** Devices still signed in, with sign-out for each (FR-AUTH-005). */
function Devices() {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const devices = useQuery({ queryKey: devicesKey, queryFn: accountApi.devices })
  const revoke = useMutation({
    mutationFn: (device: SignedInDevice) => accountApi.signOutDevice(device.sessionId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: devicesKey }),
  })
  const when = (iso: string) => new Intl.DateTimeFormat(i18n.language === 'ne' ? 'ne-NP' : 'en-GB',
    { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Asia/Kathmandu' }).format(new Date(iso))

  return (
    <section aria-labelledby="devices-title">
      <h2 id="devices-title">{t('devices.title')}</h2>
      {revoke.isError && <Banner tone="danger">{errorText(t, revoke.error)}</Banner>}
      {devices.isPending ? <LoadingState /> : devices.isError
        ? <ErrorState error={devices.error} onRetry={() => void devices.refetch()} />
        : (
          <ul className={styles.list}>
            {devices.data.items.map((device) => (
              <li key={device.sessionId} className={`${styles.card} ${styles.row}`}>
                <div>
                  <p className={styles.name} style={{ font: 'var(--font-body-strong)' }}>
                    {device.deviceName ?? t('devices.unknown')}
                    {device.isCurrent && <> · <span className={formStyles.helper}>{t('devices.thisDevice')}</span></>}
                  </p>
                  <p className={styles.muted}>{t('devices.lastSeen', { time: when(device.lastSeenAtUtc) })}</p>
                </div>
                {!device.isCurrent && (
                  <Button variant="secondary" disabled={!online || revoke.isPending}
                    onClick={() => revoke.mutate(device)}>{t('devices.signOut')}</Button>
                )}
              </li>
            ))}
          </ul>
        )}
    </section>
  )
}
