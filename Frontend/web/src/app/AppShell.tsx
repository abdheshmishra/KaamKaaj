import { useTranslation } from 'react-i18next'
import { Link, NavLink, Outlet } from 'react-router'
import { OfflineBanner } from '../components/States'
import { languages } from '../i18n'
import styles from './AppShell.module.css'

/** Customer tabs (DESIGN_SYSTEM §5.6). Messages joins with chat in Phase 8. */
const tabs = [
  { to: '/', key: 'nav.home', end: true },
  { to: '/bookings', key: 'nav.bookings', end: false },
  { to: '/account', key: 'nav.account', end: false },
] as const

function NavLinks() {
  const { t } = useTranslation()
  return tabs.map((tab) => (
    <NavLink key={tab.to} to={tab.to} end={tab.end}>{t(tab.key)}</NavLink>
  ))
}

export function AppShell() {
  const { t, i18n } = useTranslation()

  return (
    <div className={styles.shell}>
      <a className={styles.skip} href="#main">{t('app.skipToContent')}</a>
      <header className={styles.header}>
        <div className={styles.headerInner}>
          <Link className={styles.brand} to="/">{t('app.name')}</Link>
          <nav className={styles.topNav} aria-label={t('nav.label')}><NavLinks /></nav>
          <label className={styles.language}>
            <span>{t('language.label')}</span>
            <select value={i18n.language} onChange={(e) => void i18n.changeLanguage(e.target.value)}>
              {languages.map((code) => <option key={code} value={code}>{t(`language.${code}`)}</option>)}
            </select>
          </label>
        </div>
      </header>
      <OfflineBanner />
      <main id="main" className={styles.main} tabIndex={-1}>
        <Outlet />
      </main>
      <nav className={styles.bottomNav} aria-label={t('nav.label')}><NavLinks /></nav>
    </div>
  )
}
