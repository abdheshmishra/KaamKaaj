import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Redirect, router } from 'expo-router'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import type { TFunction } from 'i18next'
import { accountApi } from '../api/account'
import { ApiError } from '../api/client'
import { session } from '../api/session'
import { homeFor } from '../auth/afterSignIn'
import { pendingSignIn, type PendingSignIn } from '../auth/pendingSignIn'
import { meKey } from '../auth/useMe'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { Screen } from '../components/Screen'
import { TextField } from '../components/TextField'
import { westernDigits } from '../i18n'
import { errorText } from '../lib/errorText'
import { formatPhone, formatWait } from '../lib/phone'
import { useNow } from '../lib/useNow'
import { useOnline } from '../lib/useOnline'

/** A-02 Enter the code: checks it, keeps the sign-in in secure storage, then opens the app (or finishing the profile). */
export default function Code() {
  const initial = pendingSignIn.get()
  if (!initial) return <Redirect href="/sign-in" />
  return <CodeForm initial={initial} />
}

function CodeForm({ initial }: { initial: PendingSignIn }) {
  const { t } = useTranslation()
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
      await session.signIn(tokens.accessToken, tokens.accessTokenExpiresAtUtc, tokens.refreshToken)
      pendingSignIn.set(null)
      const me = await queryClient.fetchQuery({ queryKey: meKey, queryFn: accountApi.me })
      router.dismissAll()
      router.replace(homeFor(me))
    },
    onError: (error) => {
      if (error instanceof ApiError && (error.code === 'OTP_ATTEMPTS_EXCEEDED' || error.code === 'OTP_EXPIRED')) setBlocked(true)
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
    if (value.length === 6 && online && !blocked && !expired) tryCode(value) // Sends itself on the 6th digit.
  }

  return (
    <Screen title={t('code.title')}>
      <AppText>{t('code.sentTo', { phone: formatPhone(initial.phone) })}</AppText>
      <Button variant="link" label={t('code.changeNumber')} onPress={() => router.back()} />
      {resend.isError && <Banner tone="danger">{errorText(t, resend.error)}</Banner>}
      <TextField label={t('code.label')} keyboardType="number-pad" autoComplete="sms-otp" textContentType="oneTimeCode"
        maxLength={6} value={code} onChangeText={change} error={codeError(t, verify.error, expired)} testID="code"
        helper={expired ? undefined : t('code.expiresIn', { time: formatWait(secondsToExpiry) })} />
      <Button label={verify.isPending ? t('common.checking') : t('code.verify')} busy={verify.isPending}
        disabled={!online || blocked || expired || code.length !== 6}
        onPress={() => { lastTried.current = ''; tryCode(code) }} testID="verify" />
      {secondsToResend > 0
        ? <AppText tone="muted">{t('code.resendIn', { time: formatWait(secondsToResend) })}</AppText>
        : <Button variant="link" label={t('code.resend')} disabled={!online || resend.isPending} onPress={() => resend.mutate()} />}
      {!online && <AppText variant="small" tone="muted">{t('signIn.offline')}</AppText>}
    </Screen>
  )
}

function codeError(t: TFunction, error: unknown, expired: boolean): string | undefined {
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
