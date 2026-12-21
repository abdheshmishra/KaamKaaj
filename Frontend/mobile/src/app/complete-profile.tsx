import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Redirect, router } from 'expo-router'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { accountApi, type Me, type Profile } from '../api/account'
import { useSession } from '../api/session'
import { finishSignIn, homeFor } from '../auth/afterSignIn'
import { meKey, useMe, useSignOut } from '../auth/useMe'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { Checkbox } from '../components/Checkbox'
import { LanguageSwitch } from '../components/LanguageSwitch'
import { Screen } from '../components/Screen'
import { ErrorState, LoadingState } from '../components/States'
import { TextField } from '../components/TextField'
import { errorText, fieldErrorText } from '../lib/errorText'
import { formatPhone } from '../lib/phone'
import { useOnline } from '../lib/useOnline'

import { profileKey } from '../api/queryKeys'

/** A-03 Complete basic profile: name, language, 18+ and terms (FR-CUS-001, FR-AUTH-015, D-025). */
export default function CompleteProfile() {
  const { t } = useTranslation()
  const state = useSession()
  const me = useMe()
  const profile = useQuery({ queryKey: profileKey, queryFn: accountApi.profile, enabled: state.status === 'signedIn' })
  const [finished, setFinished] = useState(false)

  if (state.status === 'signedOut') return <Redirect href="/welcome" />
  if (me.isError || profile.isError) {
    return <Screen title={t('completeProfile.title')}>
      <ErrorState error={me.error ?? profile.error} onRetry={() => { void me.refetch(); void profile.refetch() }} />
    </Screen>
  }
  if (!me.data || !profile.data) return <Screen><LoadingState /></Screen>
  if (me.data.profileComplete && !finished) return <Redirect href={homeFor(me.data)} />
  return <ProfileForm me={me.data} profile={profile.data.data} etag={profile.data.etag} onSaved={() => setFinished(true)} />
}

function ProfileForm({ me, profile, etag, onSaved }: { me: Me; profile: Profile; etag: string | null; onSaved: () => void }) {
  const { t, i18n } = useTranslation()
  const queryClient = useQueryClient()
  const online = useOnline()
  const signOut = useSignOut()
  const [fullName, setFullName] = useState(profile.fullName ?? '')
  const [adult, setAdult] = useState(me.terms.ageConfirmed18)
  const [agreed, setAgreed] = useState(!me.terms.acceptanceRequired)
  const [nameMissing, setNameMissing] = useState(false)

  const save = useMutation({
    mutationFn: async () => {
      await accountApi.saveProfile({ fullName: fullName.trim(), email: profile.email, preferredLanguage: i18n.language }, etag)
      if (me.terms.acceptanceRequired || !me.terms.ageConfirmed18) await accountApi.acceptTerms(me.terms.requiredVersions)
    },
    onSuccess: async () => {
      onSaved()
      const fresh = await queryClient.fetchQuery({ queryKey: meKey, queryFn: accountApi.me })
      await queryClient.invalidateQueries({ queryKey: profileKey })
      finishSignIn(fresh)
    },
  })

  function submit() {
    const missing = fullName.trim().length < 2
    setNameMissing(missing)
    if (!missing) save.mutate()
  }

  const ready = adult && agreed
  const nameError = nameMissing ? t('errors.field.MIN_LENGTH') : fieldErrorText(t, save.error, 'fullName')

  return (
    <Screen title={t('completeProfile.title')}>
      <AppText>{t('completeProfile.phone', { phone: formatPhone(me.phone) })}</AppText>
      {save.isError && !nameError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
      <TextField label={t('profile.fullName')} autoComplete="name" textContentType="name" maxLength={150}
        value={fullName} onChangeText={setFullName} error={nameError} testID="full-name" />
      <AppText variant="small">{t('language.label')}</AppText>
      <LanguageSwitch />
      <Checkbox label={t('completeProfile.adult')} checked={adult} onChange={setAdult} disabled={me.terms.ageConfirmed18} />
      <Checkbox label={t('completeProfile.terms')} checked={agreed} onChange={setAgreed} disabled={!me.terms.acceptanceRequired} />
      {!ready && <AppText variant="small" tone="muted">{t('completeProfile.required')}</AppText>}
      <Button label={save.isPending ? t('common.saving') : t('common.continue')} onPress={submit}
        disabled={!ready || !online} busy={save.isPending} />
      <Button variant="link" label={t('account.signOut')} onPress={() => void signOut().then(() => router.replace('/welcome'))} />
    </Screen>
  )
}
