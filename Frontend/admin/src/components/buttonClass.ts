import styles from './Button.module.css'

export type ButtonVariant = 'primary' | 'secondary' | 'danger' | 'ghost'

export function buttonClass(variant: ButtonVariant = 'primary', small = false): string {
  return [styles.button, styles[variant], small ? styles.small : ''].filter(Boolean).join(' ')
}
