import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import type { Application } from '../api/applications'
import { useMe } from '../auth/useMe'
import { buttonClass } from '../components/buttonClass'
import { localDigits } from '../i18n'
import work from '../work/Work.module.css'
import styles from './Apply.module.css'
import { isEditable } from './useApplication'

/** Provider home before approval (P-09 entry): how far the application is and what happens next. */
export function ApplicationHome({ app }: { app: Application }) {
  const { t, i18n } = useTranslation()
  const me = useMe()
  const firstName = me.data?.fullName?.trim().split(/\s+/)[0]
  const done = app.steps.filter((s) => s.state === 'Complete').length
  const n = (value: number) => localDigits(value, i18n.language)
  const editable = isEditable(app.status)

  return (
    <>
      <section className={work.hero} aria-labelledby="work-title">
        <p className={work.kicker}>{t('work.kicker')}</p>
        <h1 id="work-title">{firstName ? t('home.greeting', { name: firstName }) : t('work.title')}</h1>
        <p>{t(`apply.home.${app.status}`)}</p>
      </section>
      <section className={styles.status} aria-labelledby="app-title">
        <h2 id="app-title">{t('apply.home.title')}</h2>
        {editable && (
          <>
            <p>{t('apply.home.progress', { done: n(done), total: n(app.steps.length) })}</p>
            <div className={styles.meter} aria-hidden="true"><span style={{ width: `${(done / Math.max(app.steps.length, 1)) * 100}%` }} /></div>
          </>
        )}
        <Link className={buttonClass()} to="/work/apply">
          {t(editable ? (done === app.steps.length ? 'apply.home.review' : 'apply.home.continue') : 'apply.home.seeStatus')}
        </Link>
      </section>
    </>
  )
}
