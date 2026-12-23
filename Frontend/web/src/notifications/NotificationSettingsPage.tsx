import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { profileKey } from '../account/queryKeys'
import { accountApi } from '../api/account'
import { meKey } from '../auth/useMe'
import { Banner, ChoiceGroup } from '../components/Form'
import { errorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { languages } from '../i18n'
import styles from './Notifications.module.css'

/**
 * C-13 Notifications & language (and the provider-mode equivalent). Booking updates are always on (FR-NOT-005);
 * there are no offers or news messages yet, so there is nothing to switch off (D-098). The language chosen here is
 * saved on the profile, because notifications are written in it (FR-NOT-004).
 */
export function NotificationSettingsPage({ side }: { side: 'customer' | 'provider' }) {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const online = useOnline()
  const profile = useQuery({ queryKey: profileKey, queryFn: accountApi.profile })
  const save = useMutation({
    mutationFn: async (language: string) => {
      const { data, etag } = profile.data!
      await accountApi.saveProfile({ fullName: data.fullName ?? '', email: data.email ?? null, preferredLanguage: language }, etag)
    },
    onSuccess: async (_, language) => {
      await i18n.changeLanguage(language)
      await queryClient.invalidateQueries({ queryKey: profileKey })
      await queryClient.invalidateQueries({ queryKey: meKey })
    },
  })

  if (profile.isError) return <ErrorState error={profile.error} onRetry={() => void profile.refetch()} />
  if (!profile.data) return <LoadingState />
  const saved = save.isPending ? save.variables : profile.data.data.preferredLanguage
  const always = side === 'provider'
    ? ['newJobs', 'jobChanges', 'quotes', 'reviews', 'cases']
    : ['bookings', 'quotes', 'codes', 'reviews', 'cases']

  return (
    <>
      <h1>{t('notifications.settings.title')}</h1>
      <section className={styles.section}>
        <h2>{t('notifications.settings.language')}</h2>
        {save.isError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
        {save.isSuccess && <Banner tone="success">{t('notifications.settings.languageSaved')}</Banner>}
        <ChoiceGroup
          legend={t('notifications.settings.languageLegend')}
          name="language"
          value={saved ?? 'en'}
          options={languages.map((code) => ({ value: code, label: t(`language.${code}`) }))}
          onChange={(language) => { if (online && !save.isPending) save.mutate(language) }}
        />
        <p className={styles.muted}>{t('notifications.settings.languageHelp')}</p>
        {!online && <p className={styles.muted}>{t('notifications.settings.offline')}</p>}
      </section>
      <section className={styles.section}>
        <h2>{t('notifications.settings.alwaysTitle')}</h2>
        <ul className={styles.always}>
          {always.map((key) => (
            <li key={key}>
              <svg className={styles.lock} viewBox="0 0 24 24" width="18" height="18" aria-hidden="true">
                <path d="M6 11h12v9H6z M8.5 11V8a3.5 3.5 0 0 1 7 0v3" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinejoin="round" />
              </svg>
              {t(`notifications.settings.always.${key}`)}
            </li>
          ))}
        </ul>
        <p className={styles.muted}>{t('notifications.settings.alwaysHelp')}</p>
      </section>
      <section className={styles.section}>
        <h2>{t('notifications.settings.otherTitle')}</h2>
        <p className={styles.muted}>{t('notifications.settings.noOffers')}</p>
        <p className={styles.muted}>{t('notifications.settings.phone')}</p>
        <p className={styles.muted}>{t('notifications.settings.sms')}</p>
      </section>
    </>
  )
}
