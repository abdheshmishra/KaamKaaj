import { useMutation } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useRef, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { View } from 'react-native'
import { ApiError, newIdempotencyKey } from '../api/client'
import { jobStepsApi, type ProviderJobDetail } from '../api/work'
import { AppText } from '../components/AppText'
import { Banner } from '../components/Banner'
import { Button } from '../components/Button'
import { ConfirmBox } from '../components/ConfirmBox'
import { Section } from '../components/Section'
import { TextField } from '../components/TextField'
import { localDigits, westernDigits } from '../i18n'
import { space } from '../theme'
import { isConflict, jobErrorText } from './jobErrorText'

type Step = 'start-travel' | 'start-inspection' | 'start-work'

/** What the screen knows besides the job itself, to pick the right next step. */
export interface StepContext {
  /** A "starting from" service that still needs its on-site price approved before work starts. */
  needsOnSitePrice: boolean
  /** An extra work price is waiting for the customer: work can't be handed in yet (FR-QUO-015). */
  extraWorkPending: boolean
  /** Company member: flags extra work instead of pricing it. */
  member: boolean
}

/** Lines for steps where the provider waits on someone else. */
const waitingText: Partial<Record<string, string>> = {
  QuotationPending: 'jobs.step.waitingPrice',
  WorkSubmitted: 'jobs.step.waitingCustomer',
  Assigned: 'jobs.step.waitingMember',
  Disputed: 'jobs.step.disputed',
}

/**
 * P-13 next step: one main action for where the job is (start travel → arrival code → start work or inspection →
 * hand in → completion code). Codes are typed by the provider as the customer reads them out; they are never shown
 * or kept (NFR-SEC-006). Each step is confirmed by the server; a stale screen reloads (FR-BKS-004).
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
  const key = useRef(newIdempotencyKey())
  const step = useMutation({
    meta: { blocking: 'mobile.busy.updatingJob' },
    mutationFn: (which: Step) => {
      const call = which === 'start-travel' ? jobStepsApi.startTravel : which === 'start-inspection' ? jobStepsApi.startInspection : jobStepsApi.startWork
      return call(job.publicId, key.current)
    },
    onSuccess: async (_, which) => { setConfirming(null); key.current = newIdempotencyKey(); await onDone(which) },
    onError: async (error) => {
      setConfirming(null)
      if (error instanceof ApiError && !error.isNetwork) key.current = newIdempotencyKey()
      if (isConflict(error)) await onDone('refresh')
    },
  })
  const action = (which: Step) => (
    <>
      <AppText>{t(`jobs.step.${which}.intro`)}</AppText>
      {confirming === which ? (
        <ConfirmBox message={t(`jobs.step.${which}.sure`, { name: job.customer.firstName ?? '' })} confirmLabel={t(`jobs.step.${which}.button`)}
          busy={step.isPending} onConfirm={() => step.mutate(which)} onCancel={() => setConfirming(null)} />
      ) : (
        <Button label={t(`jobs.step.${which}.button`)} disabled={!online} onPress={() => setConfirming(which)} testID={which} />
      )}
    </>
  )

  let body: ReactNode = null
  if (can('assign')) {
    body = (
      <>
        <AppText>{t('company.assign.stepIntro')}</AppText>
        <Button label={t('company.assign.title')} onPress={() => router.push(`/work/job/${job.publicId}/assign`)} testID="assign" />
      </>
    )
  } else if (can('start-travel')) body = action('start-travel')
  else if (can('verify-arrival')) body = <CodeEntry job={job} purpose="arrival" online={online} onDone={onDone} />
  else if (can('start-inspection')) body = action('start-inspection')
  else if (can('start-work') && context.needsOnSitePrice) body = <AppText>{t('jobs.step.onSiteFirst')}</AppText>
  else if (can('start-work')) body = action('start-work')
  else if (can('submit-work')) {
    body = context.extraWorkPending ? <Banner tone="warning">{t('jobs.step.extraWorkPending')}</Banner> : (
      <>
        <AppText>{t('jobs.step.submit-work.intro', { name: job.customer.firstName ?? t('jobs.customer') })}</AppText>
        <Button label={t('jobs.step.submit-work.button')} onPress={() => router.push(`/work/job/${job.publicId}/submit`)} testID="submit-work" />
      </>
    )
  } else if (can('verify-completion')) body = <CodeEntry job={job} purpose="completion" online={online} onDone={onDone} />
  else {
    const waiting = waitingText[job.status]
    body = waiting ? (
      <>
        <AppText>{t(waiting)}</AppText>
        {job.status === 'Disputed' && <Button variant="link" label={t('jobs.myCases')} onPress={() => router.push('/cases')} />}
      </>
    ) : null
  }
  if (body === null) return null

  return (
    <Section title={t('jobs.step.title')} testID="next">
      {step.isError && <Banner tone="danger">{jobErrorText(t, step.error)}</Banner>}
      {body}
      {can('flag-extra-work') && context.member && (
        <Button variant="link" label={t('jobs.flag.link')} onPress={() => router.push(`/work/job/${job.publicId}/flag`)} testID="flag-extra-work" />
      )}
    </Section>
  )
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
  const [help, setHelp] = useState(false)
  const key = useRef(newIdempotencyKey())
  const name = job.customer.firstName ?? t('jobs.customer')
  const check = useMutation({
    meta: { blocking: 'mobile.busy.updatingJob' },
    mutationFn: () => (purpose === 'arrival' ? jobStepsApi.verifyArrival : jobStepsApi.verifyCompletion)(job.publicId, westernDigits(code.trim()), key.current),
    onSuccess: async () => { setCode(''); await onDone(purpose === 'arrival' ? 'arrived' : 'completed') },
    onError: async (error) => {
      if (error instanceof ApiError && !error.isNetwork) key.current = newIdempotencyKey()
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
    if (!/^\d{6}$/.test(westernDigits(code.trim()))) { setProblem(t('jobs.code.sixDigits')); return }
    setProblem(null)
    check.mutate()
  }
  return (
    <View style={{ gap: space[3] }}>
      <AppText>{t(`jobs.code.${purpose}.intro`, { name })}</AppText>
      <TextField label={t(`jobs.code.${purpose}.label`)} keyboardType="number-pad" autoComplete="one-time-code" maxLength={6}
        value={code} error={problem ?? undefined} onChangeText={setCode} onSubmitEditing={send} testID="code" />
      <Button label={t(`jobs.code.${purpose}.button`)} busy={check.isPending} disabled={!online} onPress={send} testID="check-code" />
      <Button variant="link" label={t('jobs.code.cantFind')} onPress={() => setHelp(!help)} />
      {help && <AppText variant="small" tone="muted">{t(`jobs.code.${purpose}.help`, { name })}</AppText>}
    </View>
  )
}
