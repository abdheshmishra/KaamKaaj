import { useTranslation } from 'react-i18next'
import { useParams } from 'react-router'

/**
 * Help & policies. The real Terms of service and Privacy policy are owner inputs still to come (KI-013); until then
 * this page says so instead of showing invented legal text.
 */
export function HelpPage() {
  const { t } = useTranslation()
  const { topic } = useParams()
  const title = topic === 'privacy' ? t('legal.privacy') : topic === 'terms' ? t('legal.terms') : t('legal.title')
  return (
    <>
      <h1>{title}</h1>
      <p>{t('legal.pending')}</p>
    </>
  )
}
