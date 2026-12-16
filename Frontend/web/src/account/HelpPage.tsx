import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'

/**
 * Help & policies. The real Terms of service and Privacy policy are owner inputs still to come (KI-013); until then
 * this page says so instead of showing invented legal text. Contacting support and one's cases are linked here.
 */
export function HelpPage() {
  const { t } = useTranslation()
  const { topic } = useParams()
  const title = topic === 'privacy' ? t('legal.privacy') : topic === 'terms' ? t('legal.terms') : t('legal.title')
  return (
    <>
      <h1>{title}</h1>
      <p>{t('legal.pending')}</p>
      {!topic && (
        <ul>
          <li><Link to="/cases/new">{t('cases.contactTitle')}</Link></li>
          <li><Link to="/account/cases">{t('cases.myTitle')}</Link></li>
        </ul>
      )}
    </>
  )
}
