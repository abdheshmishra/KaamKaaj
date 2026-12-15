import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router'
import { accountApi, type Profile } from '../api/account'
import { meKey } from '../auth/useMe'
import { Button } from '../components/Button'
import { Banner, SelectField, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText, fieldErrorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { languages } from '../i18n'
import { profileKey } from './queryKeys'
import { formatPhone } from './phone'

/**
 * C-12 My profile: name, optional email, language. Saved with the ETag from the read, so a change made meanwhile on
 * another device is not overwritten (412 → "changed, reload"). Profile photo comes with the uploads screen work.
 */
export function ProfilePage() {
  const profile = useQuery({ queryKey: profileKey, queryFn: accountApi.profile })
  if (profile.isError) return <ErrorState error={profile.error} onRetry={() => void profile.refetch()} />
  if (!profile.data) return <LoadingState />
  return <ProfileForm key={profile.data.etag} profile={profile.data.data} etag={profile.data.etag} />
}

function ProfileForm({ profile, etag }: { profile: Profile; etag: string | null }) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const online = useOnline()
  const [fullName, setFullName] = useState(profile.fullName ?? '')
  const [email, setEmail] = useState(profile.email ?? '')
  const [language, setLanguage] = useState(profile.preferredLanguage)
  const [checkError, setCheckError] = useState<{ name?: string; email?: string }>({})

  const changed = fullName.trim() !== (profile.fullName ?? '') || email.trim() !== (profile.email ?? '')
    || language !== profile.preferredLanguage

  const save = useMutation({
    mutationFn: () => accountApi.saveProfile(
      { fullName: fullName.trim(), email: email.trim() || null, preferredLanguage: language }, etag),
    onSuccess: async () => {
      await i18n.changeLanguage(language)
      await queryClient.invalidateQueries({ queryKey: profileKey })
      await queryClient.invalidateQueries({ queryKey: meKey })
      void navigate('/account', { state: { saved: true } })
    },
  })

  function submit(event: FormEvent) {
    event.preventDefault()
    const errors = {
      name: fullName.trim().length < 2 ? t('errors.field.MIN_LENGTH') : undefined,
      email: email.trim() && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim()) ? t('errors.field.EMAIL_INVALID') : undefined,
    }
    setCheckError(errors)
    if (!errors.name && !errors.email) save.mutate()
  }

  const nameError = checkError.name ?? fieldErrorText(t, save.error, 'fullName')
  const emailError = checkError.email ?? fieldErrorText(t, save.error, 'email')

  return (
    <>
      <h1>{t('profile.title')}</h1>
      <form className={formStyles.form} onSubmit={submit} noValidate>
        {save.isError && !nameError && !emailError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
        <TextField label={t('profile.fullName')} autoComplete="name" maxLength={150} value={fullName}
          onChange={(e) => setFullName(e.target.value)} error={nameError} />
        <TextField label={t('profile.email')} type="email" autoComplete="email" maxLength={256} value={email}
          onChange={(e) => setEmail(e.target.value)} error={emailError} helper={t('profile.emailHelper')} />
        <TextField label={t('profile.phone')} value={formatPhone(profile.phone)} disabled
          helper={t('profile.phoneHelper')} />
        <SelectField label={t('profile.language')} value={language} onChange={(e) => setLanguage(e.target.value)}>
          {languages.map((code) => <option key={code} value={code}>{t(`language.${code}`)}</option>)}
        </SelectField>
        <div className={formStyles.actions}>
          <Button type="submit" disabled={!changed || !online || save.isPending}>
            {save.isPending ? t('common.saving') : t('profile.save')}
          </Button>
          <Button variant="secondary" onClick={() => void navigate('/account')}>{t('common.cancel')}</Button>
        </div>
      </form>
    </>
  )
}
