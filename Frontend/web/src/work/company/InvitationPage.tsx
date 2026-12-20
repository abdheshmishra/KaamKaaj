import { useMutation, useQuery } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useParams } from 'react-router'
import { ApiError } from '../../api/client'
import { companyApi } from '../../api/company'
import { useSession } from '../../api/session'
import type { ReturnState } from '../../auth/RequireSignIn'
import { useSwitchRole } from '../../auth/useSwitchRole'
import { Button } from '../../components/Button'
import { buttonClass } from '../../components/buttonClass'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner } from '../../components/Form'
import { EmptyState, ErrorState, LoadingState } from '../../components/States'
import { useOnline } from '../../components/useOnline'
import { formatDayTime } from '../../format/dates'
import jobStyles from '../jobs/Jobs.module.css'
import styles from '../Work.module.css'
import { companyErrorText } from './companyErrorText'

/**
 * P-22 A company invitation, opened from the SMS link `/invite/{token}`. Anyone with the link sees the company's
 * public name; joining needs sign-in with the invited number. After joining, the person switches to member mode and
 * starts their own ID check (FR-COM-005); the company never sees their documents (FR-COM-018).
 */
export function InvitationPage() {
  const { t, i18n } = useTranslation()
  const { token = '' } = useParams()
  const session = useSession()
  const online = useOnline()
  const switchRole = useSwitchRole()
  const [confirming, setConfirming] = useState(false)
  const key = useRef(crypto.randomUUID())
  const invitation = useQuery({ queryKey: ['invitation', token], queryFn: () => companyApi.invitation(token), retry: false })
  const accept = useMutation({
    mutationFn: () => companyApi.acceptByLink(token, key.current),
    onSuccess: () => switchRole.mutate({ role: 'CompanyMember', to: '/work/apply' }),
    onError: (error) => {
      setConfirming(false)
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
    },
  })

  if (invitation.isPending) return <LoadingState />
  if (invitation.error instanceof ApiError && invitation.error.status === 404) {
    return <EmptyState message={t('company.join.notFound')} />
  }
  if (invitation.isError) return <ErrorState error={invitation.error} onRetry={() => void invitation.refetch()} />
  const inv = invitation.data
  if (inv.status !== 'Pending') {
    return <EmptyState message={t(inv.status === 'Accepted' ? 'company.join.used' : 'company.join.expired')} />
  }
  const name = inv.companyTradeName ?? ''
  const signedIn = session.status !== 'signedOut'
  const failure = accept.error ?? switchRole.error

  return (
    <>
      <section className={styles.hero} aria-labelledby="join-title">
        <p className={styles.kicker}>{t('company.join.kicker')}</p>
        <h1 id="join-title">{t('company.join.title', { name })}</h1>
        {inv.badges?.includes('BusinessVerified') && <p>{t('company.join.verified')}</p>}
        {inv.expiresAtUtc && <p>{t('company.join.expires', { time: formatDayTime(inv.expiresAtUtc, i18n.language) })}</p>}
      </section>
      <section className={jobStyles.card} aria-labelledby="means-title">
        <h2 id="means-title">{t('company.join.meansTitle')}</h2>
        <ul>
          <li>{t('company.join.means1')}</li>
          <li>{t('company.join.means2')}</li>
          <li>{t('company.join.means3')}</li>
          <li>{t('company.join.means4')}</li>
          <li>{t('company.join.means5')}</li>
        </ul>
      </section>
      {failure && (
        <Banner tone="danger">
          {companyErrorText(t, failure)}
          {failure instanceof ApiError && failure.code === 'PROVIDER_IDENTITY_CONFLICT' && <> <Link to="/cases/new">{t('jobs.contactSupport')}</Link></>}
        </Banner>
      )}
      {!signedIn ? (
        <div className={jobStyles.actions}>
          <Link className={buttonClass()} to="/sign-in" state={{ from: `/invite/${token}`, reason: 'account' } satisfies ReturnState}>{t('company.join.signIn')}</Link>
        </div>
      ) : confirming ? (
        <ConfirmBox message={t('company.join.sure', { name })} confirmLabel={t('company.join.accept')}
          busy={accept.isPending || switchRole.isPending} onConfirm={() => accept.mutate()} onCancel={() => setConfirming(false)} />
      ) : (
        <div className={jobStyles.actions}>
          <Button disabled={!online} onClick={() => setConfirming(true)}>{t('company.join.accept')}</Button>
          <Link to="/">{t('company.join.notNow')}</Link>
        </div>
      )}
    </>
  )
}
