import { useQuery } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'
import { legalApi, type LegalDocument } from '../api/legal'
import { ErrorState, LoadingState } from '../components/States'
import { LegalTextView } from './LegalTextView'

const documents: LegalDocument[] = ['terms', 'privacy', 'provider-agreement']

/**
 * Help & policies. The Terms of service, Privacy policy and provider agreement come from the API (D-130): the text of
 * the version people accept. Until the owner's text is in (KI-013) the page says it is being prepared.
 */
export function HelpPage() {
  const { t, i18n } = useTranslation()
  const { topic } = useParams()
  const document = documents.find(d => d === topic)
  const text = useQuery({
    queryKey: ['legal', document, i18n.language],
    queryFn: () => legalApi.text(document!),
    enabled: document !== undefined,
    staleTime: 10 * 60_000,
  })

  if (!document) {
    return (
      <>
        <h1>{t('legal.title')}</h1>
        <ul>
          {documents.map(d => <li key={d}><Link to={`/help/${d}`}>{t(titleKey(d))}</Link></li>)}
          <li><Link to="/cases/new">{t('cases.contactTitle')}</Link></li>
          <li><Link to="/account/cases">{t('cases.myTitle')}</Link></li>
        </ul>
      </>
    )
  }

  return (
    <>
      <h1>{t(titleKey(document))}</h1>
      {text.isPending ? <LoadingState /> : text.isError
        ? <ErrorState error={text.error} onRetry={() => void text.refetch()} />
        : text.data.text === null
          ? <p>{t('legal.pending')}</p>
          : (
            <>
              <p><small>{t('legal.version', { version: text.data.version })}</small></p>
              <LegalTextView text={text.data.text} />
            </>
          )}
    </>
  )
}

function titleKey(document: LegalDocument) {
  return document === 'terms' ? 'legal.terms' : document === 'privacy' ? 'legal.privacy' : 'legal.providerAgreement'
}
