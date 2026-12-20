import { useMutation } from '@tanstack/react-query'
import { useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { ApiError } from '../../api/client'
import { jobStepsApi, type ProviderJobDetail } from '../../api/work'
import { Button } from '../../components/Button'
import { buttonClass } from '../../components/buttonClass'
import { ConfirmBox } from '../../components/ConfirmBox'
import { Banner, TextField } from '../../components/Form'
import { localDigits, westernDigits } from '../../i18n'
import { isConflict, jobErrorText } from './jobErrorText'
import styles from './Jobs.module.css'

type Step = 'start-travel' | 'start-inspection' | 'start-work'

/** What the page knows besides the job itself, to pick the right next step. */
export interface StepContext {
  /** A "starting from" service that still needs its on-site price approved before work starts. */
  needsOnSitePrice: boolean
  /** An extra work price is waiting for the customer: work can't be handed in yet (FR-QUO-015). */
  extraWorkPending: boolean
  /** Company member: flags extra work instead of pricing it. */
  member: boolean
}

/**
 * P-13 next step: one main action for where the job is (start travel → arrival code → start work or inspection →
 * hand in → completion code). Codes are typed by the provider as the customer reads them out; they are never shown
 * or kept (NFR-SEC-006). Each step is confirmed by the server; a stale page reloads (FR-BKS-004).
 */
export function NextJobStep({ job, context, online, onDone }: {
  job: ProviderJobDetail
  context: StepContext
  online: boolean
  onDone: (what: string) => Promise<void>
}) {
  const { t } = useTranslation()
  const can = (action: string) => job.allowedActions.includes(action)
  const [confirming, setConfirming] = useState<Step | null>(null)
  const key = useRef(crypto.randomUUID())
  const step = useMutation({
    mutationFn: (which: Step) => {
      const call = which === 'start-travel' ? jobStepsApi.startTravel : which === 'start-inspection' ? jobStepsApi.startInspection : jobStepsApi.startWork
      return call(job.publicId, key.current)
    },
    onSuccess: async (_, which) => { setConfirming(null); key.current = crypto.randomUUID(); await onDone(which) },
    onError: async (error) => {
      setConfirming(null)
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
      if (isConflict(error)) await onDone('refresh')
    },
  })
  const confirm = (which: Step) => (
    <ConfirmBox message={t(`jobs.step.${which}.sure`, { name: job.customer.firstName ?? '' })} confirmLabel={t(`jobs.step.${which}.button`)}
      busy={step.isPending} onConfirm={() => step.mutate(which)} onCancel={() => setConfirming(null)} />
  )
  const button = (which: Step) => (
    <Button disabled={!online} onClick={() => setConfirming(which)}>{t(`jobs.step.${which}.button`)}</Button>
  )

  let body: ReactNode = null
  if (can('assign')) {
    body = (
      <>
        <p>{t('company.assign.stepIntro')}</p>
        <Link className={buttonClass()} to={`/work/jobs/${job.publicId}/assign`}>{t('company.assign.title')}</Link>
      </>
    )
  } else if (can('start-travel')) {
    body = <><p>{t('jobs.step.start-travel.intro')}</p>{confirming ? confirm('start-travel') : button('start-travel')}</>
  } else if (can('verify-arrival')) {
    body = <CodeEntry job={job} purpose="arrival" online={online} onDone={onDone} />
  } else if (can('start-inspection')) {
    body = <><p>{t('jobs.step.start-inspection.intro')}</p>{confirming ? confirm('start-inspection') : button('start-inspection')}</>
  } else if (can('start-work') && context.needsOnSitePrice) {
    body = <p>{t('jobs.step.onSiteFirst')}</p>
  } else if (can('start-work')) {
    body = <><p>{t('jobs.step.start-work.intro')}</p>{confirming ? confirm('start-work') : button('start-work')}</>
  } else if (can('submit-work')) {
    body = context.extraWorkPending ? (
      <Banner tone="warning">{t('jobs.step.extraWorkPending')}</Banner>
    ) : (
      <>
        <p>{t('jobs.step.submit-work.intro', { name: job.customer.firstName ?? t('jobs.customer') })}</p>
        <Link className={buttonClass()} to={`/work/jobs/${job.publicId}/submit`}>{t('jobs.step.submit-work.button')}</Link>
      </>
    )
  } else if (can('verify-completion')) {
    body = <CodeEntry job={job} purpose="completion" online={online} onDone={onDone} />
  } else {
    const waiting = waitingText[job.status]
    body = waiting ? <p>{t(waiting)}{job.status === 'Disputed' && <> <Link to="/account/cases">{t('jobs.myCases')}</Link></>}</p> : null
  }
  if (body === null) return null

  return (
    <section className={`${styles.card} ${styles.next}`} aria-labelledby="next-title">
      <h2 id="next-title">{t('jobs.step.title')}</h2>
      {step.isError && <Banner tone="danger">{jobErrorText(t, step.error)}</Banner>}
      {body}
      {can('flag-extra-work') && context.member && (
        <p><Link to={`/work/jobs/${job.publicId}/flag`}>{t('jobs.flag.link')}</Link></p>
      )}
    </section>
  )
}

/** Lines for steps where the provider waits on someone else. */
const waitingText: Partial<Record<string, string>> = {
  QuotationPending: 'jobs.step.waitingPrice',
  WorkSubmitted: 'jobs.step.waitingCustomer',
  Assigned: 'jobs.step.waitingMember',
  Disputed: 'jobs.step.disputed',
}

/** The customer reads out a 6-digit code; English or Nepali digits both work (the server reads either). */
function CodeEntry({ job, purpose, online, onDone }: {
  job: ProviderJobDetail
  purpose: 'arrival' | 'completion'
  online: boolean
  onDone: (what: string) => Promise<void>
}) {
  const { t, i18n } = useTranslation()
  const [code, setCode] = useState('')
  const [problem, setProblem] = useState<string | null>(null)
  const key = useRef(crypto.randomUUID())
  const name = job.customer.firstName ?? t('jobs.customer')
  const check = useMutation({
    mutationFn: () => (purpose === 'arrival' ? jobStepsApi.verifyArrival : jobStepsApi.verifyCompletion)(job.publicId, westernDigits(code), key.current),
    onSuccess: async () => { setCode(''); await onDone(purpose === 'arrival' ? 'arrived' : 'completed') },
    onError: async (error) => {
      if (error instanceof ApiError && !error.isNetwork) key.current = crypto.randomUUID()
      setCode('')
      if (error instanceof ApiError && error.code === 'OTP_INVALID') {
        const left = Number(error.details.attemptsLeft ?? 0)
        setProblem(t('jobs.code.wrong', { count: left, n: localDigits(left, i18n.language) }))
      } else if (error instanceof ApiError && ['OTP_EXPIRED', 'OTP_ATTEMPTS_EXCEEDED'].includes(error.code)) {
        setProblem(t(`jobs.code.${error.code}`, { name }))
      } else {
        setProblem(jobErrorText(t, error))
        if (isConflict(error)) await onDone('refresh')
      }
    },
  })
  const send = () => {
    const digits = westernDigits(code.trim())
    if (!/^\d{6}$/.test(digits)) { setProblem(t('jobs.code.sixDigits')); return }
    setProblem(null)
    check.mutate()
  }
  return (
    <form noValidate className={styles.code} onSubmit={(e) => { e.preventDefault(); send() }}>
      <p>{t(`jobs.code.${purpose}.intro`, { name })}</p>
      <TextField label={t(`jobs.code.${purpose}.label`)} inputMode="numeric" autoComplete="one-time-code" maxLength={6}
        value={code} error={problem ?? undefined} onChange={(e) => setCode(e.target.value)} />
      <div className={styles.actions}>
        <Button type="submit" disabled={!online || check.isPending}>{check.isPending ? t('common.checking') : t(`jobs.code.${purpose}.button`)}</Button>
      </div>
      <details>
        <summary>{t('jobs.code.cantFind')}</summary>
        <p className={styles.muted}>{t(`jobs.code.${purpose}.help`, { name })}</p>
      </details>
    </form>
  )
}
