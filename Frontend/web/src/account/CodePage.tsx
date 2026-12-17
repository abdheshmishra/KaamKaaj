import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useRef, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { accountApi } from '../api/account'
import { isProviderRole } from '../api/work'
import { ApiError } from '../api/client'
import { session } from '../api/session'
import { meKey } from '../auth/useMe'
import { Button } from '../components/Button'
import { Banner, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText } from '../components/errorText'
import { useOnline } from '../components/useOnline'
import { westernDigits } from '../i18n'
import { formatPhone, formatWait } from './phone'
import type { CodeState } from './SignInPage'
import { useNow } from './useNow'

/** A-02 Enter the code: checks it, signs in, then sends the person where they were going (or finishes the profile). */
export function CodePage() {
  const location = useLocation()
  const state = location.state as CodeState | null
  if (!state?.phone) return <Navigate to="/sign-in" replace />
  return <CodeForm initial={state} />
}

function CodeForm({ initial }: { initial: CodeState }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const online = useOnline()
  const now = useNow()
  const [code, setCode] = useState('')
  const [timers, setTimers] = useState({ expires: initial.expiresAtUtc, resend: initial.resendAvailableAtUtc })
  const [blocked, setBlocked] = useState(false)
  const lastTried = useRef('')

  const verify = useMutation({
    mutationFn: (value: string) => accountApi.verifyCode(initial.phone, value),
    onSuccess: async (tokens) => {
      session.signIn(tokens.accessToken ?? '', tokens.accessTokenExpiresAtUtc)
      const me = await queryClient.fetchQuery({ queryKey: meKey, queryFn: accountApi.me })
      const from = initial.from ?? '/'
      if (me.status === 'Suspended' || me.status === 'Deactivated') void navigate('/account-status', { replace: true })
      else if (!me.profileComplete) void navigate('/complete-profile', { replace: true, state: { from: initial.from } })
      // Someone who also works as a provider chooses the mode first (A-04), unless they were on their way somewhere.
      else if (!initial.from && me.roles.some((r) => isProviderRole(r.role))) void navigate('/account/roles', { replace: true })
      else void navigate(from, { replace: true })
    },
    onError: (error) => {
      if (error instanceof ApiError && (error.code === 'OTP_ATTEMPTS_EXCEEDED' || error.code === 'OTP_EXPIRED')) {
        setBlocked(true)
      }
    },
  })

  const resend = useMutation({
    mutationFn: () => accountApi.sendCode(initial.phone),
    onSuccess: (sent) => {
      setTimers({ expires: sent.expiresAtUtc, resend: sent.resendAvailableAtUtc })
      setBlocked(false)
      setCode('')
      lastTried.current = ''
      verify.reset()
    },
  })

  const secondsToExpiry = (Date.parse(timers.expires) - now) / 1000
  const secondsToResend = (Date.parse(timers.resend) - now) / 1000
  const expired = secondsToExpiry <= 0

  function tryCode(value: string) {
    if (value.length !== 6 || value === lastTried.current || verify.isPending) return
    lastTried.current = value
    verify.mutate(value)
  }

  function change(raw: string) {
    const value = westernDigits(raw).replace(/\D/g, '').slice(0, 6)
    setCode(value)
    if (value.length === 6 && online && !blocked && !expired) tryCode(value) // Auto-submit on the 6th digit.
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    lastTried.current = ''
    tryCode(code)
  }

  return (
    <>
      <h1>{t('code.title')}</h1>
      <p>
        {t('code.sentTo', { phone: formatPhone(initial.phone) })}{' '}
        <button type="button" className={formStyles.linkButton}
          onClick={() => void navigate('/sign-in', { state: { ...initial } })}>{t('code.changeNumber')}</button>
      </p>
      <form className={formStyles.form} onSubmit={submit} noValidate>
        {resend.isError && <Banner tone="danger">{errorText(t, resend.error)}</Banner>}
        <TextField label={t('code.label')} inputMode="numeric" autoComplete="one-time-code" maxLength={6}
          value={code} onChange={(e) => change(e.target.value)} error={codeError(t, verify.error, expired)}
          helper={expired ? undefined : t('code.expiresIn', { time: formatWait(secondsToExpiry) })} />
        <Button type="submit" disabled={!online || blocked || expired || code.length !== 6 || verify.isPending}>
          {verify.isPending ? t('common.checking') : t('code.verify')}
        </Button>
        <p aria-live="polite">
          {secondsToResend > 0
            ? t('code.resendIn', { time: formatWait(secondsToResend) })
            : <button type="button" className={formStyles.linkButton} disabled={!online || resend.isPending}
                onClick={() => resend.mutate()}>{t('code.resend')}</button>}
        </p>
        {!online && <p className={formStyles.helper}>{t('signIn.offline')}</p>}
      </form>
    </>
  )
}

function codeError(t: ReturnType<typeof useTranslation>['t'], error: unknown, expired: boolean): string | undefined {
  if (expired && !error) return t('code.expired')
  if (!(error instanceof ApiError)) return error ? t('errors.generic') : undefined
  switch (error.code) {
    case 'OTP_INVALID': {
      const left = error.details.attemptsRemaining
      return typeof left === 'number' ? t('code.wrongWithAttempts', { count: left }) : t('code.wrong')
    }
    case 'OTP_EXPIRED':
      return t('code.expired')
    case 'OTP_ATTEMPTS_EXCEEDED':
      return t('code.tooManyAttempts')
    case 'ACCOUNT_DEACTIVATED':
      return t('code.closed')
    default:
      return errorText(t, error)
  }
}
