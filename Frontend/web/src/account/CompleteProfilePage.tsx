import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { accountApi } from '../api/account'
import { useSession } from '../api/session'
import type { ReturnState } from '../auth/RequireSignIn'
import { meKey, useMe, useSignOut } from '../auth/useMe'
import { Button } from '../components/Button'
import { Banner, Checkbox, ChoiceGroup, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText, fieldErrorText } from '../components/errorText'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatPhone } from './phone'
import { profileKey } from './queryKeys'


/** A-03 Complete basic profile: name, language, 18+ and terms (FR-CUS-001, FR-AUTH-015, D-025). */
export function CompleteProfilePage() {
  const session = useSession()
  const me = useMe()
  const profile = useQuery({ queryKey: profileKey, queryFn: accountApi.profile, enabled: session.status === 'signedIn' })
  // Set once this form has saved, so the fresh "profile complete" answer doesn't bounce the person home before the
  // form sends them on (to where they were going, or to their first address).
  const [finished, setFinished] = useState(false)

  if (session.status === 'signedOut') return <Navigate to="/sign-in" replace />
  if (me.isError || profile.isError) {
    return <ErrorState error={me.error ?? profile.error} onRetry={() => { void me.refetch(); void profile.refetch() }} />
  }
  if (!me.data || !profile.data) return <LoadingState />
  if (me.data.profileComplete && !finished) return <Navigate to="/" replace />
  return <ProfileForm me={me.data} profile={profile.data.data} etag={profile.data.etag} onSaved={() => setFinished(true)} />
}

function ProfileForm({ me, profile, etag, onSaved }: {
  onSaved: () => void
  me: NonNullable<ReturnType<typeof useMe>['data']>
  profile: Awaited<ReturnType<typeof accountApi.profile>>['data']
  etag: string | null
}) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const location = useLocation()
  const returnTo = (location.state ?? {}) as ReturnState
  const queryClient = useQueryClient()
  const online = useOnline()
  const signOut = useSignOut()
  const [fullName, setFullName] = useState(profile.fullName ?? '')
  const [adult, setAdult] = useState(me.terms.ageConfirmed18)
  const [agreed, setAgreed] = useState(!me.terms.acceptanceRequired)
  const [nameMissing, setNameMissing] = useState(false)

  const save = useMutation({
    mutationFn: async () => {
      await accountApi.saveProfile(
        { fullName: fullName.trim(), email: profile.email, preferredLanguage: i18n.language }, etag)
      if (me.terms.acceptanceRequired || !me.terms.ageConfirmed18) {
        await accountApi.acceptTerms(me.terms.requiredVersions)
      }
    },
    onSuccess: async () => {
      onSaved()
      await queryClient.invalidateQueries({ queryKey: meKey })
      await queryClient.invalidateQueries({ queryKey: profileKey })
      if (returnTo.from) void navigate(returnTo.from, { replace: true })
      else void navigate('/account/addresses/new', { replace: true, state: { firstAddress: true } })
    },
  })

  function submit(event: FormEvent) {
    event.preventDefault()
    const missing = fullName.trim().length < 2
    setNameMissing(missing)
    if (!missing) save.mutate()
  }

  const ready = adult && agreed
  const nameError = nameMissing ? t('errors.field.MIN_LENGTH') : fieldErrorText(t, save.error, 'fullName')

  return (
    <>
      <h1>{t('completeProfile.title')}</h1>
      <p>{t('completeProfile.phone', { phone: formatPhone(me.phone) })}</p>
      <form className={formStyles.form} onSubmit={submit} noValidate>
        {save.isError && !nameError && <Banner tone="danger">{errorText(t, save.error)}</Banner>}
        <TextField label={t('profile.fullName')} autoComplete="name" maxLength={150} value={fullName}
          onChange={(e) => setFullName(e.target.value)} error={nameError} />
        <ChoiceGroup legend={t('language.label')} name="language" value={i18n.language}
          onChange={(value) => void i18n.changeLanguage(value)}
          options={[{ value: 'en', label: t('language.en') }, { value: 'ne', label: t('language.ne') }]} />
        <Checkbox label={t('completeProfile.adult')} checked={adult} onChange={(e) => setAdult(e.target.checked)}
          disabled={me.terms.ageConfirmed18} />
        <Checkbox label={t('completeProfile.terms')} checked={agreed} onChange={(e) => setAgreed(e.target.checked)}
          disabled={!me.terms.acceptanceRequired} />
        {!ready && <p className={formStyles.helper}>{t('completeProfile.required')}</p>}
        <div className={formStyles.actions}>
          <Button type="submit" disabled={!ready || !online || save.isPending}>
            {save.isPending ? t('common.saving') : t('common.continue')}
          </Button>
          <button type="button" className={formStyles.linkButton}
            onClick={() => void signOut().then(() => navigate('/welcome', { replace: true }))}>
            {t('account.signOut')}
          </button>
        </div>
      </form>
    </>
  )
}
