import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useRef, useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { normalisePhone } from '../../account/phone'
import { ApiError } from '../../api/client'
import { companyApi } from '../../api/company'
import { Button } from '../../components/Button'
import { Banner, TextField } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { fieldErrorText } from '../../components/errorText'
import { useOnline } from '../../components/useOnline'
import jobStyles from '../jobs/Jobs.module.css'
import { companyErrorText } from './companyErrorText'
import { teamKey } from './team'

/**
 * CO-04 Invite a member by phone. They get an SMS link, sign in, accept and do their own ID check; jobs can be given
 * to them once their ID is approved (FR-COM-004/005). "Send again" cancels the old link and sends a new one.
 */
export function InvitePage() {
  const { t } = useTranslation()
  const online = useOnline()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [params] = useSearchParams()
  const [phone, setPhone] = useState('')
  const [name, setName] = useState(params.get('name') ?? '')
  const [resend, setResend] = useState(params.get('resend') === '1')
  const [phoneError, setPhoneError] = useState<string>()
  const key = useRef(crypto.randomUUID())
  const invite = useMutation({
    mutationFn: (digits: string) => companyApi.invite({ phoneNumber: digits, displayName: name.trim() || null, resend }, key.current),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: teamKey })
      void navigate('/work/team', { state: { invited: true } })
    },
    onError: (error) => {
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
      if (error instanceof ApiError && error.code === 'INVITATION_ALREADY_PENDING') setResend(true)
    },
  })

  function submit(event: FormEvent) {
    event.preventDefault()
    const digits = normalisePhone(phone)
    setPhoneError(digits === null ? t('signIn.phoneInvalid') : undefined)
    if (digits) invite.mutate(digits)
  }

  const fieldError = phoneError ?? fieldErrorText(t, invite.error, 'phoneNumber')
  return (
    <>
      <p className={jobStyles.backLink}><Link to="/work/team">{t('company.team.title')}</Link></p>
      <h1>{t('company.invite.title')}</h1>
      <ul className={jobStyles.muted} style={{ marginBottom: 'var(--space-4)' }}>
        <li>{t('company.invite.info1')}</li>
        <li>{t('company.invite.info2')}</li>
        <li>{t('company.invite.info3')}</li>
      </ul>
      <form className={formStyles.form} onSubmit={submit} noValidate>
        {invite.isError && !fieldError && <Banner tone="danger">{companyErrorText(t, invite.error)}</Banner>}
        <TextField label={t('company.invite.phone')} prefix="+977" inputMode="tel" autoComplete="off" placeholder="98XX-XXX-XXX"
          value={phone} onChange={(e) => setPhone(e.target.value)} error={fieldError} />
        <TextField label={t('company.invite.name')} helper={t('company.invite.nameHelper')} maxLength={150}
          value={name} onChange={(e) => setName(e.target.value)} />
        {resend && <p className={formStyles.helper}>{t('company.invite.resendNote')}</p>}
        <div className={formStyles.actions}>
          <Button type="submit" disabled={!online || invite.isPending}>
            {invite.isPending ? t('common.sending') : t(resend ? 'company.invite.sendAgain' : 'company.invite.send')}
          </Button>
          <Link to="/work/team">{t('common.cancel')}</Link>
        </div>
      </form>
    </>
  )
}
