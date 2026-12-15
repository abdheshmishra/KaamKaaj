import { useTranslation } from 'react-i18next'

/** C-28 Account hub. Profile, addresses and signed-in devices come in step 5.2. */
export function AccountPage() {
  const { t } = useTranslation()
  return <h1>{t('account.title')}</h1>
}
