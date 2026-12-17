import { useTranslation } from 'react-i18next'
import { Link, Outlet, useNavigate } from 'react-router'
import { LanguageSelect } from '../components/LanguageSelect'
import { OfflineBanner } from '../components/States'
import shellStyles from './AppShell.module.css'
import styles from './FocusLayout.module.css'

/** Sign-in and account-status screens: a top bar with back and language, no tab bar (SCREEN_SPECS A-01…A-06). */
export function FocusLayout() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  return (
    <div className={styles.shell}>
      <header className={styles.bar}>
        <button type="button" className={styles.back} onClick={() => void navigate(-1)} aria-label={t('common.back')}>
          ←
        </button>
        <Link className={styles.brand} to="/"><span className={shellStyles.mark} aria-hidden="true" />{t('app.name')}</Link>
        <LanguageSelect />
      </header>
      <OfflineBanner />
      <main id="main" className={styles.main} tabIndex={-1}>
        <Outlet />
      </main>
    </div>
  )
}
