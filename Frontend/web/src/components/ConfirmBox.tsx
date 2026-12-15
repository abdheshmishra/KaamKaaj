import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Button } from './Button'
import { formStyles } from './formStyles'
import styles from './ConfirmBox.module.css'

/** An in-page "are you sure?" step before an action that can't be taken back (DESIGN_SYSTEM dialog pattern). */
export function ConfirmBox({ message, confirmLabel, onConfirm, onCancel, busy = false, danger = false, children }: {
  message: string
  confirmLabel: string
  onConfirm: () => void
  onCancel: () => void
  busy?: boolean
  danger?: boolean
  children?: ReactNode
}) {
  const { t } = useTranslation()
  return (
    <div role="alertdialog" aria-label={message} className={`${styles.box} ${danger ? styles.danger : ''}`}>
      <p className={styles.message}>{message}</p>
      {children}
      <div className={formStyles.actions}>
        <Button onClick={onConfirm} disabled={busy} autoFocus>{busy ? t('common.sending') : confirmLabel}</Button>
        <Button variant="secondary" onClick={onCancel} disabled={busy}>{t('common.back')}</Button>
      </div>
    </div>
  )
}
