import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { buttonClass } from '../components/buttonClass'
import { ChoiceGroup } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { useOnline } from '../components/useOnline'
import styles from './Account.module.css'

/** C-01 Welcome / language. On the web it is shown after signing out; the public home is the normal landing page. */
export function WelcomePage() {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  return (
    <>
      <h1>{t('welcome.title')}</h1>
      <ul className={styles.trust}>
        <li>{t('welcome.trust1')}</li>
        <li>{t('welcome.trust2')}</li>
        <li>{t('welcome.trust3')}</li>
      </ul>
      <div className={formStyles.form}>
        <ChoiceGroup legend={t('language.label')} name="welcome-language" value={i18n.language}
          onChange={(value) => void i18n.changeLanguage(value)}
          options={[{ value: 'en', label: t('language.en') }, { value: 'ne', label: t('language.ne') }]} />
        <div className={formStyles.actions}>
          {online
            ? <Link className={buttonClass()} to="/sign-in">{t('welcome.signIn')}</Link>
            : <span className={formStyles.helper}>{t('signIn.offline')}</span>}
          <Link className={buttonClass('secondary')} to="/">{t('welcome.browse')}</Link>
        </div>
        <p className={formStyles.helper}>
          <Link to="/help/terms">{t('legal.terms')}</Link> · <Link to="/help/privacy">{t('legal.privacy')}</Link>
        </p>
      </div>
    </>
  )
}
