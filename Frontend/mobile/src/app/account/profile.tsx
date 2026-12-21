import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { accountApi, type Profile } from '../../api/account'
import { profileKey } from '../../api/queryKeys'
import { meKey } from '../../auth/useMe'
import { Banner } from '../../components/Banner'
import { Button } from '../../components/Button'
import { ChoiceList } from '../../components/Choice'
import { Screen } from '../../components/Screen'
import { SignedInOnly } from '../../components/SignedInOnly'
import { ErrorState, LoadingState } from '../../components/States'
import { TextField } from '../../components/TextField'
import { languages } from '../../i18n'
import { errorText, fieldErrorText } from '../../lib/errorText'
import { formatPhone } from '../../lib/phone'
import { useOnline } from '../../lib/useOnline'

/**
 * C-12 My profile: name, optional email, language. Saved with the ETag from the read, so a change made meanwhile on
 * another device is not overwritten (412 → "changed, reload").
 */
export default function ProfileScreen() {
  return <SignedInOnly><ProfileLoader /></SignedInOnly>
}

function ProfileLoader() {
  const profile = useQuery({ queryKey: profileKey, queryFn: accountApi.profile })
  if (profile.isError) return <Screen back><ErrorState error={profile.error} onRetry={() => void profile.refetch()} /></Screen>
  if (!profile.data) return <Screen back><LoadingState /></Screen>
  return <ProfileForm key={profile.data.etag} profile={profile.data.data} etag={profile.data.etag} />
}

function ProfileForm({ profile, etag }: { profile: Profile; etag: string | null }) {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const online = useOnline()
  const [fullName, setFullName] = useState(profile.fullName ?? '')
  const [email, setEmail] = useState(profile.email ?? '')
  const [language, setLanguage] = useState(profile.preferredLanguage)
  const [checkError, setCheckError] = useState<{ name?: string; email?: string }>({})
  const changed = fullName.trim() !== (profile.fullName ?? '') || email.trim() !== (profile.email ?? '') || language !== profile.preferredLanguage

  const save = useMutation({
    mutationFn: () => accountApi.saveProfile({ fullName: fullName.trim(), email: email.trim() || null, preferredLanguage: language }, etag),
    onSuccess: async () => {
      await i18n.changeLanguage(language)
      await queryClient.invalidateQueries({ queryKey: profileKey })
      await queryClient.invalidateQueries({ queryKey: meKey })
      router.back()
    },
  })

  function submit() {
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
    <Screen back title={t('profile.title')}
      footer={<Button label={save.isPending ? t('common.saving') : t('profile.save')} busy={save.isPending}
        disabled={!changed || !online} onPress={submit} testID="save-profile" />}>
      {save.isError && !nameError && !emailError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
      <TextField label={t('profile.fullName')} autoComplete="name" maxLength={150} value={fullName} onChangeText={setFullName}
        error={nameError} testID="full-name" />
      <TextField label={t('profile.email')} keyboardType="email-address" autoCapitalize="none" autoComplete="email" maxLength={256}
        value={email} onChangeText={setEmail} error={emailError} helper={t('profile.emailHelper')} />
      <TextField label={t('profile.phone')} value={formatPhone(profile.phone)} editable={false} helper={t('profile.phoneHelper')} />
      <ChoiceList label={t('profile.language')} value={language} onChange={setLanguage}
        options={languages.map((code) => ({ value: code, label: t(`language.${code}`) }))} />
    </Screen>
  )
}
