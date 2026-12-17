import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { Button } from '../../components/Button'
import { Banner } from '../../components/Form'
import { formStyles } from '../../components/formStyles'
import { useOnline } from '../../components/useOnline'
import styles from '../../apply/Apply.module.css'
import { settingsErrorText } from './settingsErrorText'

/**
 * Frame of one provider settings page (step 6.3): back to "My profile", title, intro, a saved / error message and one
 * Save button. `onSave` runs the page's own checks and starts the save.
 */
export function SettingsFrame({ title, intro, save, onSave, children, saveLabel }: {
  title: string
  intro?: ReactNode
  save: { isPending: boolean; isSuccess: boolean; isError: boolean; error: unknown }
  onSave: () => void
  children: ReactNode
  saveLabel?: string
}) {
  const { t } = useTranslation()
  const online = useOnline()
  return (
    <>
      <p className={styles.progress}><Link to="/work/profile">{t('settings.back')}</Link></p>
      <h1>{title}</h1>
      {intro && <p className={styles.intro}>{intro}</p>}
      {save.isSuccess && <Banner tone="success">{t('settings.saved')}</Banner>}
      {save.isError && <Banner tone="danger">{settingsErrorText(t, save.error)}</Banner>}
      <form className={`${formStyles.form} ${styles.stepForm}`} noValidate onSubmit={(e) => { e.preventDefault(); onSave() }}>
        {children}
        <div className={`${formStyles.actions} ${styles.footer}`}>
          <Button type="submit" disabled={!online || save.isPending}>{save.isPending ? t('common.saving') : saveLabel ?? t('settings.save')}</Button>
          {!online && <span className={formStyles.helper}>{t('apply.needsInternet')}</span>}
        </div>
      </form>
    </>
  )
}
