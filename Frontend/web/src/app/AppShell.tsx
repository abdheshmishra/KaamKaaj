import { useTranslation } from 'react-i18next'
import { Link, NavLink, Outlet } from 'react-router'
import { LanguageSelect } from '../components/LanguageSelect'
import { OfflineBanner } from '../components/States'
import { RestrictedBanner } from '../account/RestrictedBanner'
import { Bell } from '../notifications/Bell'
import { useLiveUpdates } from '../realtime/useLive'
import styles from './AppShell.module.css'

type Mode = 'customer' | 'provider'

/** Menus (DESIGN_SYSTEM §5.6). Customer: Messages joins with chat in Phase 8. Provider mode: D-076. */
const tabs: Record<Mode, readonly { to: string; key: string; end: boolean; wideOnly?: boolean }[]> = {
  customer: [
    { to: '/', key: 'nav.home', end: true },
    { to: '/bookings', key: 'nav.bookings', end: false },
    { to: '/messages', key: 'nav.messages', end: false },
    { to: '/account', key: 'nav.account', end: false },
  ],
  provider: [
    { to: '/work', key: 'nav.workHome', end: true },
    { to: '/work/jobs', key: 'nav.jobs', end: false },
    { to: '/work/messages', key: 'nav.messages', end: false },
    { to: '/work/earnings', key: 'nav.earnings', end: false, wideOnly: true }, // phones: from Account (5 tabs at most)
    { to: '/work/profile', key: 'nav.profile', end: false },
    { to: '/work/account', key: 'nav.account', end: false },
  ],
}

function NavLinks({ mode, bottom = false }: { mode: Mode; bottom?: boolean }) {
  const { t } = useTranslation()
  return tabs[mode].filter((tab) => !(bottom && tab.wideOnly)).map((tab) => (
    <NavLink key={tab.to} to={tab.to} end={tab.end}>{t(tab.key)}</NavLink>
  ))
}

export function AppShell({ mode = 'customer' }: { mode?: Mode }) {
  const { t } = useTranslation()
  useLiveUpdates() // live changes while signed in (step 8.3)

  return (
    <div className={styles.shell}>
      <a className={styles.skip} href="#main">{t('app.skipToContent')}</a>
      <header className={styles.header}>
        <div className={styles.headerInner}>
          <Link className={styles.brand} to={mode === 'provider' ? '/work' : '/'}>
            <span className={styles.mark} aria-hidden="true" />{t('app.name')}
            {mode === 'provider' && <span className={styles.modeBadge}>{t('nav.providerBadge')}</span>}
          </Link>
          <nav className={styles.topNav} aria-label={t('nav.label')}><NavLinks mode={mode} /></nav>
          <Bell side={mode} />
          <LanguageSelect />
        </div>
      </header>
      <OfflineBanner />
      <RestrictedBanner />
      <main id="main" className={styles.main} tabIndex={-1}>
        <Outlet />
      </main>
      <nav className={styles.bottomNav} aria-label={t('nav.label')}><NavLinks mode={mode} bottom /></nav>
    </div>
  )
}
