import { useMutation } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation, useNavigate } from 'react-router'
import { accountApi } from '../api/account'
import type { ReturnState } from '../auth/RequireSignIn'
import { Button } from '../components/Button'
import { Banner, TextField } from '../components/Form'
import { formStyles } from '../components/formStyles'
import { errorText, fieldErrorText } from '../components/errorText'
import { useOnline } from '../components/useOnline'
import { normalisePhone } from './phone'

/** State handed to the code screen. The phone number travels in navigation state, never in the URL (A-01). */
export interface CodeState extends ReturnState {
  phone: string
  expiresAtUtc: string
  resendAvailableAtUtc: string
}

/** A-01 Enter phone number. */
export function SignInPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const location = useLocation()
  const returnTo = (location.state ?? {}) as ReturnState & { phone?: string }
  const online = useOnline()
  const [phone, setPhone] = useState(returnTo.phone ?? '')
  const [invalid, setInvalid] = useState(false)

  const send = useMutation({
    mutationFn: (digits: string) => accountApi.sendCode(digits),
    onSuccess: (sent, digits) => {
      const next: CodeState = {
        from: returnTo.from, reason: returnTo.reason, phone: digits,
        expiresAtUtc: sent.expiresAtUtc, resendAvailableAtUtc: sent.resendAvailableAtUtc,
      }
      void navigate('/sign-in/code', { state: next })
    },
  })

  function submit(event: FormEvent) {
    event.preventDefault()
    const digits = normalisePhone(phone)
    setInvalid(digits === null)
    if (digits) send.mutate(digits)
  }

  const fieldError = invalid ? t('signIn.phoneInvalid') : fieldErrorText(t, send.error, 'phone')

  return (
    <>
      <h1>{t('signIn.title')}</h1>
      {returnTo.reason && <p>{t(`signIn.reason.${returnTo.reason}`)}</p>}
      <p>{t('signIn.intro')}</p>
      <form className={formStyles.form} onSubmit={submit} noValidate>
        {send.isError && !fieldError && <Banner tone="danger">{errorText(t, send.error)}</Banner>}
        <TextField label={t('signIn.phoneLabel')} prefix="+977" inputMode="tel" autoComplete="tel-national"
          placeholder="98XX-XXX-XXX" value={phone} onChange={(e) => setPhone(e.target.value)} error={fieldError}
          helper={online ? undefined : t('signIn.offline')} />
        <Button type="submit" disabled={!online || send.isPending}>
          {send.isPending ? t('common.sending') : t('signIn.sendCode')}
        </Button>
        <p className={formStyles.helper}>
          {t('signIn.legal')} <Link to="/help/terms">{t('legal.terms')}</Link> · <Link to="/help/privacy">
            {t('legal.privacy')}</Link>
        </p>
      </form>
    </>
  )
}
