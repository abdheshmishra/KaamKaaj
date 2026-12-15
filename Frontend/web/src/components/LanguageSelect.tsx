import { useTranslation } from 'react-i18next'
import { languages } from '../i18n'
import styles from './LanguageSelect.module.css'

export function LanguageSelect() {
  const { t, i18n } = useTranslation()
  return (
    <label className={styles.language}>
      <span>{t('language.label')}</span>
      <select value={i18n.language} onChange={(e) => void i18n.changeLanguage(e.target.value)}>
        {languages.map((code) => <option key={code} value={code}>{t(`language.${code}`)}</option>)}
      </select>
    </label>
  )
}
