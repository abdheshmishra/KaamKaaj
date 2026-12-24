import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, useParams } from 'react-router'
import { applicationsApi, stepsFor, type Application, type StepName, type Versioned } from '../api/applications'
import { ApiError } from '../api/client'
import { useMe } from '../auth/useMe'
import chip from '../booking/StatusChip.module.css'
import { Button } from '../components/Button'
import { buttonClass } from '../components/buttonClass'
import { ConfirmBox } from '../components/ConfirmBox'
import { Banner, Checkbox } from '../components/Form'
import { errorText } from '../components/errorText'
import { formStyles } from '../components/formStyles'
import { ErrorState, LoadingState } from '../components/States'
import { useOnline } from '../components/useOnline'
import { formatDayTime } from '../format/dates'
import styles from './Apply.module.css'
import { CompanyDocumentsStep, CompanyStep } from './CompanyStepsPage'
import { DocumentsStep, PersonalStep } from './PersonStepsPage'
import { ChangesBanner } from './StepFrame'
import { applicationKey, isEditable, mainApplication, myApplicationsKey, useApplication, useMyApplications } from './useApplication'
import { AreasStep, HoursStep, RatesStep, ServicesStep } from './WorkStepsPage'

const statusTone: Record<string, string> = {
  Draft: 'neutral', Submitted: 'info', UnderReview: 'info', ChangesRequested: 'warning', Approved: 'success', Rejected: 'danger',
}

/** Loads the person's main application (by mode), then shows `render` with it. No application → P-01. */
function WithApplication({ render }: { render: (app: Versioned<Application>) => React.ReactNode }) {
  const me = useMe()
  const mine = useMyApplications()
  const summary = mine.data ? mainApplication(mine.data.items, me.data?.activeRole) : undefined
  const app = useApplication(summary?.applicationId)
  if (mine.isError) return <ErrorState error={mine.error} onRetry={() => void mine.refetch()} />
  if (mine.isPending || !me.data) return <LoadingState />
  if (!summary) return <Navigate to="/work-with-us" replace />
  if (app.isError) return <ErrorState error={app.error} onRetry={() => void app.refetch()} />
  if (app.isPending) return <LoadingState />
  return <>{render(app.data)}</>
}

/** P-02…P-07, CO-01, CO-02: one step, by URL. A step the application doesn't have goes back to the list. */
export function ApplicationStepPage() {
  const { step } = useParams<{ step: StepName }>()
  return (
    <WithApplication render={(versioned) => {
      if (!step || !stepsFor(versioned.data.type).includes(step)) return <Navigate to="/work/apply" replace />
      return <StepSwitch key={`${versioned.data.applicationId}-${step}`} versioned={versioned} step={step} />
    }} />
  )
}

function StepSwitch({ versioned, step }: { versioned: Versioned<Application>; step: StepName }) {
  const props = { versioned }
  switch (step) {
    case 'personal': return <PersonalStep {...props} />
    case 'documents': return <DocumentsStep {...props} />
    case 'services': return <ServicesStep {...props} />
    case 'rates': return <RatesStep {...props} />
    case 'areas': return <AreasStep {...props} />
    case 'availability': return <HoursStep {...props} />
    case 'company': return <CompanyStep {...props} />
    case 'company-documents': return <CompanyDocumentsStep {...props} />
  }
}

/** P-08 Review and submit, and P-09 status — one page, by the application's status. */
export function ApplicationPage() {
  return <WithApplication render={(versioned) => <ApplicationView app={versioned.data} />} />
}

function ApplicationView({ app }: { app: Application }) {
  const { t, i18n } = useTranslation()
  const steps = stepsFor(app.type)
  const editable = isEditable(app.status)
  const when = (iso: string | null) => (iso ? formatDayTime(iso, i18n.language) : '')

  return (
    <>
      <p className={styles.progress}><Link to="/work">{t('common.back')}</Link></p>
      <h1>{t(editable ? 'apply.review.title' : 'apply.status.title')}</h1>
      <p className={styles.intro}>
        <span className={`${chip.chip} ${chip[statusTone[app.status] ?? 'neutral']}`}>{t(`apply.statusName.${app.status}`)}</span>{' '}
        {t(`apply.typeName.${app.type}`)}
      </p>

      {app.status === 'ChangesRequested' && <ChangesBanner app={app} />}
      {(app.status === 'Submitted' || app.status === 'UnderReview') && (
        <section className={styles.status} aria-labelledby="status-title">
          <h2 id="status-title">{t('apply.status.checkingTitle')}</h2>
          <p>{app.isReReview ? t('apply.status.reReview') : t('apply.status.checking')}</p>
          {app.submittedAtUtc && <p className={styles.muted}>{t('apply.status.submittedAt', { time: when(app.submittedAtUtc) })}</p>}
        </section>
      )}
      {app.status === 'Approved' && (
        <section className={styles.status} aria-labelledby="status-title">
          <h2 id="status-title">{t('apply.status.approvedTitle')}</h2>
          <p>{t(app.type === 'Company' ? 'apply.status.approvedCompany' : 'apply.status.approved')}</p>
          <Link className={buttonClass()} to="/work/jobs">{t('apply.status.goToJobs')}</Link>
        </section>
      )}
      {app.status === 'Rejected' && (
        <section className={styles.status} aria-labelledby="status-title">
          <h2 id="status-title">{t('apply.status.rejectedTitle')}</h2>
          {reasonText(app) && <p>{reasonText(app)}</p>}
          {app.reapplyAllowedFromUtc && <p>{t('apply.status.reapplyFrom', { time: when(app.reapplyAllowedFromUtc) })}</p>}
          <Link className={buttonClass('secondary')} to="/help">{t('apply.status.contactSupport')}</Link>
        </section>
      )}

      <h2>{t('apply.review.steps')}</h2>
      <ol className={styles.steps}>
        {steps.map((step) => {
          const state = app.steps.find((s) => s.step === step)?.state ?? 'Missing'
          return (
            <li key={step} className={`${styles.stepRow} ${state === 'Complete' ? styles.done : state === 'ChangesRequested' ? styles.fix : ''}`}>
              <span className={styles.stepNo} aria-hidden="true" />
              <span className={styles.stepName}>
                <strong>{t(`apply.stepName.${step}`)}</strong>
                <span className={styles.stepState}>{t(`apply.stepState.${state}`)}</span>
              </span>
              <Link to={`/work/apply/${step}`} aria-label={t(editable ? 'apply.review.editNamed' : 'apply.review.viewNamed', { step: t(`apply.stepName.${step}`) })}>
                {editable ? (state === 'Missing' ? t('apply.review.start') : t('common.edit')) : t('apply.review.view')}
              </Link>
            </li>
          )
        })}
      </ol>

      {editable && <SubmitPanel app={app} />}

      {app.history.length > 0 && (
        <section aria-labelledby="history-title">
          <h2 id="history-title">{t('apply.status.earlier')}</h2>
          <ul className={styles.history}>
            {app.history.map((h) => (
              <li key={h.applicationId} className={styles.muted}>
                {t(`apply.statusName.${h.status}`)} · {when(h.reviewedAtUtc ?? h.submittedAtUtc)}{h.reason ? ` · ${h.reason}` : ''}
              </li>
            ))}
          </ul>
        </section>
      )}
    </>
  )
}

const reasonText = (app: Application) => {
  const reason = app.decision?.reason
  return [typeof reason === 'string' ? reason : reason?.label, app.decision?.note].filter(Boolean).join(' — ')
}

/** P-08: confirm the information is true and accept the provider agreement version the API asks for. */
function SubmitPanel({ app }: { app: Application }) {
  const { t } = useTranslation()
  const online = useOnline()
  const queryClient = useQueryClient()
  const [confirmed, setConfirmed] = useState(false)
  const [asking, setAsking] = useState(false)
  const complete = app.steps.every((s) => s.state === 'Complete')
  const submit = useMutation({
    mutationFn: () => applicationsApi.submit(app.applicationId, app.providerAgreementVersion),
    onSuccess: () => {
      setAsking(false)
      void queryClient.invalidateQueries({ queryKey: myApplicationsKey })
      void queryClient.invalidateQueries({ queryKey: applicationKey(app.applicationId) })
    },
    onError: () => setAsking(false),
  })
  const incomplete = submit.error instanceof ApiError && submit.error.code === 'APPLICATION_INCOMPLETE'
    ? Object.keys(submit.error.fieldErrors) : []

  return (
    <section className={styles.status} aria-labelledby="submit-title">
      <h2 id="submit-title">{t('apply.review.submitTitle')}</h2>
      <p>{t('apply.review.next')}</p>
      {!complete && <Banner tone="info">{t('apply.review.finishFirst')}</Banner>}
      {incomplete.length > 0 && (
        <Banner tone="danger">{t('apply.review.incomplete', { steps: incomplete.map((s) => t(`apply.stepName.${s}`, { defaultValue: s })).join(', ') })}</Banner>
      )}
      {submit.isError && incomplete.length === 0 && <Banner tone="danger">{submitError(t, submit.error)}</Banner>}
      <Checkbox checked={confirmed} onChange={(e) => setConfirmed(e.target.checked)}
        label={<>{t('apply.review.confirm')} <Link to="/help/provider-agreement">{t('apply.review.agreement')}</Link></>} />
      {asking ? (
        <ConfirmBox message={t('apply.review.askBody')} confirmLabel={t('apply.review.submit')}
          busy={submit.isPending} onConfirm={() => submit.mutate()} onCancel={() => setAsking(false)} />
      ) : (
        <div className={formStyles.actions}>
          <Button disabled={!online || !complete || !confirmed || submit.isPending} onClick={() => setAsking(true)}>{t('apply.review.submit')}</Button>
          {!online && <span className={formStyles.helper}>{t('apply.needsInternet')}</span>}
        </div>
      )}
    </section>
  )
}

function submitError(t: ReturnType<typeof useTranslation>['t'], error: unknown) {
  if (error instanceof ApiError && error.code === 'INVALID_STATE_TRANSITION') return t('apply.error.alreadySubmitted')
  if (error instanceof ApiError && error.code === 'TERMS_VERSION_OUTDATED') return t('apply.error.termsChanged')
  return errorText(t, error)
}
