import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router'
import type { RoleId } from '../api/account'
import { applicationsApi, stepsFor, type ApplicationSummary } from '../api/applications'
import { ApiError } from '../api/client'
import { companyApi } from '../api/company'
import { useMe } from '../auth/useMe'
import { useSwitchRole } from '../auth/useSwitchRole'
import chip from '../booking/StatusChip.module.css'
import { Button } from '../components/Button'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner } from '../components/Form'
import { errorText } from '../components/errorText'
import { formStyles } from '../components/formStyles'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import styles from './Apply.module.css'
import { companyErrorText } from '../work/company/companyErrorText'
import { mainApplication, myApplicationsKey, useMyApplications } from './useApplication'

const roleFor: Record<'Individual' | 'Company', RoleId> = { Individual: 'IndividualWorker', Company: 'CompanyAdmin' }

/**
 * P-01 "Work with us": start an application as an individual worker or a company, or continue the one already
 * started. Starting grants the provider role; the person then switches to provider mode to fill in the steps.
 * Age is checked against the date of birth at P-02 and again on submit (D-025, D-079).
 */
export function WorkWithUsPage() {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const navigate = useNavigate()
  const me = useMe()
  const mine = useMyApplications()
  const queryClient = useQueryClient()
  const [type, setType] = useState<'Individual' | 'Company'>('Individual')
  const switchRole = useSwitchRole()
  const start = useMutation({
    mutationFn: (chosen: 'Individual' | 'Company') => applicationsApi.start(chosen),
    onSuccess: (_created, chosen) => {
      void queryClient.invalidateQueries({ queryKey: myApplicationsKey })
      // The new role is on the account now; the session still has the old one until it switches.
      switchRole.mutate({ role: roleFor[chosen], to: `/work/apply/${stepsFor(chosen)[0]}` })
    },
  })

  if (mine.isError) return <ErrorState error={mine.error} onRetry={() => void mine.refetch()} />
  if (mine.isPending || !me.data) return <LoadingState />
  const existing = mainApplication(mine.data.items, undefined)

  function open(summary: ApplicationSummary) {
    const role = roleFor[summary.type as 'Individual' | 'Company']
    if (me.data?.activeRole === role) void navigate('/work/apply')
    else switchRole.mutate({ role, to: '/work/apply' })
  }

  const busy = start.isPending || switchRole.isPending
  const failure = start.error ?? switchRole.error
  return (
    <>
      <section className={styles.hero} aria-labelledby="wwu-title">
        <h1 id="wwu-title">{t('apply.start.title')}</h1>
        <p>{t('apply.start.intro')}</p>
        <ul className={styles.needs} aria-label={t('apply.start.needsLabel')}>
          <li>{t('apply.start.need1')}</li>
          <li>{t('apply.start.need2')}</li>
          <li>{t('apply.start.need3')}</li>
        </ul>
      </section>

      {mine.data.pendingInvitation && <JoinCompany invitation={mine.data.pendingInvitation} />}
      {failure && <Banner tone="danger">{startError(t, failure, i18n.language)}</Banner>}

      {existing ? (
        <section className={styles.status} aria-labelledby="continue-title">
          <h2 id="continue-title">{t(existing.status === 'Draft' ? 'apply.start.continueTitle' : 'apply.start.yourApplication')}</h2>
          <p>
            <span className={`${chip.chip} ${chip.info}`}>{t(`apply.statusName.${existing.status}`)}</span>{' '}
            {t(`apply.typeName.${existing.type}`)}
          </p>
          {existing.type === 'Individual' || existing.type === 'Company' ? (
            <div className={formStyles.actions}>
              <Button disabled={!online || busy} onClick={() => open(existing)}>
                {t(existing.status === 'Draft' || existing.status === 'ChangesRequested' ? 'apply.start.continue' : 'apply.start.seeStatus')}
              </Button>
            </div>
          ) : <p className={styles.muted}>{t('apply.start.memberTrack')}</p>}
        </section>
      ) : (
        <form className={formStyles.form} style={{ maxWidth: 'none' }} onSubmit={(e) => { e.preventDefault(); start.mutate(type) }}>
          <fieldset className={styles.plain}>
            <legend className={formStyles.label}>{t('apply.start.how')}</legend>
            <ul className={styles.choiceCards}>
              {(['Individual', 'Company'] as const).map((option) => (
                <li key={option}>
                  <label className={styles.choiceCard}>
                    <input type="radio" name="type" value={option} checked={type === option} onChange={() => setType(option)} />
                    <span className={styles.choiceIcon} aria-hidden="true">{option === 'Individual' ? '⚒' : '🏢'}</span>
                    <span className={styles.choiceTitle}>{t(`apply.start.${option}`)}</span>
                    <span className={styles.muted}>{t(`apply.start.${option}About`)}</span>
                  </label>
                </li>
              ))}
            </ul>
          </fieldset>
          <div className={formStyles.actions}>
            <Button type="submit" disabled={!online || busy}>{busy ? t('common.sending') : t('apply.start.start')}</Button>
            <Link to="/account">{t('common.back')}</Link>
            {!online && <span className={formStyles.helper}>{t('apply.needsInternet')}</span>}
          </div>
        </form>
      )}
    </>
  )
}

function startError(t: ReturnType<typeof useTranslation>['t'], error: unknown, language: string) {
  if (error instanceof ApiError) {
    if (error.code === 'PROVIDER_IDENTITY_CONFLICT') return t('apply.error.identityConflict')
    if (error.code === 'REAPPLY_NOT_YET_ALLOWED') {
      const from = error.details.reapplyAllowedFromUtc
      return t('apply.error.reapplyFrom', { time: typeof from === 'string' ? formatDayTime(from, language) : '' })
    }
    if (error.code === 'APPLICATION_ALREADY_OPEN') return t('apply.error.alreadyOpen')
  }
  return errorText(t, error)
}


/** The invitation banner (P-01 → P-22): join the company from here, without the SMS link. */
function JoinCompany({ invitation }: { invitation: { invitationId: string; companyTradeName: string; expiresAtUtc: string } }) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const switchRole = useSwitchRole()
  const [confirming, setConfirming] = useState(false)
  const key = useRef(crypto.randomUUID())
  const join = useMutation({
    mutationFn: () => companyApi.acceptInApp(invitation.invitationId, key.current),
    onSuccess: () => switchRole.mutate({ role: 'CompanyMember', to: '/work/apply' }),
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
    },
  })
  const name = invitation.companyTradeName
  const failure = join.error ?? switchRole.error
  return (
    <section className={styles.status} aria-labelledby="invite-title">
      <h2 id="invite-title">{t('apply.start.invited', { name })}</h2>
      <p className={styles.muted}>{t('company.join.expires', { time: formatDayTime(invitation.expiresAtUtc, i18n.language) })} {t('company.join.means4')}</p>
      {failure && <Banner tone="danger">{companyErrorText(t, failure)}</Banner>}
      {confirming ? (
        <ConfirmBox message={t('company.join.sure', { name })} confirmLabel={t('company.join.accept')}
          busy={join.isPending || switchRole.isPending} onConfirm={() => join.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <div className={formStyles.actions}>
          <Button disabled={!online} onClick={() => setConfirming(true)}>{t('company.join.accept')}</Button>
        </div>
      )}
    </section>
  )
}
