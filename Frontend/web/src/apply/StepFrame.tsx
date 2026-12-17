import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { stepsFor, type Application, type StepBodies, type StepName, type Versioned } from '../api/applications'
import { ApiError } from '../api/client'
import { Button } from '../components/Button'
import { Banner } from '../components/Form'
import { errorText } from '../components/errorText'
import { formStyles } from '../components/formStyles'
import { useOnline } from '../components/useOnline'
import { localDigits } from '../i18n'
import styles from './Apply.module.css'
import { isEditable, type SaveStep } from './useApplication'

/**
 * Frame of one sign-up step (P-02…P-07, CO-01, CO-02): "Step n of N", the reviewer's reason when changes were asked
 * for, a read-only notice while under review, and Save draft / Save and continue. `build` returns the body to save,
 * or null when the form found a problem itself.
 */
export function StepFrame<S extends StepName>({ versioned, step, save, title, intro, build, children }: {
  versioned: Versioned<Application>
  step: S
  save: SaveStep<S>
  title: string
  intro?: ReactNode
  build: () => StepBodies[S] | null
  children: ReactNode
}) {
  const { t, i18n } = useTranslation()
  const online = useOnline()
  const app = versioned.data
  const steps = stepsFor(app.type)
  const index = steps.indexOf(step)
  const editable = isEditable(app.status)
  const state = app.steps.find((s) => s.step === step)?.state
  const saved = save.isSuccess && save.variables?.next === false

  function submit(event: { preventDefault: () => void }, next: boolean) {
    event.preventDefault()
    const body = build()
    if (body) save.mutate({ body, next })
  }

  const n = (value: number) => localDigits(value, i18n.language)
  return (
    <>
      <p className={styles.progress}>
        <Link to="/work/apply">{t('apply.backToList')}</Link>
        <span>{t('apply.stepOf', { n: n(index + 1), total: n(steps.length) })}</span>
      </p>
      <div className={styles.meter} aria-hidden="true"><span style={{ width: `${((index + 1) / steps.length) * 100}%` }} /></div>
      <h1>{title}</h1>
      {intro && <p className={styles.intro}>{intro}</p>}
      {state === 'ChangesRequested' && <ChangesBanner app={app} />}
      {!editable && <Banner tone="info">{t('apply.locked')}</Banner>}
      {saved && <Banner tone="success">{t('apply.savedDraft')}</Banner>}
      {save.isError && <Banner tone="danger">{saveErrorText(t, save.error)}</Banner>}
      <form className={`${formStyles.form} ${styles.stepForm}`} noValidate onSubmit={(e) => submit(e, true)}>
        <fieldset disabled={!editable} className={styles.plain}>{children}</fieldset>
        {editable && (
          <div className={`${formStyles.actions} ${styles.footer}`}>
            <Button type="submit" disabled={!online || save.isPending}>
              {save.isPending ? t('common.saving') : index === steps.length - 1 ? t('apply.saveAndReview') : t('apply.saveAndContinue')}
            </Button>
            <Button variant="secondary" disabled={!online || save.isPending} onClick={(e) => submit(e, false)}>{t('apply.saveDraft')}</Button>
            {!online && <span className={formStyles.helper}>{t('apply.needsInternet')}</span>}
          </div>
        )}
      </form>
    </>
  )
}

/** The reviewer's reason for asking for changes; the reviewer is never named (P-09). */
export function ChangesBanner({ app }: { app: Application }) {
  const { t } = useTranslation()
  const reason = app.decision?.reason
  const label = typeof reason === 'string' ? reason : reason?.label
  return (
    <Banner tone="warning">
      <p><strong>{t('apply.changesTitle')}</strong></p>
      {label && <p>{label}</p>}
      {app.decision?.note && <p>{app.decision.note}</p>}
    </Banner>
  )
}

function saveErrorText(t: ReturnType<typeof useTranslation>['t'], error: unknown): string {
  if (error instanceof ApiError) {
    if (error.code === 'COMPANY_ALREADY_REGISTERED') return t('apply.error.companyRegistered')
    if (error.code === 'INVALID_STATE_TRANSITION') return t('apply.error.notEditable')
    if (error.code === 'RATE_OUT_OF_RANGE') return t('apply.error.rateRange')
    if (error.status === 422 || error.status === 400) return t('apply.error.checkFields')
  }
  return errorText(t, error)
}
