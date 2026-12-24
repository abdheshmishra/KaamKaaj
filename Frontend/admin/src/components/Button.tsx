import type { ButtonHTMLAttributes } from 'react'
import styles from './Button.module.css'
import { buttonClass, type ButtonVariant } from './buttonClass'


/** A button with a built-in spinner while its action runs (`busy` also disables it). */
export function Button({ variant = 'primary', small = false, busy = false, className, children, disabled, ...rest }:
  ButtonHTMLAttributes<HTMLButtonElement> & { variant?: ButtonVariant; small?: boolean; busy?: boolean }) {
  return (
    <button type="button" {...rest} disabled={disabled || busy} aria-busy={busy || undefined}
      className={[buttonClass(variant, small), className].filter(Boolean).join(' ')}>
      {busy && <span className={styles.spinner} aria-hidden="true" />}
      {children}
    </button>
  )
}
